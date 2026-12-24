package com.spandan.zapor.engine

import com.spandan.zapor.ZaporConstants
import com.spandan.zapor.data.AchievementCatalog
import com.spandan.zapor.data.ActiveLockState
import com.spandan.zapor.data.AllowedAppEntry
import com.spandan.zapor.data.AllowlistConfig
import com.spandan.zapor.data.BlockEvent
import com.spandan.zapor.data.BlockReason
import com.spandan.zapor.data.DomainAllowlistMatcher
import com.spandan.zapor.data.FocusSnapshot
import com.spandan.zapor.data.RoastMessages
import com.spandan.zapor.data.SessionHistoryEntry
import com.spandan.zapor.data.SessionMode
import com.spandan.zapor.data.SessionState
import com.spandan.zapor.data.StreakAndAchievementEvaluator
import com.spandan.zapor.data.StreakState
import com.spandan.zapor.data.ZaporPreferences
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import java.util.UUID

/**
 * StateFlow-driven dual-timer engine shared across UI, AccessibilityService, VpnService,
 * and BlockedActivity:
 *
 *  1. Current Focus Time: countdown (CUSTOM_TIMER) or count-up (STRICT_STOPWATCH).
 *     Does NOT reset on slip-ups.
 *  2. Deep Focus Time: unbroken streak since the last violation.
 *     RESETS immediately to 00:00 on every blocked app or domain trigger.
 */
