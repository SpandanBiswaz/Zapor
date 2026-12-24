package com.spandan.zapor.blocker

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.net.VpnService
import android.os.Build
import android.os.ParcelFileDescriptor
import com.spandan.zapor.R
import com.spandan.zapor.ZaporApplication
import com.spandan.zapor.ZaporConstants
import com.spandan.zapor.data.BlockReason
import com.spandan.zapor.data.DomainAllowlistMatcher
import com.spandan.zapor.ui.BlockedActivity
import com.spandan.zapor.ui.MainActivity
import com.spandan.zapor.ui.PermissionsHelper
import java.io.FileInputStream
import java.io.FileOutputStream
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.nio.ByteBuffer
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/**
 * Local on-device VpnService inspecting IPv4 UDP DNS queries (port 53) against the
 * default-deny domain allowlist (`ncert.nic.in`, `github.com`, `khanacademy.org`,
 * `zapor.pages.dev`, plus user-added domains).
 *
 * System/OS DNS queries (captive portal, NTP, Google Play Services, reverse DNS) are
 * forwarded normally so background traffic never trips the BLOCKED! overlay or resets
 * Deep Focus. Non-allowed domains receive an NXDOMAIN sinkhole response, and
 * BlockedActivity + Deep Focus reset fire only when a user-facing app/browser is in
 * the foreground (with a ~2s cooldown).
 */
class ZaporVpnService : VpnService() {

