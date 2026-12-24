package com.spandan.zapor.ui

import android.app.admin.DevicePolicyManager
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.content.pm.ApplicationInfo
import android.content.pm.PackageManager
import android.net.Uri
import android.net.VpnService
import android.provider.Settings
import android.text.TextUtils
import android.view.inputmethod.InputMethodManager
import com.spandan.zapor.ZaporConstants
import com.spandan.zapor.blocker.AppBlockerAccessibilityService
import com.spandan.zapor.blocker.ZaporDeviceAdminReceiver
import com.spandan.zapor.data.AllowedAppEntry

data class PermissionStatus(
    val accessibilityEnabled: Boolean = false,
    val overlayEnabled: Boolean = false,
    val deviceAdminEnabled: Boolean = false,
    val vpnPrepared: Boolean = false
) {
    val corePermissionsReady: Boolean
        get() = accessibilityEnabled && overlayEnabled
}

object PermissionsHelper {

    private val CORE_OS_PACKAGES: Set<String> = setOf(
        "android",
        "com.android.systemui",
        "com.android.permissioncontroller",
        "com.google.android.permissioncontroller",
        "com.android.packageinstaller",
        "com.google.android.packageinstaller"
    )

    fun checkStatus(context: Context): PermissionStatus {
        return PermissionStatus(
            accessibilityEnabled = isAccessibilityServiceEnabled(context),
            overlayEnabled = Settings.canDrawOverlays(context),
            deviceAdminEnabled = isDeviceAdminEnabled(context),
            vpnPrepared = VpnService.prepare(context) == null
        )
    }

    fun isAccessibilityServiceEnabled(context: Context): Boolean {
        val expected = ComponentName(context, AppBlockerAccessibilityService::class.java)
        val enabledServices = Settings.Secure.getString(
            context.contentResolver,
            Settings.Secure.ENABLED_ACCESSIBILITY_SERVICES
        ) ?: return false

        val splitter = TextUtils.SimpleStringSplitter(':')
        splitter.setString(enabledServices)
        while (splitter.hasNext()) {
            val componentName = ComponentName.unflattenFromString(splitter.next())
            if (componentName == expected) return true
        }
        return false
    }

    fun isDeviceAdminEnabled(context: Context): Boolean {
        val dpm = context.getSystemService(Context.DEVICE_POLICY_SERVICE) as? DevicePolicyManager
            ?: return false
        return dpm.isAdminActive(ZaporDeviceAdminReceiver.componentName(context))
    }

    /**
     * Dynamically decides whether [pkg] is a core OS component, invisible system service,
     * launcher, or keyboard that should be auto-allowed during lockdown to prevent self-lockout.
     *
     * Rules:
     *  1. Always allow Zapor itself.
     *  2. Explicitly KEEP BLOCKED: `com.android.settings` (anti-bypass) and user-facing
     *     system/installed apps with a launcher icon (Chrome, YouTube, Play Store, etc.).
     *  3. Auto-allow packages with no launcher icon, all HOME launchers, all enabled IMEs,
     *     and core OS permission/installer packages.
     */
    fun isSystemOrHiddenPackage(context: Context, pkg: String): Boolean {
        if (pkg.isBlank()) return true

        // 1. Always allow Zapor itself.
        if (pkg == context.packageName) return true

        // 2. Explicitly keep Settings blocked so users cannot force-stop or disable Accessibility.
        if (pkg in ZaporConstants.ALWAYS_BLOCKED_PACKAGES) return false

        // 3. Core OS packages (SystemUI, permission controllers, package installers, android).
        if (pkg in CORE_OS_PACKAGES) return true

        // 4. All default and OEM Home launchers.
        if (pkg in getHomeLauncherPackages(context)) return true

        // 5. All enabled Input Methods (keyboards).
        if (pkg in getEnabledImePackages(context)) return true

        val pm = context.packageManager

        // 6. Any package without a launcher icon (background services, gesture overlays,
        //    accessibility tools, notification listeners, system daemons) is auto-allowed.
        val hasLauncherIcon = runCatching { pm.getLaunchIntentForPackage(pkg) != null }
            .getOrDefault(false)
        if (!hasLauncherIcon) return true

        // Double-check system apps without launcher icons (defensive guard).
        val appInfo = runCatching { pm.getApplicationInfo(pkg, 0) }.getOrNull()
        if (appInfo != null) {
            val isSystemApp = (appInfo.flags and ApplicationInfo.FLAG_SYSTEM) != 0 ||
                (appInfo.flags and ApplicationInfo.FLAG_UPDATED_SYSTEM_APP) != 0
            if (isSystemApp && !hasLauncherIcon) return true
        }

        // User-facing app with a launcher icon (including Chrome, YouTube, Play Store, etc.).
        return false
    }

