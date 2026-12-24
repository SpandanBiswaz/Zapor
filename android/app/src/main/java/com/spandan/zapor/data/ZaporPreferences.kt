package com.spandan.zapor.data

import android.content.Context
import android.content.SharedPreferences
import com.spandan.zapor.ZaporConstants
import org.json.JSONArray
import org.json.JSONObject

/**
 * Local SharedPreferences persistence so allowlist, lock state, deep focus record,
 * and session history survive process deaths and device restarts.
 */
class ZaporPreferences(context: Context) {

    private val appContext: Context = context.applicationContext
    private val prefs: SharedPreferences =
        appContext.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)

    fun loadAllowlist(): AllowlistConfig {
        val raw = prefs.getString(KEY_ALLOWLIST, null)
        if (raw == null) {
            return seedDefaultAllowlistIfNeeded()
        }
        return runCatching {
            val obj = JSONObject(raw)
            val appsJson = obj.optJSONArray("allowedApps") ?: JSONArray()
            val apps = buildList {
                for (i in 0 until appsJson.length()) {
                    val item = appsJson.optJSONObject(i) ?: continue
                    val pkg = item.optString("packageName").trim()
                    val name = item.optString("displayName").trim().ifBlank { pkg }
                    if (pkg.isNotEmpty()) {
                        add(AllowedAppEntry(displayName = name, packageName = pkg))
                    }
                }
            }

            val domainsJson = obj.optJSONArray("allowedDomains") ?: JSONArray()
            val domains = buildList {
                for (i in 0 until domainsJson.length()) {
                    val domain = DomainAllowlistMatcher.normalizeHost(domainsJson.optString(i))
                    if (domain.isNotEmpty()) {
                        add(domain)
                    }
                }
            }.ifEmpty { ZaporConstants.DEFAULT_ALLOWED_DOMAINS }

            AllowlistConfig(allowedApps = apps, allowedDomains = domains.distinct())
        }.getOrElse { AllowlistConfig.createDefault() }
    }

    fun saveAllowlist(allowlist: AllowlistConfig) {
        val appsArray = JSONArray().apply {
            allowlist.allowedApps.distinctBy { it.packageName }.forEach { entry ->
                put(
                    JSONObject()
                        .put("displayName", entry.displayName)
                        .put("packageName", entry.packageName)
                )
            }
        }
        val domainsArray = JSONArray().apply {
            allowlist.allowedDomains
                .map { DomainAllowlistMatcher.normalizeHost(it) }
                .filter { it.isNotEmpty() }
                .distinct()
                .forEach { put(it) }
        }
        val json = JSONObject()
            .put("allowedApps", appsArray)
            .put("allowedDomains", domainsArray)

        prefs.edit().putString(KEY_ALLOWLIST, json.toString()).apply()
    }

    fun loadActiveLockState(): ActiveLockState {
        val raw = prefs.getString(KEY_ACTIVE_LOCK_STATE, null) ?: return ActiveLockState()
        return runCatching {
            val obj = JSONObject(raw)
            val modeName = obj.optString("mode", SessionMode.CUSTOM_TIMER.name)
            val mode = SessionMode.entries.firstOrNull { it.name == modeName }
                ?: SessionMode.CUSTOM_TIMER
            ActiveLockState(
                sessionStart = if (obj.has("sessionStart") && !obj.isNull("sessionStart")) {
                    obj.optLong("sessionStart")
                } else {
                    null
                },
                deepFocusStart = if (obj.has("deepFocusStart") && !obj.isNull("deepFocusStart")) {
                    obj.optLong("deepFocusStart")
                } else {
                    null
                },
                mode = mode,
                durationSeconds = obj.optLong(
                    "durationSeconds",
                    ZaporConstants.DEFAULT_CUSTOM_DURATION_SECONDS
                ).coerceAtLeast(60L),
                isActive = obj.optBoolean("isActive", false),
                slipUpCount = obj.optInt("slipUpCount", 0).coerceAtLeast(0)
            )
        }.getOrElse { ActiveLockState() }
    }

    fun saveActiveLockState(state: ActiveLockState) {
        val obj = JSONObject()
            .put("sessionStart", state.sessionStart ?: JSONObject.NULL)
            .put("deepFocusStart", state.deepFocusStart ?: JSONObject.NULL)
            .put("mode", state.mode.name)
            .put("durationSeconds", state.durationSeconds)
            .put("isActive", state.isActive)
            .put("slipUpCount", state.slipUpCount)

        prefs.edit().putString(KEY_ACTIVE_LOCK_STATE, obj.toString()).apply()
    }

    fun loadDeepFocusRecordSeconds(): Long {
        return prefs.getLong(KEY_DEEP_FOCUS_RECORD, 0L).coerceAtLeast(0L)
    }

    fun saveDeepFocusRecordSeconds(seconds: Long) {
        prefs.edit().putLong(KEY_DEEP_FOCUS_RECORD, seconds.coerceAtLeast(0L)).apply()
    }

    fun loadSessionHistory(): List<SessionHistoryEntry> {
        val raw = prefs.getString(KEY_SESSION_HISTORY, null) ?: return emptyList()
        return runCatching {
            val array = JSONArray(raw)
            buildList {
                for (i in 0 until array.length()) {
                    val obj = array.optJSONObject(i) ?: continue
                    val modeName = obj.optString("mode", SessionMode.CUSTOM_TIMER.name)
                    val mode = SessionMode.entries.firstOrNull { it.name == modeName }
                        ?: SessionMode.CUSTOM_TIMER
                    add(
                        SessionHistoryEntry(
                            sessionId = obj.optString("sessionId"),
                            platform = obj.optString("platform", "android"),
                            mode = mode,
                            startedAt = obj.optLong("startedAt"),
                            endedAt = obj.optLong("endedAt"),
                            totalFocusSeconds = obj.optLong("totalFocusSeconds"),
                            bestDeepFocusSeconds = obj.optLong("bestDeepFocusSeconds"),
                            slipUpCount = obj.optInt("slipUpCount")
                        )
                    )
                }
            }
        }.getOrElse { emptyList() }
    }

    fun appendSessionHistory(entry: SessionHistoryEntry) {
        val updated = (listOf(entry) + loadSessionHistory()).take(MAX_HISTORY_ENTRIES)
        val array = JSONArray().apply {
            updated.forEach { item ->
                put(
                    JSONObject()
                        .put("sessionId", item.sessionId)
                        .put("platform", item.platform)
                        .put("mode", item.mode.name)
                        .put("startedAt", item.startedAt)
                        .put("endedAt", item.endedAt)
                        .put("totalFocusSeconds", item.totalFocusSeconds)
                        .put("bestDeepFocusSeconds", item.bestDeepFocusSeconds)
                        .put("slipUpCount", item.slipUpCount)
                )
            }
        }
        prefs.edit().putString(KEY_SESSION_HISTORY, array.toString()).apply()
    }

    private fun seedDefaultAllowlistIfNeeded(): AllowlistConfig {
        val installedDefaults = if (!prefs.getBoolean(KEY_DEFAULT_APPS_SEEDED, false)) {
            prefs.edit().putBoolean(KEY_DEFAULT_APPS_SEEDED, true).apply()
            com.spandan.zapor.ui.PermissionsHelper.resolveInstalledDefaultApps(appContext)
        } else {
            emptyList()
        }
        val config = AllowlistConfig.createDefault(installedDefaults)
        saveAllowlist(config)
        return config
    }

    fun loadStreakState(): StreakState {
        val raw = prefs.getString(KEY_STREAK_STATE, null) ?: return StreakState()
        return runCatching {
            val obj = JSONObject(raw)
            StreakState(
                currentStreakDays = obj.optInt("currentStreakDays", 0).coerceAtLeast(0),
                longestStreakDays = obj.optInt("longestStreakDays", 0).coerceAtLeast(0),
                lastCompletedSessionDate = if (
                    obj.has("lastCompletedSessionDate") && !obj.isNull("lastCompletedSessionDate")
                ) {
                    obj.optString("lastCompletedSessionDate").takeIf { it.isNotBlank() }
                } else {
                    null
                }
            )
        }.getOrElse { StreakState() }
    }

    fun saveStreakState(state: StreakState) {
        val obj = JSONObject()
            .put("currentStreakDays", state.currentStreakDays)
            .put("longestStreakDays", state.longestStreakDays)
            .put("lastCompletedSessionDate", state.lastCompletedSessionDate ?: JSONObject.NULL)
        prefs.edit().putString(KEY_STREAK_STATE, obj.toString()).apply()
    }

    fun loadUnlockedAchievements(): Map<String, Long> {
        val raw = prefs.getString(KEY_UNLOCKED_ACHIEVEMENTS, null) ?: return emptyMap()
        return runCatching {
            val obj = JSONObject(raw)
            val result = mutableMapOf<String, Long>()
            val keys = obj.keys()
            while (keys.hasNext()) {
                val id = keys.next()
                result[id] = obj.optLong(id, 0L)
            }
            result
        }.getOrElse { emptyMap() }
    }

    fun saveUnlockedAchievements(unlocked: Map<String, Long>) {
        val obj = JSONObject()
        unlocked.forEach { (id, ts) -> obj.put(id, ts) }
        prefs.edit().putString(KEY_UNLOCKED_ACHIEVEMENTS, obj.toString()).apply()
    }

    companion object {
        private const val PREFS_NAME = "zapor_prefs_v1"
        private const val KEY_ALLOWLIST = "allowlist"
        private const val KEY_DEFAULT_APPS_SEEDED = "default_apps_seeded_v03"
        private const val KEY_ACTIVE_LOCK_STATE = "active_lock_state"
        private const val KEY_DEEP_FOCUS_RECORD = "deep_focus_record_seconds"
        private const val KEY_SESSION_HISTORY = "session_history"
        private const val KEY_STREAK_STATE = "streak_state"
        private const val KEY_UNLOCKED_ACHIEVEMENTS = "unlocked_achievements"
        private const val MAX_HISTORY_ENTRIES = 50
    }
}