    private var vpnInterface: ParcelFileDescriptor? = null
    private val isRunning = AtomicBoolean(false)
    private var workerExecutor: ExecutorService? = null
    private val domainCooldowns = ConcurrentHashMap<String, Long>()
    @Volatile
    private var lastGlobalDomainBlockMs: Long = 0L

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) {
            stopVpn()
            stopSelf()
            return START_NOT_STICKY
        }

        startForegroundShield()
        startVpn()
        return START_STICKY
    }

    override fun onDestroy() {
        stopVpn()
        super.onDestroy()
    }

    override fun onRevoke() {
        stopVpn()
        super.onRevoke()
    }

    private fun startForegroundShield() {
        createNotificationChannel()
        val pendingIntent = PendingIntent.getActivity(
            this,
            0,
            Intent(this, MainActivity::class.java),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )

        val notification = Notification.Builder(this, CHANNEL_ID)
            .setContentTitle(getString(R.string.vpn_notification_title))
            .setContentText(getString(R.string.vpn_notification_text))
            .setSmallIcon(R.mipmap.ic_launcher)
            .setContentIntent(pendingIntent)
            .setOngoing(true)
            .build()

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            startForeground(
                NOTIFICATION_ID,
                notification,
                ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE
            )
        } else {
            startForeground(NOTIFICATION_ID, notification)
        }
    }

    private fun createNotificationChannel() {
        val manager = getSystemService(NotificationManager::class.java) ?: return
        val channel = NotificationChannel(
            CHANNEL_ID,
            getString(R.string.vpn_notification_channel_name),
            NotificationManager.IMPORTANCE_LOW
        ).apply {
            setShowBadge(false)
        }
        manager.createNotificationChannel(channel)
    }

    private fun startVpn() {
        if (isRunning.getAndSet(true)) return

        val builder = Builder()
            .setSession("ZAPOR Focus Shield")
            .setMtu(1500)
            .addAddress(VPN_CLIENT_ADDRESS, 24)
            .addDnsServer(VIRTUAL_DNS_SERVER)
            .addRoute(VIRTUAL_DNS_SERVER, 32)

        runCatching { builder.addDisallowedApplication(packageName) }

        val tun = runCatching { builder.establish() }.getOrNull()
        if (tun == null) {
            isRunning.set(false)
            return
        }
        vpnInterface = tun

        val executor = Executors.newSingleThreadExecutor()
        workerExecutor = executor
        executor.execute { runDnsLoop(tun) }
    }

    private fun stopVpn() {
        isRunning.set(false)
        workerExecutor?.shutdownNow()
        workerExecutor = null
        runCatching { vpnInterface?.close() }
        vpnInterface = null
        runCatching { stopForeground(STOP_FOREGROUND_REMOVE) }
    }

    private fun runDnsLoop(tun: ParcelFileDescriptor) {
        val input = FileInputStream(tun.fileDescriptor)
        val output = FileOutputStream(tun.fileDescriptor)
        val buffer = ByteArray(MAX_PACKET_SIZE)

        while (isRunning.get()) {
            val length = runCatching { input.read(buffer) }.getOrElse { -1 }
            if (length <= 0) {
                if (!isRunning.get()) break
                continue
            }

            val packet = buffer.copyOf(length)
            handlePacket(packet, output)
        }
    }

    private fun handlePacket(packet: ByteArray, output: FileOutputStream) {
        if (packet.size < 28) return

        // Inspect IPv4 packets only (version == 4).
        val version = (packet[0].toInt() shr 4) and 0x0F
        if (version != 4) return

        val ipHeaderLength = (packet[0].toInt() and 0x0F) * 4
        val protocol = packet[9].toInt() and 0xFF
        // Protocol 17 == UDP
        if (protocol != 17 || packet.size < ipHeaderLength + 8) return

        val srcPort = readUInt16(packet, ipHeaderLength)
        val dstPort = readUInt16(packet, ipHeaderLength + 2)
        if (dstPort != DNS_PORT) return

        val dnsOffset = ipHeaderLength + 8
        val dnsLength = packet.size - dnsOffset
        if (dnsLength < 12) return

        val dnsPayload = packet.copyOfRange(dnsOffset, packet.size)
        val queriedDomain = DnsPacketCodec.extractQueryDomain(dnsPayload) ?: return

        val app = application as? ZaporApplication
        val engine = app?.timerEngine
        val shouldFilter = engine?.isLocked == true

        val isSystemDns = isSystemOrOsDnsDomain(queriedDomain)
        val allowed = if (!shouldFilter || isSystemDns) {
            true
        } else {
            evaluateDomain(queriedDomain, engine!!.allowlist.value.allowedDomains)
        }

        val srcIp = packet.copyOfRange(12, 16)
        val dstIp = packet.copyOfRange(16, 20)

        if (allowed) {
            val upstreamResponse = forwardDnsQuery(dnsPayload) ?: return
            val ipUdpReply = DnsPacketCodec.buildIpv4UdpReply(
                srcIp = dstIp,
                dstIp = srcIp,
                srcPort = dstPort,
                dstPort = srcPort,
                payload = upstreamResponse
            )
            runCatching {
                synchronized(output) {
                    output.write(ipUdpReply)
                }
            }
        } else {
            // Always sinkhole non-allowed domains with NXDOMAIN.
            val nxDomainPayload = DnsPacketCodec.buildNxDomainResponse(dnsPayload)
            val ipUdpReply = DnsPacketCodec.buildIpv4UdpReply(
                srcIp = dstIp,
                dstIp = srcIp,
                srcPort = dstPort,
                dstPort = srcPort,
                payload = nxDomainPayload
            )
            runCatching {
                synchronized(output) {
                    output.write(ipUdpReply)
                }
            }

            // Only trigger BlockedActivity + Deep Focus reset if a user-facing browser/app
            // is actually in the foreground (never during idle or background OS lookups).
            if (isUserFacingAppInForeground()) {
                onDomainBlocked(queriedDomain)
            }
        }
    }

    private fun isUserFacingAppInForeground(): Boolean {
        val foregroundPkg = AppBlockerAccessibilityService.currentForegroundPackage
            ?.trim()
            .orEmpty()
        if (foregroundPkg.isEmpty()) return false
        if (foregroundPkg == packageName) return false
        if (PermissionsHelper.isSystemOrHiddenPackage(this, foregroundPkg)) return false
        return true
    }

    private fun onDomainBlocked(domain: String) {
        val normalized = DomainAllowlistMatcher.normalizeHost(domain)
        if (normalized.isEmpty()) return

        val now = System.currentTimeMillis()
        val lastSeen = domainCooldowns[normalized] ?: 0L
        if (now - lastSeen < DOMAIN_BLOCK_COOLDOWN_MS) return
        if (now - lastGlobalDomainBlockMs < DOMAIN_BLOCK_COOLDOWN_MS) return
        domainCooldowns[normalized] = now
        lastGlobalDomainBlockMs = now

        val app = application as? ZaporApplication ?: return
        val blockEvent = app.timerEngine.onBlocked(
            target = normalized,
            reason = BlockReason.DISALLOWED_DOMAIN_VISITED,
            isDomain = true
        )

        val redirectUrl = ZaporConstants.buildBlockedRedirectUrl(normalized, deepReset = true)
        val blockedIntent = Intent(this, BlockedActivity::class.java).apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
            putExtra(BlockedActivity.EXTRA_BLOCKED_TARGET, normalized)
            putExtra(BlockedActivity.EXTRA_IS_DOMAIN, true)
            putExtra(BlockedActivity.EXTRA_DEEP_RESET, blockEvent.deepFocusWasReset)
            putExtra(BlockedActivity.EXTRA_ROAST_MESSAGE, blockEvent.roastMessage)
            putExtra(BlockedActivity.EXTRA_REDIRECT_URL, redirectUrl)
        }
        runCatching { startActivity(blockedIntent) }
    }

    private fun forwardDnsQuery(queryPayload: ByteArray): ByteArray? {
        for (upstreamHost in UPSTREAM_DNS_SERVERS) {
            val response = runCatching {
                DatagramSocket().use { socket ->
                    protect(socket)
                    socket.soTimeout = UPSTREAM_TIMEOUT_MS
                    val target = InetAddress.getByName(upstreamHost)
                    val request = DatagramPacket(queryPayload, queryPayload.size, target, DNS_PORT)
                    socket.send(request)

                    val replyBuf = ByteArray(1500)
                    val replyPacket = DatagramPacket(replyBuf, replyBuf.size)
                    socket.receive(replyPacket)
                    replyBuf.copyOf(replyPacket.length)
                }
            }.getOrNull()
            if (response != null) return response
        }
        return null
    }

    private fun readUInt16(data: ByteArray, offset: Int): Int {
        return ((data[offset].toInt() and 0xFF) shl 8) or (data[offset + 1].toInt() and 0xFF)
    }

    companion object {
        const val ACTION_START = "com.spandan.zapor.vpn.START"
        const val ACTION_STOP = "com.spandan.zapor.vpn.STOP"

        private const val CHANNEL_ID = "zapor_vpn_shield"
        private const val NOTIFICATION_ID = 4789
        private const val VPN_CLIENT_ADDRESS = "10.8.0.1"
        private const val VIRTUAL_DNS_SERVER = "10.8.0.2"
        private const val DNS_PORT = 53
        private const val MAX_PACKET_SIZE = 32767
        private const val UPSTREAM_TIMEOUT_MS = 2500
        private const val DOMAIN_BLOCK_COOLDOWN_MS = 2000L

        private val UPSTREAM_DNS_SERVERS = listOf("1.1.1.1", "8.8.8.8")

        private val SYSTEM_DNS_EXACT_HOSTS = setOf(
            "dns.google",
            "connectivitycheck.gstatic.com",
            "connectivitycheck.android.com",
            "clients3.google.com",
            "clients1.google.com",
            "clients2.google.com",
            "clients4.google.com",
            "time.android.com",
            "gstatic.com",
            "googleapis.com",
            "ntp.org"
        )

        private val SYSTEM_DNS_SUFFIXES = listOf(
            ".gstatic.com",
            ".googleapis.com",
            ".ntp.org",
            ".in-addr.arpa",
            ".ip6.arpa"
        )

        /**
         * Returns true for OS/system background DNS queries (captive portal checks, NTP,
         * reverse DNS, Google Play Services) that must never trip the BLOCKED! overlay
         * or reset Deep Focus.
         */
        fun isSystemOrOsDnsDomain(domain: String): Boolean {
            val normalized = DomainAllowlistMatcher.normalizeHost(domain)
            if (normalized.isEmpty()) return false
            if (normalized in SYSTEM_DNS_EXACT_HOSTS) return true
            return SYSTEM_DNS_SUFFIXES.any { suffix -> normalized.endsWith(suffix) }
        }

        fun evaluateDomain(
            domain: String,
            allowedDomains: List<String> = ZaporConstants.DEFAULT_ALLOWED_DOMAINS
        ): Boolean {
            if (isSystemOrOsDnsDomain(domain)) return true
            return DomainAllowlistMatcher.isDomainAllowed(domain, allowedDomains)
        }

        fun start(context: Context) {
            val intent = Intent(context, ZaporVpnService::class.java).apply {
                action = ACTION_START
            }
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                context.startForegroundService(intent)
            } else {
                context.startService(intent)
            }
        }

        fun stop(context: Context) {
            val intent = Intent(context, ZaporVpnService::class.java).apply {
                action = ACTION_STOP
            }
            context.startService(intent)
        }
    }
}