class DualTimerEngine(
    private val preferences: ZaporPreferences? = null,
    private val nowMs: () -> Long = { System.currentTimeMillis() }
) {
    private val lock = Any()
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    private var tickerJob: Job? = null

    private var sessionStartMs: Long? = null
    private var deepFocusStartMs: Long? = null
    private var mode: SessionMode = SessionMode.CUSTOM_TIMER
    private var customDurationSeconds: Long = ZaporConstants.DEFAULT_CUSTOM_DURATION_SECONDS
    private var sessionState: SessionState = SessionState.IDLE
    private var slipUpCount: Int = 0
    private var bestDeepFocusThisSessionSeconds: Long = 0L
    private var deepFocusRecordSeconds: Long = 0L
    private var lastBlockEvent: BlockEvent? = null
    private var sessionHistory: List<SessionHistoryEntry> = emptyList()
    private var streakState: StreakState = StreakState()
    private var unlockedAchievements: Map<String, Long> = emptyMap()

    private val _allowlist = MutableStateFlow(AllowlistConfig.createDefault())
    val allowlist: StateFlow<AllowlistConfig> = _allowlist.asStateFlow()

    private val _snapshot = MutableStateFlow(FocusSnapshot())
    val snapshot: StateFlow<FocusSnapshot> = _snapshot.asStateFlow()

    init {
        restoreFromPreferences()
    }

    val isLocked: Boolean
        get() = synchronized(lock) {
            sessionState == SessionState.ACTIVE_LOCKED || sessionState == SessionState.BLOCKED_OVERLAY
        }

    fun selectMode(newMode: SessionMode) {
        synchronized(lock) {
            if (sessionState == SessionState.ACTIVE_LOCKED || sessionState == SessionState.BLOCKED_OVERLAY) {
                return
            }
            mode = newMode
            if (sessionState == SessionState.COMPLETED) {
                sessionState = SessionState.IDLE
            }
            persistLockStateLocked()
            emitSnapshotLocked(nowMs())
        }
    }

    fun setCustomDurationSeconds(seconds: Long) {
        synchronized(lock) {
            if (sessionState == SessionState.ACTIVE_LOCKED || sessionState == SessionState.BLOCKED_OVERLAY) {
                return
            }
            customDurationSeconds = seconds.coerceIn(60L, 12L * 3600L)
            if (sessionState == SessionState.COMPLETED) {
                sessionState = SessionState.IDLE
            }
            persistLockStateLocked()
            emitSnapshotLocked(nowMs())
        }
    }

    fun toggleAllowedApp(app: AllowedAppEntry) {
        synchronized(lock) {
            if (isLocked) return
            val current = _allowlist.value
            val exists = current.allowedApps.any { it.packageName == app.packageName }
            val updatedApps = if (exists) {
                current.allowedApps.filterNot { it.packageName == app.packageName }
            } else {
                (current.allowedApps + app).sortedBy { it.displayName.lowercase() }
            }
            val updated = current.copy(allowedApps = updatedApps)
            _allowlist.value = updated
            preferences?.saveAllowlist(updated)
        }
    }

    fun addAllowedDomain(rawDomain: String): Boolean {
        val normalized = DomainAllowlistMatcher.normalizeHost(rawDomain)
        if (normalized.isEmpty() || !normalized.contains('.')) return false

        synchronized(lock) {
            if (isLocked) return false
            val current = _allowlist.value
            if (current.allowedDomains.any { it.equals(normalized, ignoreCase = true) }) {
                return false
            }
            val updated = current.copy(allowedDomains = current.allowedDomains + normalized)
            _allowlist.value = updated
            preferences?.saveAllowlist(updated)
            return true
        }
    }

    fun removeAllowedDomain(domain: String) {
        synchronized(lock) {
            if (isLocked) return
            val current = _allowlist.value
            val updated = current.copy(
                allowedDomains = current.allowedDomains.filterNot { it.equals(domain, ignoreCase = true) }
            )
            _allowlist.value = updated
            preferences?.saveAllowlist(updated)
        }
    }

    fun startLockdown(selectedMode: SessionMode? = null, durationSeconds: Long? = null) {
        synchronized(lock) {
            val now = nowMs()
            selectedMode?.let { mode = it }
            durationSeconds?.let { customDurationSeconds = it.coerceIn(60L, 12L * 3600L) }

            sessionStartMs = now
            deepFocusStartMs = now
            slipUpCount = 0
            bestDeepFocusThisSessionSeconds = 0L
            lastBlockEvent = null
            sessionState = SessionState.ACTIVE_LOCKED

            persistLockStateLocked()
            emitSnapshotLocked(now)
            ensureTickerRunningLocked()
        }
    }

    /**
     * Immediately resets Deep Focus Time to 00:00 while leaving Current Focus Time untouched.
     */
    fun onBlocked(
        target: String,
        reason: BlockReason,
        isDomain: Boolean = false
    ): BlockEvent {
        synchronized(lock) {
            val now = nowMs()
            val safeTarget = target.trim().ifBlank { "unknown" }
            val wasLocked = sessionState == SessionState.ACTIVE_LOCKED ||
                sessionState == SessionState.BLOCKED_OVERLAY

            if (wasLocked) {
                updateDeepFocusRecordsLocked(now)
                deepFocusStartMs = now
                slipUpCount += 1
                sessionState = SessionState.BLOCKED_OVERLAY
                persistLockStateLocked()
            }

            val event = BlockEvent(
                reason = reason,
                target = safeTarget,
                occurredAt = now,
                headline = RoastMessages.HEADLINE,
                subMessage = RoastMessages.SUB_MESSAGE,
                roastMessage = RoastMessages.next(),
                deepFocusWasReset = wasLocked,
                isDomain = isDomain,
                redirectUrl = if (isDomain) {
                    ZaporConstants.buildBlockedRedirectUrl(safeTarget, deepReset = true)
                } else {
                    null
                }
            )
            lastBlockEvent = event
            emitSnapshotLocked(now)
            return event
        }
    }

    fun dismissBlockedOverlay() {
        synchronized(lock) {
            if (sessionState == SessionState.BLOCKED_OVERLAY) {
                sessionState = SessionState.ACTIVE_LOCKED
                emitSnapshotLocked(nowMs())
            }
        }
    }

    /**
     * Ends the current session when allowed:
     *  - In STRICT_STOPWATCH mode: allowed after user completes high-friction confirmation.
     *  - In CUSTOM_TIMER mode: strictly forbidden until Current Focus Time reaches 00:00.
     */
    fun tryStopSession(strictConfirmed: Boolean = false): Boolean {
        synchronized(lock) {
            if (!isLocked) return true
            val now = nowMs()

            if (mode == SessionMode.CUSTOM_TIMER) {
                if (computeCurrentFocusSecondsLocked(now) > 0L) {
                    return false
                }
            } else if (!strictConfirmed) {
                return false
            }

            finishSessionLocked(now, SessionState.COMPLETED)
            return true
        }
    }

    fun isPackageAllowed(packageName: String): Boolean {
        if (packageName in ZaporConstants.ALWAYS_BLOCKED_PACKAGES) {
            return false
        }
        return _allowlist.value.allowedApps.any { it.packageName == packageName }
    }

    fun isDomainAllowed(domain: String): Boolean {
        return DomainAllowlistMatcher.isDomainAllowed(domain, _allowlist.value.allowedDomains)
    }

    private fun restoreFromPreferences() {
        val prefs = preferences ?: return
        synchronized(lock) {
            _allowlist.value = prefs.loadAllowlist()
            deepFocusRecordSeconds = prefs.loadDeepFocusRecordSeconds()
            sessionHistory = prefs.loadSessionHistory()
            streakState = prefs.loadStreakState()
            unlockedAchievements = prefs.loadUnlockedAchievements()

            val saved = prefs.loadActiveLockState()
            mode = saved.mode
            customDurationSeconds = saved.durationSeconds
            slipUpCount = saved.slipUpCount

            val now = nowMs()
            if (saved.isActive && saved.sessionStart != null) {
                sessionStartMs = saved.sessionStart
                deepFocusStartMs = saved.deepFocusStart ?: saved.sessionStart
                sessionState = SessionState.ACTIVE_LOCKED

                if (mode == SessionMode.CUSTOM_TIMER && computeCurrentFocusSecondsLocked(now) <= 0L) {
                    finishSessionLocked(now, SessionState.COMPLETED)
                } else {
                    emitSnapshotLocked(now)
                    ensureTickerRunningLocked()
                }
            } else {
                sessionState = SessionState.IDLE
                emitSnapshotLocked(now)
            }
        }
    }

    private fun ensureTickerRunningLocked() {
        if (tickerJob?.isActive == true) return
        tickerJob = scope.launch {
            while (isActive) {
                delay(1000L)
                synchronized(lock) {
                    if (!isLocked) {
                        tickerJob = null
                        return@launch
                    }
                    val now = nowMs()
                    updateDeepFocusRecordsLocked(now)
                    if (mode == SessionMode.CUSTOM_TIMER && computeCurrentFocusSecondsLocked(now) <= 0L) {
                        finishSessionLocked(now, SessionState.COMPLETED)
                        tickerJob = null
                        return@launch
                    }
                    emitSnapshotLocked(now)
                }
            }
        }
    }

    private fun finishSessionLocked(now: Long, finalState: SessionState) {
        updateDeepFocusRecordsLocked(now)
        val started = sessionStartMs ?: now
        val totalFocused = ((now - started) / 1000L).coerceAtLeast(0L)

        val historyEntry = SessionHistoryEntry(
            sessionId = UUID.randomUUID().toString(),
            platform = "android",
            mode = mode,
            startedAt = started,
            endedAt = now,
            totalFocusSeconds = totalFocused,
            bestDeepFocusSeconds = bestDeepFocusThisSessionSeconds,
            slipUpCount = slipUpCount
        )
        preferences?.appendSessionHistory(historyEntry)
        sessionHistory = (listOf(historyEntry) + sessionHistory).take(50)

        val customReachedZero = mode == SessionMode.CUSTOM_TIMER &&
            computeCurrentFocusSecondsLocked(now) <= 0L
        val qualifies = StreakAndAchievementEvaluator.doesSessionQualify(
            mode = mode,
            totalFocusSeconds = totalFocused,
            customTimerReachedZero = customReachedZero
        )
        if (qualifies) {
            val todayIso = StreakAndAchievementEvaluator.toIsoDate(now)
            streakState = StreakAndAchievementEvaluator.advanceStreak(streakState, todayIso)
            preferences?.saveStreakState(streakState)
        }

        val updatedUnlocked = StreakAndAchievementEvaluator.evaluateUnlocks(
            existingUnlocked = unlockedAchievements,
            nowMs = now,
            streakState = streakState,
            bestDeepFocusSeconds = maxOf(deepFocusRecordSeconds, bestDeepFocusThisSessionSeconds),
            sessionCompletedQualifying = qualifies,
            sessionSlipUpCount = slipUpCount
        )
        if (updatedUnlocked.size != unlockedAchievements.size) {
            unlockedAchievements = updatedUnlocked
            preferences?.saveUnlockedAchievements(unlockedAchievements)
        }

        sessionState = finalState
        sessionStartMs = null
        deepFocusStartMs = null
        slipUpCount = 0
        bestDeepFocusThisSessionSeconds = 0L
        persistLockStateLocked()
        tickerJob?.cancel()
        tickerJob = null
        emitSnapshotLocked(now)
    }

    private fun updateDeepFocusRecordsLocked(now: Long) {
        val currentDeep = computeDeepFocusSecondsLocked(now)
        if (currentDeep > bestDeepFocusThisSessionSeconds) {
            bestDeepFocusThisSessionSeconds = currentDeep
        }
        if (currentDeep > deepFocusRecordSeconds) {
            deepFocusRecordSeconds = currentDeep
            preferences?.saveDeepFocusRecordSeconds(deepFocusRecordSeconds)
        }
        val updatedUnlocked = StreakAndAchievementEvaluator.evaluateUnlocks(
            existingUnlocked = unlockedAchievements,
            nowMs = now,
            streakState = streakState,
            bestDeepFocusSeconds = maxOf(deepFocusRecordSeconds, currentDeep),
            sessionCompletedQualifying = false,
            sessionSlipUpCount = slipUpCount
        )
        if (updatedUnlocked.size != unlockedAchievements.size) {
            unlockedAchievements = updatedUnlocked
            preferences?.saveUnlockedAchievements(unlockedAchievements)
        }
    }

    private fun computeCurrentFocusSecondsLocked(now: Long): Long {
        val start = sessionStartMs ?: return if (mode == SessionMode.CUSTOM_TIMER) {
            customDurationSeconds
        } else {
            0L
        }
        val elapsed = ((now - start) / 1000L).coerceAtLeast(0L)
        return if (mode == SessionMode.CUSTOM_TIMER) {
            (customDurationSeconds - elapsed).coerceAtLeast(0L)
        } else {
            elapsed
        }
    }

    private fun computeDeepFocusSecondsLocked(now: Long): Long {
        if (!isLocked) return 0L
        val start = deepFocusStartMs ?: return 0L
        return ((now - start) / 1000L).coerceAtLeast(0L)
    }

    private fun persistLockStateLocked() {
        preferences?.saveActiveLockState(
            ActiveLockState(
                sessionStart = sessionStartMs,
                deepFocusStart = deepFocusStartMs,
                mode = mode,
                durationSeconds = customDurationSeconds,
                isActive = isLocked,
                slipUpCount = slipUpCount
            )
        )
    }

    private fun emitSnapshotLocked(now: Long) {
        val currentFocus = computeCurrentFocusSecondsLocked(now)
        val deepFocus = computeDeepFocusSecondsLocked(now)
        val canEnd = when {
            !isLocked -> true
            mode == SessionMode.STRICT_STOPWATCH -> true
            else -> currentFocus <= 0L
        }

        _snapshot.value = FocusSnapshot(
            state = sessionState,
            mode = mode,
            currentFocusSeconds = currentFocus,
            deepFocusSeconds = deepFocus,
            deepFocusRecordSeconds = maxOf(deepFocusRecordSeconds, deepFocus),
            customDurationSeconds = customDurationSeconds,
            slipUpCount = slipUpCount,
            isConfigReadOnly = isLocked,
            canEndSession = canEnd,
            lastBlockEvent = lastBlockEvent,
            sessionHistory = sessionHistory,
            streakState = streakState,
            achievements = AchievementCatalog.toBadges(unlockedAchievements)
        )
    }

    companion object {
        @Volatile
        private var instance: DualTimerEngine? = null

        fun getInstance(preferences: ZaporPreferences): DualTimerEngine {
            return instance ?: synchronized(this) {
                instance ?: DualTimerEngine(preferences).also { instance = it }
            }
        }

        fun formatDuration(totalSeconds: Long): String {
            val safe = totalSeconds.coerceAtLeast(0L)
            val hours = safe / 3600L
            val minutes = (safe % 3600L) / 60L
            val seconds = safe % 60L
            return if (hours > 0L) {
                "%02d:%02d:%02d".format(hours, minutes, seconds)
            } else {
                "%02d:%02d".format(minutes, seconds)
            }
        }
    }
}
