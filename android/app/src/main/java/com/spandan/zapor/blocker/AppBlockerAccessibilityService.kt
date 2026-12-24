package com.spandan.zapor.blocker

import android.accessibilityservice.AccessibilityService
import android.content.Intent
import android.view.accessibility.AccessibilityEvent
import android.view.inputmethod.InputMethodManager
import com.spandan.zapor.ZaporApplication
import com.spandan.zapor.ZaporConstants
import com.spandan.zapor.data.BlockReason
import com.spandan.zapor.ui.BlockedActivity

/**
 * AccessibilityService listening to TYPE_WINDOW_STATE_CHANGED for foreground package switches.
 *
 * While a lockdown session is active:
 *  - Unconditionally blocks `com.android.settings` (App Info / Uninstall anti-bypass).
 *  - Allows Zapor itself, System UI, active IME keyboards, and the default Home launcher.
 *  - Immediately launches BlockedActivity and calls DualTimerEngine.onBlocked() for any
 *    non-allowlisted package.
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
            if (isSystemExemptPackage(foregroundPkg)) return
            if (engine.isPackageAllowed(foregroundPkg)) return
        }

        // Debounce rapid duplicate window events for the same package.
        val now = System.currentTimeMillis()
        if (foregroundPkg == lastBlockedPackage && now - lastBlockedAtMs < BLOCK_DEBOUNCE_MS) {
            return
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

    private fun isSystemExemptPackage(pkg: String): Boolean {
        if (pkg == SYSTEM_UI_PACKAGE) return true
        if (pkg == getDefaultLauncherPackage()) return true
        if (pkg in getEnabledImePackages()) return true
        return false
    }

    private fun getDefaultLauncherPackage(): String? {
        val homeIntent = Intent(Intent.ACTION_MAIN).apply {
            addCategory(Intent.CATEGORY_HOME)
        }
        val resolveInfo = packageManager.resolveActivity(homeIntent, 0)
        return resolveInfo?.activityInfo?.packageName
    }

    private fun getEnabledImePackages(): Set<String> {
        val imm = getSystemService(INPUT_METHOD_SERVICE) as? InputMethodManager ?: return emptySet()
        return runCatching {
            imm.enabledInputMethodList.mapNotNull { it.packageName }.toSet()
        }.getOrDefault(emptySet())
    }

    private fun resolveAppLabel(pkg: String): String {
        return runCatching {
            val info = packageManager.getApplicationInfo(pkg, 0)
            packageManager.getApplicationLabel(info).toString()
        }.getOrElse { pkg }
    }

    companion object {
        private const val SYSTEM_UI_PACKAGE = "com.android.systemui"
        private const val BLOCK_DEBOUNCE_MS = 1200L
    }
}