    fun getHomeLauncherPackages(context: Context): Set<String> {
        val homeIntent = Intent(Intent.ACTION_MAIN).apply {
            addCategory(Intent.CATEGORY_HOME)
        }
        return runCatching {
            context.packageManager
                .queryIntentActivities(homeIntent, PackageManager.MATCH_DEFAULT_ONLY)
                .mapNotNull { it.activityInfo?.packageName }
                .toSet()
        }.getOrDefault(emptySet())
    }

    fun getEnabledImePackages(context: Context): Set<String> {
        val imm = context.getSystemService(Context.INPUT_METHOD_SERVICE) as? InputMethodManager
            ?: return emptySet()
        return runCatching {
            imm.enabledInputMethodList.mapNotNull { it.packageName }.toSet()
        }.getOrDefault(emptySet())
    }

    fun openAppInfoSettings(context: Context) {
        val intent = Intent(
            Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
            Uri.parse("package:${context.packageName}")
        ).apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK
        }
        context.startActivity(intent)
    }

    fun openAccessibilitySettings(context: Context) {
        val intent = Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS).apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK
        }
        context.startActivity(intent)
    }

    fun openOverlaySettings(context: Context) {
        val intent = Intent(
            Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
            Uri.parse("package:${context.packageName}")
        ).apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK
        }
        context.startActivity(intent)
    }

    fun requestDeviceAdmin(context: Context) {
        val intent = Intent(DevicePolicyManager.ACTION_ADD_DEVICE_ADMIN).apply {
            putExtra(
                DevicePolicyManager.EXTRA_DEVICE_ADMIN,
                ZaporDeviceAdminReceiver.componentName(context)
            )
            putExtra(
                DevicePolicyManager.EXTRA_ADD_EXPLANATION,
                "Prevents uninstalling ZAPOR mid-lockdown. To uninstall later, disable Device Admin first."
            )
            flags = Intent.FLAG_ACTIVITY_NEW_TASK
        }
        context.startActivity(intent)
    }

    /**
     * Lists only user-launchable apps (`ACTION_MAIN` + `CATEGORY_LAUNCHER`),
     * excluding Zapor itself and `com.android.settings`.
     */
    fun loadLaunchableApps(context: Context): List<AllowedAppEntry> {
        val pm = context.packageManager
        val mainIntent = Intent(Intent.ACTION_MAIN).apply {
            addCategory(Intent.CATEGORY_LAUNCHER)
        }
        val resolved = pm.queryIntentActivities(mainIntent, PackageManager.MATCH_ALL)
        return resolved
            .mapNotNull { info ->
                val pkg = info.activityInfo?.packageName ?: return@mapNotNull null
                if (pkg == context.packageName || pkg in ZaporConstants.ALWAYS_BLOCKED_PACKAGES) {
                    return@mapNotNull null
                }
                val label = info.loadLabel(pm).toString().trim().ifBlank { pkg }
                AllowedAppEntry(displayName = label, packageName = pkg)
            }
            .distinctBy { it.packageName }
            .sortedBy { it.displayName.lowercase() }
    }

    /**
     * Filters [com.spandan.zapor.data.AllowlistConfig.DEFAULT_ALLOWED_APPS] to only packages
     * actually installed on this device so the initial Allowlist stays clean.
     */
    fun resolveInstalledDefaultApps(context: Context): List<AllowedAppEntry> {
        val pm = context.packageManager
        return com.spandan.zapor.data.AllowlistConfig.DEFAULT_ALLOWED_APPS.mapNotNull { entry ->
            val info = runCatching { pm.getApplicationInfo(entry.packageName, 0) }.getOrNull()
                ?: return@mapNotNull null
            val label = runCatching { pm.getApplicationLabel(info).toString().trim() }
                .getOrNull()
                ?.takeIf { it.isNotEmpty() }
                ?: entry.displayName
            AllowedAppEntry(displayName = label, packageName = entry.packageName)
        }
    }

    private val iconCache = java.util.concurrent.ConcurrentHashMap<String, android.graphics.drawable.Drawable>()

    /**
     * Loads and caches the launcher Drawable icon for [packageName] so Compose scrolling stays smooth.
     */
    fun loadAppIcon(context: Context, packageName: String): android.graphics.drawable.Drawable? {
        iconCache[packageName]?.let { return it }
        val loaded = runCatching { context.packageManager.getApplicationIcon(packageName) }.getOrNull()
        if (loaded != null) {
            iconCache[packageName] = loaded
        }
        return loaded
    }
}
