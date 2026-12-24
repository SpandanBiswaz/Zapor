package com.spandan.zapor.data

import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.format.DateTimeFormatter

/**
 * Daily streak state persisted locally in ZaporPreferences.
 * `lastCompletedSessionDate` uses ISO-8601 `yyyy-MM-dd`.
 */
data class StreakState(
    val currentStreakDays: Int = 0,
    val longestStreakDays: Int = 0,
    val lastCompletedSessionDate: String? = null
)

/**
 * Static definition of a zero-bloat Zapor achievement badge.
 */
data class AchievementDefinition(
    val id: String,
    val title: String,
    val description: String
)

/**
 * Runtime view of an achievement badge rendered in the Dashboard Achievements card.
 */
data class AchievementBadge(
    val id: String,
    val title: String,
    val description: String,
    val isUnlocked: Boolean,
    val unlockedAtMs: Long? = null
)

/**
 * Canonical catalog of 6 lightweight achievement badges.
 */
object AchievementCatalog {
    const val FIRST_BOLT = "first_bolt"
    const val CLEAN_RUN = "clean_run"
    const val DEEP_15 = "deep_15"
    const val DEEP_60 = "deep_60"
    const val STREAK_3 = "streak_3"
    const val STREAK_7 = "streak_7"

    val all: List<AchievementDefinition> = listOf(
        AchievementDefinition(
            id = FIRST_BOLT,
            title = "First Bolt",
            description = "Complete your first focus session"
        ),
        AchievementDefinition(
            id = CLEAN_RUN,
            title = "Clean Run",
            description = "Finish a session with 0 slip-ups"
        ),
        AchievementDefinition(
            id = DEEP_15,
            title = "Deep 15",
            description = "Hit 15:00 unbroken Deep Focus"
        ),
        AchievementDefinition(
            id = DEEP_60,
            title = "Deep 60",
            description = "Hit 01:00:00 unbroken Deep Focus"
        ),
        AchievementDefinition(
            id = STREAK_3,
            title = "3-Day Streak",
            description = "Study 3 days in a row"
        ),
        AchievementDefinition(
            id = STREAK_7,
            title = "7-Day Streak",
            description = "Study 7 days in a row"
        )
    )

    fun toBadges(unlockedMap: Map<String, Long>): List<AchievementBadge> {
        return all.map { def ->
            val unlockedAt = unlockedMap[def.id]
            AchievementBadge(
                id = def.id,
                title = def.title,
                description = def.description,
                isUnlocked = unlockedAt != null,
                unlockedAtMs = unlockedAt
            )
        }
    }
}

/**
 * Pure evaluator for Daily Streaks and Achievement unlocks.
 */
object StreakAndAchievementEvaluator {
    const val MIN_STRICT_STOPWATCH_QUALIFY_SECONDS = 5L * 60L
    const val DEEP_15_SECONDS = 15L * 60L
    const val DEEP_60_SECONDS = 60L * 60L

    private val ISO_DATE: DateTimeFormatter = DateTimeFormatter.ISO_LOCAL_DATE

    fun toIsoDate(epochMs: Long, zoneId: ZoneId = ZoneId.systemDefault()): String {
        return Instant.ofEpochMilli(epochMs).atZone(zoneId).toLocalDate().format(ISO_DATE)
    }

    /**
     * Returns true when a completed session qualifies to count toward daily streaks
     * and session-completion achievements:
     *  - CUSTOM_TIMER reached 00:00 (`completedNaturally == true`)
     *  - STRICT_STOPWATCH lasted at least 5 minutes
     */
    fun doesSessionQualify(
        mode: SessionMode,
        totalFocusSeconds: Long,
        customTimerReachedZero: Boolean
    ): Boolean {
        return when (mode) {
            SessionMode.CUSTOM_TIMER -> customTimerReachedZero
            SessionMode.STRICT_STOPWATCH -> totalFocusSeconds >= MIN_STRICT_STOPWATCH_QUALIFY_SECONDS
        }
    }

    /**
     * Increments the daily streak once per calendar day when a qualifying session completes.
     */
    fun advanceStreak(current: StreakState, completedDateIso: String): StreakState {
        val today = runCatching { LocalDate.parse(completedDateIso, ISO_DATE) }.getOrNull()
            ?: return current

        val lastDate = current.lastCompletedSessionDate
            ?.let { runCatching { LocalDate.parse(it, ISO_DATE) }.getOrNull() }

        val nextCurrent = when {
            lastDate == null -> 1
            lastDate == today -> current.currentStreakDays.coerceAtLeast(1)
            lastDate == today.minusDays(1) -> current.currentStreakDays + 1
            lastDate.isAfter(today) -> current.currentStreakDays.coerceAtLeast(1)
            else -> 1
        }

        return StreakState(
            currentStreakDays = nextCurrent,
            longestStreakDays = maxOf(current.longestStreakDays, nextCurrent),
            lastCompletedSessionDate = today.format(ISO_DATE)
        )
    }

    /**
     * Computes newly unlocked achievement IDs given updated streak, deep focus record,
     * and session completion metadata.
     */
    fun evaluateUnlocks(
        existingUnlocked: Map<String, Long>,
        nowMs: Long,
        streakState: StreakState,
        bestDeepFocusSeconds: Long,
        sessionCompletedQualifying: Boolean,
        sessionSlipUpCount: Int
    ): Map<String, Long> {
        val updated = existingUnlocked.toMutableMap()

        fun unlock(id: String) {
            if (!updated.containsKey(id)) {
                updated[id] = nowMs
            }
        }

        if (sessionCompletedQualifying) {
            unlock(AchievementCatalog.FIRST_BOLT)
            if (sessionSlipUpCount == 0) {
                unlock(AchievementCatalog.CLEAN_RUN)
            }
        }

        if (bestDeepFocusSeconds >= DEEP_15_SECONDS) {
            unlock(AchievementCatalog.DEEP_15)
        }
        if (bestDeepFocusSeconds >= DEEP_60_SECONDS) {
            unlock(AchievementCatalog.DEEP_60)
        }
        if (streakState.longestStreakDays >= 3 || streakState.currentStreakDays >= 3) {
            unlock(AchievementCatalog.STREAK_3)
        }
        if (streakState.longestStreakDays >= 7 || streakState.currentStreakDays >= 7) {
            unlock(AchievementCatalog.STREAK_7)
        }

        return updated
    }
}
