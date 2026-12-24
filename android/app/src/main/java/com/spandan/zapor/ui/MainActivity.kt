package com.spandan.zapor.ui

import android.app.Activity
import android.net.VpnService
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Scaffold
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.spandan.zapor.ZaporApplication
import com.spandan.zapor.blocker.ZaporVpnService
import com.spandan.zapor.data.AllowedAppEntry
import com.spandan.zapor.ui.theme.ZaporColors
import com.spandan.zapor.ui.theme.ZaporTheme

/**
 * Main Jetpack Compose entry point for ZAPOR Android v0.2.
 */
class MainActivity : ComponentActivity() {

    private var permissionStatus by mutableStateOf(PermissionStatus())
    private var installedApps by mutableStateOf<List<AllowedAppEntry>>(emptyList())

    private val vpnPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        permissionStatus = PermissionsHelper.checkStatus(this)
        if (result.resultCode == Activity.RESULT_OK) {
            val engine = (application as ZaporApplication).timerEngine
            if (engine.isLocked) {
                ZaporVpnService.start(this)
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        val engine = (application as ZaporApplication).timerEngine
        permissionStatus = PermissionsHelper.checkStatus(this)

        setContent {
            val snapshot by engine.snapshot.collectAsStateWithLifecycle()
            val allowlist by engine.allowlist.collectAsStateWithLifecycle()
            var wasLocked by remember { mutableStateOf(snapshot.isConfigReadOnly) }

            LaunchedEffect(snapshot.isConfigReadOnly) {
                if (wasLocked && !snapshot.isConfigReadOnly) {
                    ZaporVpnService.stop(this@MainActivity)
                }
                wasLocked = snapshot.isConfigReadOnly
            }

            ZaporTheme {
                Scaffold(
                    modifier = Modifier.fillMaxSize(),
                    containerColor = ZaporColors.Background
                ) { innerPadding ->
                    DashboardScreen(
                        snapshot = snapshot,
                        allowlist = allowlist,
                        permissionStatus = permissionStatus,
                        installedApps = installedApps,
                        onSelectMode = { engine.selectMode(it) },
                        onSetDurationSeconds = { engine.setCustomDurationSeconds(it) },
                        onToggleAllowedApp = { engine.toggleAllowedApp(it) },
                        onAddDomain = { engine.addAllowedDomain(it) },
                        onRemoveDomain = { engine.removeAllowedDomain(it) },
                        onStartLockdown = {
                            engine.startLockdown()
                            if (VpnService.prepare(this@MainActivity) == null) {
                                ZaporVpnService.start(this@MainActivity)
                            }
                        },
                        onConfirmStrictStop = {
                            if (engine.tryStopSession(strictConfirmed = true)) {
                                ZaporVpnService.stop(this@MainActivity)
                            }
                        },
                        onGrantAccessibility = {
                            PermissionsHelper.openAccessibilitySettings(this@MainActivity)
                        },
                        onOpenAppInfo = {
                            PermissionsHelper.openAppInfoSettings(this@MainActivity)
                        },
                        onGrantOverlay = {
                            PermissionsHelper.openOverlaySettings(this@MainActivity)
                        },
                        onGrantDeviceAdmin = {
                            PermissionsHelper.requestDeviceAdmin(this@MainActivity)
                        },
                        onRequestVpnPermission = {
                            val prepareIntent = VpnService.prepare(this@MainActivity)
                            if (prepareIntent != null) {
                                vpnPermissionLauncher.launch(prepareIntent)
                            } else {
                                permissionStatus = PermissionsHelper.checkStatus(this@MainActivity)
                            }
                        },
                        onLoadInstalledApps = {
                            installedApps = PermissionsHelper.loadLaunchableApps(this@MainActivity)
                        },
                        modifier = Modifier.padding(innerPadding)
                    )
                }
            }
        }
    }

    override fun onResume() {
        super.onResume()
        permissionStatus = PermissionsHelper.checkStatus(this)
    }
}