/**
 * Pure Kotlin helper for parsing DNS query domains and building IPv4+UDP replies.
 */
object DnsPacketCodec {

    fun extractQueryDomain(dnsPayload: ByteArray): String? {
        if (dnsPayload.size < 13) return null
        val qdCount = ((dnsPayload[4].toInt() and 0xFF) shl 8) or (dnsPayload[5].toInt() and 0xFF)
        if (qdCount < 1) return null

        val labels = mutableListOf<String>()
        var offset = 12
        var guard = 0
        while (offset < dnsPayload.size && guard < 128) {
            guard++
            val len = dnsPayload[offset].toInt() and 0xFF
            if (len == 0) break
            // Reject compression pointers in query section for safety.
            if ((len and 0xC0) != 0) return null
            offset++
            if (offset + len > dnsPayload.size) return null
            labels.add(String(dnsPayload, offset, len, Charsets.US_ASCII))
            offset += len
        }
        return if (labels.isEmpty()) null else labels.joinToString(".").lowercase()
    }

    fun buildNxDomainResponse(queryPayload: ByteArray): ByteArray {
        val response = queryPayload.copyOf()
        if (response.size >= 12) {
            // Set QR=1 (response), preserve OPCODE & RD, clear RA, set RCODE=3 (NXDOMAIN).
            response[2] = ((response[2].toInt() and 0x79) or 0x80).toByte()
            response[3] = 0x83.toByte()
            // Zero out ANCOUNT, NSCOUNT, ARCOUNT
            for (i in 6 until 12) {
                response[i] = 0
            }
        }
        return response
    }

