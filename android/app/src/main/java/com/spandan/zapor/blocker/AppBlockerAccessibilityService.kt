package com.spandan.zapor.blocker

import android.accessibilityservice.AccessibilityService
import android.content.Intent
import android.view.accessibility.AccessibilityEvent
import com.spandan.zapor.ZaporApplication
import com.spandan.zapor.ZaporConstants
import com.spandan.zapor.data.BlockReason
import com.spandan.zapor.ui.BlockedActivity
import com.spandan.zapor.ui.PermissionsHelper

/**
 * AccessibilityService listening to TYPE_WINDOW_STATE_CHANGED for foreground package switches.
 *
 * While a lockdown session is active:
 *  - Dynamically auto-allows Zapor itself, core OS components, all launchers, enabled IMEs,
 *    and non-launchable background services via [PermissionsHelper.isSystemOrHiddenPackage].
 *  - Explicitly keeps `com.android.settings` blocked (App Info / Force Stop / Uninstall guard).
 *  - Blocks user-facing non-allowlisted apps (including Chrome, YouTube, Play Store, etc. unless
 *    allowlisted) with an ~800ms debounce to avoid spam-launching [BlockedActivity].
 */
class AppBlockerAccessibilityService : AccessibilityService() {

    private var lastBlockedPackage: String? = null
    private var lastBlockedAtMs: Long = 0L

    override fun onAccessibilityEvent(event: AccessibilityEvent?) {
        if (event == null || event.eventType != AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED) {
            return
        }

        val foregroundPkg = event.packageName?.toString()?.trim().orEmpty()
        if (foregroundPkg.isEmpty()) return

        // Share current foreground package so ZaporVpnService knows whether a user-facing app
        // is actually open before raising the fullscreen BLOCKED! overlay on DNS lookups.
        currentForegroundPackage = foregroundPkg

        val app = application as? ZaporApplication ?: return
        val engine = app.timerEngine
        if (!engine.isLocked) {
            lastBlockedPackage = null
            return
        }

        // Always allow Zapor itself so BlockedActivity and Dashboard remain visible.
        if (foregroundPkg == packageName) return

        // Always block Android Settings mid-lockdown (prevents App Info / Force Stop / Uninstall).
        val isSettingsBypassAttempt = foregroundPkg in ZaporConstants.ALWAYS_BLOCKED_PACKAGES

        if (!isSettingsBypassAttempt) {
            // Auto-allow invisible services, overlays, launchers, keyboards, and core OS packages.
            if (PermissionsHelper.isSystemOrHiddenPackage(this, foregroundPkg)) return
            if (engine.isPackageAllowed(foregroundPkg)) return
        }

        // Anti-loop debounce (~800ms) so rapid window transitions cannot spam BlockedActivity.
        val now = System.currentTimeMillis()
        if (now - lastBlockedAtMs < BLOCK_DEBOUNCE_MS) {
            if (foregroundPkg == lastBlockedPackage) return
        }
        lastBlockedPackage = foregroundPkg
        lastBlockedAtMs = now

        val reason = if (isSettingsBypassAttempt) {
            BlockReason.SETTINGS_ANTI_BYPASS
        } else {
            BlockReason.DISALLOWED_APP_SWITCHED
        }

        val displayLabel = resolveAppLabel(foregroundPkg)
        val blockEvent = engine.onBlocked(
            target = displayLabel,
            reason = reason,
            isDomain = false
        )

        val blockedIntent = Intent(this, BlockedActivity::class.java).apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
            putExtra(BlockedActivity.EXTRA_BLOCKED_TARGET, blockEvent.target)
            putExtra(BlockedActivity.EXTRA_IS_DOMAIN, false)
            putExtra(BlockedActivity.EXTRA_DEEP_RESET, blockEvent.deepFocusWasReset)
            putExtra(BlockedActivity.EXTRA_ROAST_MESSAGE, blockEvent.roastMessage)
        }
        startActivity(blockedIntent)
    }

    override fun onInterrupt() {
        // No-op: service stays registered until user disables it outside lockdown.
    }

    override fun onDestroy() {
        currentForegroundPackage = null
        super.onDestroy()
    }

    private fun resolveAppLabel(pkg: String): String {
        return runCatching {
            val info = packageManager.getApplicationInfo(pkg, 0)
            packageManager.getApplicationLabel(info).toString()
        }.getOrElse { pkg }
    }

    companion object {
        private const val BLOCK_DEBOUNCE_MS = 800L

        @Volatile
        var currentForegroundPackage: String? = null
            internal set
    }
}
