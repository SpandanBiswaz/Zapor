package com.spandan.zapor.data

import com.spandan.zapor.ZaporConstants

/**
 * Lockdown timer operating modes matching Zapor.Core.Models.SessionMode.
 */
enum class SessionMode {
    CUSTOM_TIMER,
    STRICT_STOPWATCH
}

/**
 * High-level lifecycle states matching Zapor.Core.Models.SessionState.
 */
enum class SessionState {
    IDLE,
    ACTIVE_LOCKED,
    BLOCKED_OVERLAY,
    COMPLETED
}

/**
 * Trigger reason that raised the fullscreen BLOCKED! overlay and reset Deep Focus Time.
 */
enum class BlockReason {
    DISALLOWED_APP_SWITCHED,
    DISALLOWED_APP_LAUNCHED,
    SETTINGS_ANTI_BYPASS,
    DISALLOWED_DOMAIN_VISITED
}

/**
 * Represents an allowed Android application entry on the default-deny allowlist.
 */
data class AllowedAppEntry(
    val displayName: String,
    val packageName: String
)

/**
 * Allowlist-first ("default deny") configuration matching Firestore `allowlist` field.
 */
data class AllowlistConfig(
    val allowedApps: List<AllowedAppEntry> = emptyList(),
    val allowedDomains: List<String> = ZaporConstants.DEFAULT_ALLOWED_DOMAINS
) {
    companion object {
        val DEFAULT_ALLOWED_APPS: List<AllowedAppEntry> = listOf(
            AllowedAppEntry(displayName = "Chrome", packageName = "com.android.chrome"),
            AllowedAppEntry(
                displayName = "Google",
                packageName = "com.google.android.googlequicksearchbox"
            ),
            AllowedAppEntry(displayName = "YouTube", packageName = "com.google.android.youtube"),
            AllowedAppEntry(displayName = "Gemini", packageName = "com.google.android.apps.bard"),
            AllowedAppEntry(displayName = "ChatGPT", packageName = "com.openai.chatgpt")
        )

        fun createDefault(
            installedDefaultApps: List<AllowedAppEntry> = emptyList()
        ): AllowlistConfig = AllowlistConfig(
            allowedApps = installedDefaultApps,
            allowedDomains = ZaporConstants.DEFAULT_ALLOWED_DOMAINS
        )
    }
}

/**
 * Serializable active lock state matching Firestore `activeLockState` field.
 */
data class ActiveLockState(
    val sessionStart: Long? = null,
    val deepFocusStart: Long? = null,
    val mode: SessionMode = SessionMode.CUSTOM_TIMER,
    val durationSeconds: Long = ZaporConstants.DEFAULT_CUSTOM_DURATION_SECONDS,
    val isActive: Boolean = false,
    val slipUpCount: Int = 0
)

/**
 * Completed or ended lockdown session entry matching Firestore `sessionHistory`.
 */
data class SessionHistoryEntry(
    val sessionId: String,
    val platform: String = "android",
    val mode: SessionMode,
    val startedAt: Long,
    val endedAt: Long,
    val totalFocusSeconds: Long,
    val bestDeepFocusSeconds: Long,
    val slipUpCount: Int
)

/**
 * Details describing a distraction violation that triggered the BLOCKED! overlay.
 */
data class BlockEvent(
    val reason: BlockReason,
    val target: String,
    val occurredAt: Long,
    val headline: String,
    val subMessage: String,
    val roastMessage: String,
    val deepFocusWasReset: Boolean,
    val isDomain: Boolean = false,
    val redirectUrl: String? = null
)

/**
 * Cross-platform Firestore document schema (`users/{userId}/zapor/state`).
 */
data class SyncDocument(
    val schemaVersion: Int = 1,
    val userId: String = "",
    val accountEmail: String? = null,
    val allowlist: AllowlistConfig = AllowlistConfig.createDefault(),
    val activeLockState: ActiveLockState = ActiveLockState(),
    val deepFocusRecord: Long = 0L,
    val sessionHistory: List<SessionHistoryEntry> = emptyList(),
    val updatedAt: Long = System.currentTimeMillis()
)

/**
 * Immutable snapshot emitted by DualTimerEngine's StateFlow.
 */
data class FocusSnapshot(
    val state: SessionState = SessionState.IDLE,
    val mode: SessionMode = SessionMode.CUSTOM_TIMER,
    val currentFocusSeconds: Long = ZaporConstants.DEFAULT_CUSTOM_DURATION_SECONDS,
    val deepFocusSeconds: Long = 0L,
    val deepFocusRecordSeconds: Long = 0L,
    val customDurationSeconds: Long = ZaporConstants.DEFAULT_CUSTOM_DURATION_SECONDS,
    val slipUpCount: Int = 0,
    val isConfigReadOnly: Boolean = false,
    val canEndSession: Boolean = true,
    val lastBlockEvent: BlockEvent? = null,
    val sessionHistory: List<SessionHistoryEntry> = emptyList(),
    val streakState: StreakState = StreakState(),
    val achievements: List<AchievementBadge> = AchievementCatalog.toBadges(emptyMap())
)

/**
 * Helper for pure default-deny domain allowlist matching.
 * Mirrors Zapor.Network.Services.AllowlistDomainMatcher.
 */
object DomainAllowlistMatcher {

    fun normalizeHost(hostOrUrl: String): String {
        val trimmed = hostOrUrl.trim()
        if (trimmed.isEmpty()) return ""

        val withoutScheme = trimmed
            .removePrefix("https://")
            .removePrefix("http://")
            .removePrefix("HTTPS://")
            .removePrefix("HTTP://")

        return withoutScheme
            .substringBefore('/')
            .substringBefore('?')
            .substringBefore('#')
            .substringBefore(':')
            .trimEnd('.')
            .lowercase()
    }

    fun isDomainAllowed(hostOrUrl: String, allowedDomains: List<String>): Boolean {
        val candidate = normalizeHost(hostOrUrl)
        if (candidate.isEmpty()) return false

        // Always keep loopback and the Zapor blocked page reachable.
        if (candidate == "127.0.0.1" || candidate == "localhost" || candidate == "::1") {
            return true
        }

        for (rawAllowed in allowedDomains) {
            val allowed = normalizeHost(rawAllowed)
            if (allowed.isEmpty()) continue
            if (candidate == allowed || candidate.endsWith(".$allowed")) {
                return true
            }
        }

        return false
    }
}
