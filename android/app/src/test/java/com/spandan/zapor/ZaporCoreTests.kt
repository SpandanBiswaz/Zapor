package com.spandan.zapor

import com.spandan.zapor.blocker.DnsPacketCodec
import com.spandan.zapor.blocker.ZaporVpnService
import com.spandan.zapor.data.AchievementCatalog
import com.spandan.zapor.data.AllowlistConfig
import com.spandan.zapor.data.BlockReason
import com.spandan.zapor.data.DomainAllowlistMatcher
import com.spandan.zapor.data.RoastMessages
import com.spandan.zapor.data.SessionMode
import com.spandan.zapor.data.StreakAndAchievementEvaluator
import com.spandan.zapor.data.StreakState
import com.spandan.zapor.engine.DualTimerEngine
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ZaporCoreTests {

    @Test
    fun roastMessagesMatchCanonicalSeven() {
        assertEquals("BLOCKED!", RoastMessages.HEADLINE)
        assertEquals("Spandan thinks it's bad to be distracted", RoastMessages.SUB_MESSAGE)
        assertEquals(7, RoastMessages.rotatingRoasts.size)
        assertEquals(
            "Spandan is watching your Deep Focus timer burn to 00:00...",
            RoastMessages.rotatingRoasts.first()
        )
        assertEquals(
            "Task failed successfully: you got caught by your own blocker.",
            RoastMessages.rotatingRoasts.last()
        )
    }

    @Test
    fun dualTimerResetsDeepFocusWithoutResettingCurrentFocus() {
        var now = 1_000_000L
        val engine = DualTimerEngine(preferences = null, nowMs = { now })

        engine.startLockdown(selectedMode = SessionMode.STRICT_STOPWATCH)
        now += 120_000L

        engine.onBlocked("Instagram", BlockReason.DISALLOWED_APP_SWITCHED)
        val afterReset = engine.snapshot.value

        assertEquals(120L, afterReset.currentFocusSeconds)
        assertEquals(0L, afterReset.deepFocusSeconds)
        assertEquals(1, afterReset.slipUpCount)
        assertEquals(120L, afterReset.deepFocusRecordSeconds)
    }

    @Test
    fun customTimerBlocksEarlyStop() {
        var now = 5_000_000L
        val engine = DualTimerEngine(preferences = null, nowMs = { now })

        engine.startLockdown(selectedMode = SessionMode.CUSTOM_TIMER, durationSeconds = 1800L)
        now += 600_000L

        assertFalse(engine.tryStopSession(strictConfirmed = true))
        assertTrue(engine.isLocked)
    }

    @Test
    fun domainMatcherAllowsExactAndSubdomainOnly() {
        val allowed = listOf("ncert.nic.in", "github.com", "khanacademy.org", "zapor.pages.dev")
        assertTrue(DomainAllowlistMatcher.isDomainAllowed("github.com", allowed))
        assertTrue(DomainAllowlistMatcher.isDomainAllowed("docs.github.com", allowed))
        assertTrue(DomainAllowlistMatcher.isDomainAllowed("https://zapor.pages.dev/blocked", allowed))
        assertFalse(DomainAllowlistMatcher.isDomainAllowed("notgithub.com", allowed))
        assertFalse(DomainAllowlistMatcher.isDomainAllowed("instagram.com", allowed))
    }

    @Test
    fun dnsCodecParsesQueryAndBuildsNxDomain() {
        // Minimal DNS query header + QNAME "example.com" + QTYPE A + QCLASS IN
        val query = byteArrayOf(
            0x12, 0x34, 0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x07, 'e'.code.toByte(), 'x'.code.toByte(), 'a'.code.toByte(), 'm'.code.toByte(),
            'p'.code.toByte(), 'l'.code.toByte(), 'e'.code.toByte(),
            0x03, 'c'.code.toByte(), 'o'.code.toByte(), 'm'.code.toByte(),
            0x00, 0x00, 0x01, 0x00, 0x01
        )
        assertEquals("example.com", DnsPacketCodec.extractQueryDomain(query))
        val reply = DnsPacketCodec.buildNxDomainResponse(query)
        assertEquals(0x83.toByte(), reply[3])
    }

    @Test
    fun systemDnsAutoAllowsBackgroundOsQueries() {
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("dns.google"))
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("connectivitycheck.gstatic.com"))
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("fonts.gstatic.com"))
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("play.googleapis.com"))
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("clients3.google.com"))
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("time.android.com"))
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("pool.ntp.org"))
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("1.0.0.127.in-addr.arpa"))
        assertTrue(ZaporVpnService.isSystemOrOsDnsDomain("1.0.0.0.ip6.arpa"))
        assertFalse(ZaporVpnService.isSystemOrOsDnsDomain("instagram.com"))
        assertFalse(ZaporVpnService.isSystemOrOsDnsDomain("youtube.com"))
        assertFalse(ZaporVpnService.isSystemOrOsDnsDomain("reddit.com"))
    }

    @Test
    fun defaultAllowedAppsIncludeCanonicalFive() {
        val pkgs = AllowlistConfig.DEFAULT_ALLOWED_APPS.map { it.packageName }.toSet()
        assertTrue("com.android.chrome" in pkgs)
        assertTrue("com.google.android.googlequicksearchbox" in pkgs)
        assertTrue("com.google.android.youtube" in pkgs)
        assertTrue("com.google.android.apps.bard" in pkgs)
        assertTrue("com.openai.chatgpt" in pkgs)
        assertEquals(5, pkgs.size)
    }

    @Test
    fun dailyStreakAdvancesOncePerCalendarDayAndResetsOnGap() {
        var streak = StreakState()
        streak = StreakAndAchievementEvaluator.advanceStreak(streak, "2026-12-20")
        assertEquals(1, streak.currentStreakDays)
        assertEquals(1, streak.longestStreakDays)

        // Same day does not double-increment
        streak = StreakAndAchievementEvaluator.advanceStreak(streak, "2026-12-20")
        assertEquals(1, streak.currentStreakDays)

        // Next day increments
        streak = StreakAndAchievementEvaluator.advanceStreak(streak, "2026-12-21")
        streak = StreakAndAchievementEvaluator.advanceStreak(streak, "2026-12-22")
        assertEquals(3, streak.currentStreakDays)
        assertEquals(3, streak.longestStreakDays)

        // Gap resets current streak while preserving longest
        streak = StreakAndAchievementEvaluator.advanceStreak(streak, "2026-12-25")
        assertEquals(1, streak.currentStreakDays)
        assertEquals(3, streak.longestStreakDays)
    }

    @Test
    fun sessionQualificationAndAchievementUnlocksWork() {
        assertTrue(StreakAndAchievementEvaluator.doesSessionQualify(SessionMode.CUSTOM_TIMER, 1800L, true))
        assertFalse(StreakAndAchievementEvaluator.doesSessionQualify(SessionMode.CUSTOM_TIMER, 600L, false))
        assertFalse(StreakAndAchievementEvaluator.doesSessionQualify(SessionMode.STRICT_STOPWATCH, 299L, false))
        assertTrue(StreakAndAchievementEvaluator.doesSessionQualify(SessionMode.STRICT_STOPWATCH, 300L, false))

        assertEquals(6, AchievementCatalog.all.size)
        val unlocked = StreakAndAchievementEvaluator.evaluateUnlocks(
            existingUnlocked = emptyMap(),
            nowMs = 123456L,
            streakState = StreakState(currentStreakDays = 3, longestStreakDays = 3, lastCompletedSessionDate = "2026-12-22"),
            bestDeepFocusSeconds = 3600L,
            sessionCompletedQualifying = true,
            sessionSlipUpCount = 0
        )
        assertTrue(AchievementCatalog.FIRST_BOLT in unlocked)
        assertTrue(AchievementCatalog.CLEAN_RUN in unlocked)
        assertTrue(AchievementCatalog.DEEP_15 in unlocked)
        assertTrue(AchievementCatalog.DEEP_60 in unlocked)
        assertTrue(AchievementCatalog.STREAK_3 in unlocked)
        assertFalse(AchievementCatalog.STREAK_7 in unlocked)
    }
}
