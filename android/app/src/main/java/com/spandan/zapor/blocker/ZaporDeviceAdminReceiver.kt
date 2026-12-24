package com.spandan.zapor.blocker

import android.app.admin.DeviceAdminReceiver
import android.content.ComponentName
import android.content.Context
import android.content.Intent

/**
 * DeviceAdminReceiver protecting ZAPOR from impulsive uninstallation mid-lockdown.
 */
class ZaporDeviceAdminReceiver : DeviceAdminReceiver() {

    override fun onDisableRequested(context: Context, intent: Intent): CharSequence {
        return "Disabling ZAPOR Device Admin removes anti-uninstall protection during active focus lockdowns."
    }

    companion object {
        fun componentName(context: Context): ComponentName =
            ComponentName(context, ZaporDeviceAdminReceiver::class.java)
    }
}