    fun buildIpv4UdpReply(
        srcIp: ByteArray,
        dstIp: ByteArray,
        srcPort: Int,
        dstPort: Int,
        payload: ByteArray
    ): ByteArray {
        val ipHeaderLen = 20
        val udpHeaderLen = 8
        val totalLen = ipHeaderLen + udpHeaderLen + payload.size
        val buffer = ByteBuffer.allocate(totalLen)

        // IPv4 header
        buffer.put(0x45.toByte()) // Version 4, IHL 5
        buffer.put(0x00.toByte()) // DSCP / ECN
        buffer.putShort(totalLen.toShort())
        buffer.putShort(0.toShort()) // Identification
        buffer.putShort(0x4000.toShort()) // Don't Fragment
        buffer.put(64.toByte()) // TTL
        buffer.put(17.toByte()) // Protocol: UDP
        buffer.putShort(0.toShort()) // Header checksum placeholder
        buffer.put(srcIp, 0, 4)
        buffer.put(dstIp, 0, 4)

        val packet = buffer.array()
        val checksum = computeIpv4Checksum(packet, ipHeaderLen)
        packet[10] = ((checksum shr 8) and 0xFF).toByte()
        packet[11] = (checksum and 0xFF).toByte()

        // UDP header
        buffer.putShort(srcPort.toShort())
        buffer.putShort(dstPort.toShort())
        buffer.putShort((udpHeaderLen + payload.size).toShort())
        buffer.putShort(0.toShort()) // UDP checksum optional for IPv4

        // DNS payload
        buffer.put(payload)
        return packet
    }

    private fun computeIpv4Checksum(header: ByteArray, length: Int): Int {
        var sum = 0L
        var i = 0
        while (i < length) {
            val high = (header[i].toInt() and 0xFF) shl 8
            val low = if (i + 1 < length) header[i + 1].toInt() and 0xFF else 0
            sum += (high or low)
            i += 2
        }
        while ((sum shr 16) != 0L) {
            sum = (sum and 0xFFFF) + (sum shr 16)
        }
        return (sum.inv() and 0xFFFF).toInt()
    }
}
