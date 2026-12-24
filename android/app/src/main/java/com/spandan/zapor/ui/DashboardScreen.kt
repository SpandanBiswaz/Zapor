package com.spandan.zapor.ui

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material.icons.rounded.Apps
import androidx.compose.material.icons.rounded.CheckCircle
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material.icons.rounded.EmojiEvents
import androidx.compose.material.icons.rounded.ExpandLess
import androidx.compose.material.icons.rounded.ExpandMore
import androidx.compose.material.icons.rounded.LocalFireDepartment
import androidx.compose.material.icons.rounded.Lock
import androidx.compose.material.icons.rounded.LockOpen
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.Public
import androidx.compose.material.icons.rounded.Remove
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material.icons.rounded.Shield
import androidx.compose.material.icons.rounded.Timer
import androidx.compose.material.icons.rounded.Warning
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CheckboxDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.spandan.zapor.R
import com.spandan.zapor.ZaporConstants
import com.spandan.zapor.data.AchievementBadge
import com.spandan.zapor.data.AllowedAppEntry
import com.spandan.zapor.data.AllowlistConfig
import com.spandan.zapor.data.FocusSnapshot
import com.spandan.zapor.data.SessionMode
import com.spandan.zapor.data.SessionState
import com.spandan.zapor.engine.DualTimerEngine
import com.spandan.zapor.ui.theme.ZaporColors
import com.spandan.zapor.ui.theme.ZaporMonoStyle

private val DURATION_PRESETS_MINUTES = listOf(25, 45, 60, 90, 120)

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun DashboardScreen(
    snapshot: FocusSnapshot,
    allowlist: AllowlistConfig,
    permissionStatus: PermissionStatus,
    installedApps: List<AllowedAppEntry>,
    onSelectMode: (SessionMode) -> Unit,
    onSetDurationSeconds: (Long) -> Unit,
    onToggleAllowedApp: (AllowedAppEntry) -> Unit,
    onAddDomain: (String) -> Boolean,
    onRemoveDomain: (String) -> Unit,
    onStartLockdown: () -> Unit,
    onConfirmStrictStop: () -> Unit,
    onGrantAccessibility: () -> Unit,
    onOpenAppInfo: () -> Unit,
    onGrantOverlay: () -> Unit,
    onGrantDeviceAdmin: () -> Unit,
    onRequestVpnPermission: () -> Unit,
    onLoadInstalledApps: () -> Unit,
    modifier: Modifier = Modifier
) {
    val isLocked = snapshot.isConfigReadOnly
    var domainInput by remember { mutableStateOf("") }
    var domainError by remember { mutableStateOf<String?>(null) }
    var showAppPicker by remember { mutableStateOf(false) }
    var showStrictStopDialog by remember { mutableStateOf(false) }
    var showAccessibilityHelper by remember { mutableStateOf(false) }
    var showVpnHelper by remember { mutableStateOf(false) }
    var showDeviceAdminHelper by remember { mutableStateOf(false) }
    var showEmptyAllowlistWarning by remember { mutableStateOf(false) }

    Column(
        modifier = modifier
            .fillMaxSize()
            .background(ZaporColors.Background)
            .verticalScroll(rememberScrollState())
            .padding(horizontal = 16.dp, vertical = 18.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        HeaderRow(snapshot = snapshot)

        DualTimerCard(snapshot = snapshot)

        ModeSelectorCard(
            snapshot = snapshot,
            onSelectMode = onSelectMode,
            onSetDurationSeconds = onSetDurationSeconds
        )

        LockdownActionSection(
            snapshot = snapshot,
            permissionStatus = permissionStatus,
            onStartLockdown = {
                if (allowlist.allowedApps.isEmpty()) {
                    showEmptyAllowlistWarning = true
                } else {
                    onStartLockdown()
                }
            },
            onOpenStrictStopDialog = { showStrictStopDialog = true }
        )

        PermissionsCard(
            status = permissionStatus,
            isLocked = isLocked,
            onGrantAccessibility = { showAccessibilityHelper = true },
            onGrantOverlay = onGrantOverlay,
            onGrantDeviceAdmin = { showDeviceAdminHelper = true },
            onRequestVpnPermission = { showVpnHelper = true }
        )

        AllowlistCard(
            allowlist = allowlist,
            isLocked = isLocked,
            domainInput = domainInput,
            domainError = domainError,
            onDomainInputChange = {
                domainInput = it
                domainError = null
            },
            onAddDomainClick = {
                val ok = onAddDomain(domainInput)
                if (ok) {
                    domainInput = ""
                    domainError = null
                } else {
                    domainError = "Enter a valid unique domain (e.g. docs.python.org)"
                }
            },
            onRemoveDomain = onRemoveDomain,
            onToggleAllowedApp = onToggleAllowedApp,
            onOpenAppPicker = {
                onLoadInstalledApps()
                showAppPicker = true
            }
        )

        AchievementsCard(
            achievements = snapshot.achievements,
            currentStreakDays = snapshot.streakState.currentStreakDays,
            longestStreakDays = snapshot.streakState.longestStreakDays
        )

        Spacer(modifier = Modifier.height(12.dp))
    }

    if (showAppPicker && !isLocked) {
        AppPickerDialog(
            installedApps = installedApps,
            selectedPackages = allowlist.allowedApps.map { it.packageName }.toSet(),
            onToggle = onToggleAllowedApp,
            onDismiss = { showAppPicker = false }
        )
    }

    if (showAccessibilityHelper) {
        AccessibilityHelperDialog(
            onOpenAppInfo = {
                showAccessibilityHelper = false
                onOpenAppInfo()
            },
            onOpenAccessibility = {
                showAccessibilityHelper = false
                onGrantAccessibility()
            },
            onDismiss = { showAccessibilityHelper = false }
        )
    }

    if (showVpnHelper) {
        VpnHelperDialog(
            onContinue = {
                showVpnHelper = false
                onRequestVpnPermission()
            },
            onDismiss = { showVpnHelper = false }
        )
    }

    if (showDeviceAdminHelper) {
        DeviceAdminHelperDialog(
            onContinue = {
                showDeviceAdminHelper = false
                onGrantDeviceAdmin()
            },
            onDismiss = { showDeviceAdminHelper = false }
        )
    }

    if (showEmptyAllowlistWarning) {
        EmptyAllowlistWarningDialog(
            onPickAppsFirst = {
                showEmptyAllowlistWarning = false
                onLoadInstalledApps()
                showAppPicker = true
            },
            onLockAnyway = {
                showEmptyAllowlistWarning = false
                onStartLockdown()
            },
            onDismiss = { showEmptyAllowlistWarning = false }
        )
    }

    if (showStrictStopDialog) {
        StrictStopConfirmDialog(
            onConfirm = {
                showStrictStopDialog = false
                onConfirmStrictStop()
            },
            onDismiss = { showStrictStopDialog = false }
        )
    }
}

@Composable
private fun HeaderRow(snapshot: FocusSnapshot) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.SpaceBetween
    ) {
        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Box(
                modifier = Modifier
                    .size(40.dp)
                    .clip(RoundedCornerShape(10.dp))
                    .background(ZaporColors.SurfaceElevated)
                    .border(1.dp, ZaporColors.Border, RoundedCornerShape(10.dp)),
                contentAlignment = Alignment.Center
            ) {
                Image(
                    painter = painterResource(id = R.drawable.zapor_logo),
                    contentDescription = "ZAPOR logo",
                    contentScale = ContentScale.Fit,
                    modifier = Modifier
                        .size(28.dp)
                )
            }

            Column {
                Text(
                    text = ZaporConstants.PRODUCT_DISPLAY_NAME,
                    style = MaterialTheme.typography.titleLarge.copy(
                        letterSpacing = 1.6.sp,
                        fontWeight = FontWeight.ExtraBold
                    ),
                    color = ZaporColors.TextPrimary
                )
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Text(
                        text = "BEST ${DualTimerEngine.formatDuration(snapshot.deepFocusRecordSeconds)}",
                        style = ZaporMonoStyle.copy(fontSize = 11.sp, fontWeight = FontWeight.Medium),
                        color = ZaporColors.TextSecondary
                    )
                    Surface(
                        color = if (snapshot.streakState.currentStreakDays > 0) {
                            ZaporColors.AccentTint
                        } else {
                            ZaporColors.SurfaceElevated
                        },
                        shape = RoundedCornerShape(999.dp),
                        border = BorderStroke(
                            1.dp,
                            if (snapshot.streakState.currentStreakDays > 0) {
                                ZaporColors.Accent.copy(alpha = 0.5f)
                            } else {
                                ZaporColors.Border
                            }
                        )
                    ) {
                        Row(
                            modifier = Modifier.padding(horizontal = 7.dp, vertical = 2.dp),
                            verticalAlignment = Alignment.CenterVertically,
                            horizontalArrangement = Arrangement.spacedBy(3.dp)
                        ) {
                            Icon(
                                imageVector = Icons.Rounded.LocalFireDepartment,
                                contentDescription = "Daily streak",
                                tint = if (snapshot.streakState.currentStreakDays > 0) {
                                    ZaporColors.AccentHover
                                } else {
                                    ZaporColors.TextSecondary
                                },
                                modifier = Modifier.size(12.dp)
                            )
                            Text(
                                text = "${snapshot.streakState.currentStreakDays}d",
                                style = ZaporMonoStyle.copy(
                                    fontSize = 10.sp,
                                    fontWeight = FontWeight.SemiBold
                                ),
                                color = if (snapshot.streakState.currentStreakDays > 0) {
                                    ZaporColors.AccentHover
                                } else {
                                    ZaporColors.TextSecondary
                                }
                            )
                        }
                    }
                }
            }
        }

        val (statusLabel, statusBg, statusFg) = when (snapshot.state) {
            SessionState.IDLE -> Triple("IDLE", ZaporColors.SurfaceElevated, ZaporColors.TextSecondary)
            SessionState.ACTIVE_LOCKED -> Triple("LOCKED", ZaporColors.AccentTint, ZaporColors.AccentHover)
            SessionState.BLOCKED_OVERLAY -> Triple("BLOCKED", ZaporColors.DangerTint, ZaporColors.Danger)
            SessionState.COMPLETED -> Triple("DONE", ZaporColors.SuccessTint, ZaporColors.Success)
        }

        Surface(
            color = statusBg,
            shape = RoundedCornerShape(999.dp),
            border = BorderStroke(1.dp, statusFg.copy(alpha = 0.4f))
        ) {
            Row(
                modifier = Modifier.padding(horizontal = 10.dp, vertical = 5.dp),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(5.dp)
            ) {
                Icon(
                    imageVector = if (snapshot.isConfigReadOnly) Icons.Rounded.Lock else Icons.Rounded.LockOpen,
                    contentDescription = null,
                    tint = statusFg,
                    modifier = Modifier.size(12.dp)
                )
                Text(
                    text = statusLabel,
                    style = MaterialTheme.typography.labelMedium,
                    color = statusFg
                )
            }
        }
    }
}

@Composable
private fun DualTimerCard(snapshot: FocusSnapshot) {
    ZaporCard {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            TimerTile(
                modifier = Modifier.weight(1f),
                title = "CURRENT FOCUS",
                value = DualTimerEngine.formatDuration(snapshot.currentFocusSeconds),
                caption = if (snapshot.mode == SessionMode.CUSTOM_TIMER) "Countdown" else "Count-up",
                accentColor = ZaporColors.TextPrimary,
                borderColor = ZaporColors.Border
            )

            val deepResetJustHappened = snapshot.state == SessionState.BLOCKED_OVERLAY ||
                (snapshot.isConfigReadOnly && snapshot.deepFocusSeconds == 0L && snapshot.slipUpCount > 0)

            TimerTile(
                modifier = Modifier.weight(1f),
                title = "DEEP FOCUS",
                value = DualTimerEngine.formatDuration(snapshot.deepFocusSeconds),
                caption = "Resets on slip-up",
                accentColor = if (deepResetJustHappened) ZaporColors.Danger else ZaporColors.AccentHover,
                borderColor = if (deepResetJustHappened) {
                    ZaporColors.Danger.copy(alpha = 0.55f)
                } else {
                    ZaporColors.Accent.copy(alpha = 0.45f)
                }
            )
        }

        if (snapshot.slipUpCount > 0 || snapshot.state == SessionState.COMPLETED) {
            Spacer(modifier = Modifier.height(10.dp))
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text(
                    text = if (snapshot.state == SessionState.COMPLETED) {
                        "Session complete. Deep Focus record updated."
                    } else {
                        "Slip-ups this session: ${snapshot.slipUpCount}"
                    },
                    style = ZaporMonoStyle.copy(fontSize = 12.sp),
                    color = if (snapshot.state == SessionState.COMPLETED) {
                        ZaporColors.Success
                    } else {
                        ZaporColors.Danger
                    }
                )
            }
        }
    }
}

@Composable
private fun TimerTile(
    title: String,
    value: String,
    caption: String,
    accentColor: Color,
    borderColor: Color,
    modifier: Modifier = Modifier
) {
    Column(
        modifier = modifier
            .clip(RoundedCornerShape(10.dp))
            .background(ZaporColors.SurfaceElevated)
            .border(1.dp, borderColor, RoundedCornerShape(10.dp))
            .padding(horizontal = 12.dp, vertical = 14.dp),
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        Text(
            text = title,
            style = MaterialTheme.typography.labelMedium,
            color = ZaporColors.TextSecondary,
            maxLines = 1
        )
        Spacer(modifier = Modifier.height(6.dp))
        Text(
            text = value,
            style = ZaporMonoStyle.copy(
                fontSize = 28.sp,
                fontWeight = FontWeight.Bold
            ),
            color = accentColor,
            maxLines = 1
        )
        Spacer(modifier = Modifier.height(4.dp))
        Text(
            text = caption,
            style = MaterialTheme.typography.bodySmall,
            color = ZaporColors.TextSecondary,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis
        )
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun ModeSelectorCard(
    snapshot: FocusSnapshot,
    onSelectMode: (SessionMode) -> Unit,
    onSetDurationSeconds: (Long) -> Unit
) {
    val locked = snapshot.isConfigReadOnly

    ZaporCard(modifier = Modifier.alpha(if (locked) 0.72f else 1f)) {
        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Icon(
                imageVector = Icons.Rounded.Timer,
                contentDescription = null,
                tint = ZaporColors.AccentHover,
                modifier = Modifier.size(18.dp)
            )
            Text(
                text = "Lockdown Mode",
                style = MaterialTheme.typography.titleMedium,
                color = ZaporColors.TextPrimary
            )
        }

        Spacer(modifier = Modifier.height(10.dp))

        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            ModeChip(
                modifier = Modifier.weight(1f),
                title = "Custom Timer",
                subtitle = "Locked until 00:00",
                selected = snapshot.mode == SessionMode.CUSTOM_TIMER,
                enabled = !locked,
                onClick = { onSelectMode(SessionMode.CUSTOM_TIMER) }
            )
            ModeChip(
                modifier = Modifier.weight(1f),
                title = "Strict Stopwatch",
                subtitle = "High-friction stop",
                selected = snapshot.mode == SessionMode.STRICT_STOPWATCH,
                enabled = !locked,
                onClick = { onSelectMode(SessionMode.STRICT_STOPWATCH) }
            )
        }

        if (snapshot.mode == SessionMode.CUSTOM_TIMER) {
            Spacer(modifier = Modifier.height(12.dp))
            val currentMinutes = (snapshot.customDurationSeconds / 60L).toInt()

            FlowRow(
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                DURATION_PRESETS_MINUTES.forEach { minutes ->
                    val selected = currentMinutes == minutes
                    Surface(
                        color = if (selected) ZaporColors.AccentTint else ZaporColors.SurfaceElevated,
                        shape = RoundedCornerShape(8.dp),
                        border = BorderStroke(
                            1.dp,
                            if (selected) ZaporColors.Accent else ZaporColors.Border
                        ),
                        modifier = Modifier.clickable(enabled = !locked) {
                            onSetDurationSeconds(minutes * 60L)
                        }
                    ) {
                        Text(
                            text = "${minutes}m",
                            style = ZaporMonoStyle.copy(
                                fontSize = 12.sp,
                                fontWeight = FontWeight.SemiBold
                            ),
                            color = if (selected) ZaporColors.AccentHover else ZaporColors.TextSecondary,
                            modifier = Modifier.padding(horizontal = 12.dp, vertical = 7.dp)
                        )
                    }
                }
            }

            Spacer(modifier = Modifier.height(10.dp))
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text(
                    text = "Target: $currentMinutes min",
                    style = ZaporMonoStyle.copy(fontSize = 12.sp),
                    color = ZaporColors.TextSecondary
                )
                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    OutlinedButton(
                        onClick = {
                            onSetDurationSeconds((snapshot.customDurationSeconds - 300L).coerceAtLeast(60L))
                        },
                        enabled = !locked && snapshot.customDurationSeconds > 300L,
                        contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp),
                        border = BorderStroke(1.dp, ZaporColors.Border),
                        shape = RoundedCornerShape(8.dp)
                    ) {
                        Icon(
                            imageVector = Icons.Rounded.Remove,
                            contentDescription = "Decrease 5 minutes",
                            tint = ZaporColors.TextPrimary,
                            modifier = Modifier.size(16.dp)
                        )
                        Spacer(modifier = Modifier.width(2.dp))
                        Text("5m", color = ZaporColors.TextPrimary, style = ZaporMonoStyle.copy(fontSize = 12.sp))
                    }
                    OutlinedButton(
                        onClick = {
                            onSetDurationSeconds(snapshot.customDurationSeconds + 300L)
                        },
                        enabled = !locked,
                        contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp),
                        border = BorderStroke(1.dp, ZaporColors.Border),
                        shape = RoundedCornerShape(8.dp)
                    ) {
                        Icon(
                            imageVector = Icons.Rounded.Add,
                            contentDescription = "Increase 5 minutes",
                            tint = ZaporColors.TextPrimary,
                            modifier = Modifier.size(16.dp)
                        )
                        Spacer(modifier = Modifier.width(2.dp))
                        Text("5m", color = ZaporColors.TextPrimary, style = ZaporMonoStyle.copy(fontSize = 12.sp))
                    }
                }
            }
        }
    }
}

@Composable
private fun ModeChip(
    title: String,
    subtitle: String,
    selected: Boolean,
    enabled: Boolean,
    onClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    Column(
        modifier = modifier
            .clip(RoundedCornerShape(10.dp))
            .background(if (selected) ZaporColors.AccentTint else ZaporColors.SurfaceElevated)
            .border(
                1.dp,
                if (selected) ZaporColors.Accent else ZaporColors.Border,
                RoundedCornerShape(10.dp)
            )
            .clickable(enabled = enabled, onClick = onClick)
            .padding(horizontal = 12.dp, vertical = 11.dp)
    ) {
        Text(
            text = title,
            style = MaterialTheme.typography.titleMedium.copy(fontSize = 13.sp),
            color = if (selected) ZaporColors.AccentHover else ZaporColors.TextPrimary,
            maxLines = 1
        )
        Spacer(modifier = Modifier.height(2.dp))
        Text(
            text = subtitle,
            style = MaterialTheme.typography.bodySmall.copy(fontSize = 11.sp),
            color = ZaporColors.TextSecondary,
            maxLines = 1
        )
    }
}

@Composable
private fun LockdownActionSection(
    snapshot: FocusSnapshot,
    permissionStatus: PermissionStatus,
    onStartLockdown: () -> Unit,
    onOpenStrictStopDialog: () -> Unit
) {
    if (!snapshot.isConfigReadOnly) {
        Button(
            onClick = onStartLockdown,
            modifier = Modifier
                .fillMaxWidth()
                .height(54.dp),
            shape = RoundedCornerShape(12.dp),
            colors = ButtonDefaults.buttonColors(
                containerColor = ZaporColors.Accent,
                contentColor = ZaporColors.TextPrimary
            )
        ) {
            Icon(
                imageVector = Icons.Rounded.PlayArrow,
                contentDescription = null,
                modifier = Modifier.size(20.dp)
            )
            Spacer(modifier = Modifier.width(8.dp))
            Text(
                text = "Start Lockdown",
                style = MaterialTheme.typography.titleMedium.copy(fontWeight = FontWeight.Bold)
            )
        }
        if (!permissionStatus.corePermissionsReady) {
            Spacer(modifier = Modifier.height(6.dp))
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(6.dp)
            ) {
                Icon(
                    imageVector = Icons.Rounded.Warning,
                    contentDescription = null,
                    tint = ZaporColors.AccentHover,
                    modifier = Modifier.size(14.dp)
                )
                Text(
                    text = "Grant Accessibility & Overlay below for full enforcement. Device Admin is optional.",
                    style = MaterialTheme.typography.bodySmall,
                    color = ZaporColors.TextSecondary
                )
            }
        }
    } else if (snapshot.mode == SessionMode.CUSTOM_TIMER) {
        Button(
            onClick = {},
            enabled = false,
            modifier = Modifier
                .fillMaxWidth()
                .height(54.dp),
            shape = RoundedCornerShape(12.dp),
            colors = ButtonDefaults.buttonColors(
                disabledContainerColor = ZaporColors.SurfaceElevated,
                disabledContentColor = ZaporColors.TextSecondary
            ),
            border = BorderStroke(1.dp, ZaporColors.Border)
        ) {
            Icon(
                imageVector = Icons.Rounded.Lock,
                contentDescription = null,
                modifier = Modifier.size(18.dp)
            )
            Spacer(modifier = Modifier.width(8.dp))
            Text(
                text = "Locked until 00:00 (${DualTimerEngine.formatDuration(snapshot.currentFocusSeconds)})",
                style = ZaporMonoStyle.copy(fontSize = 13.sp, fontWeight = FontWeight.SemiBold)
            )
        }
    } else {
        OutlinedButton(
            onClick = onOpenStrictStopDialog,
            modifier = Modifier
                .fillMaxWidth()
                .height(54.dp),
            shape = RoundedCornerShape(12.dp),
            border = BorderStroke(1.dp, ZaporColors.Danger.copy(alpha = 0.7f)),
            colors = ButtonDefaults.outlinedButtonColors(
                containerColor = ZaporColors.DangerTint,
                contentColor = ZaporColors.Danger
            )
        ) {
            Icon(
                imageVector = Icons.Rounded.LockOpen,
                contentDescription = null,
                modifier = Modifier.size(18.dp)
            )
            Spacer(modifier = Modifier.width(8.dp))
            Text(
                text = "End Strict Stopwatch",
                style = MaterialTheme.typography.titleMedium.copy(fontWeight = FontWeight.SemiBold)
            )
        }
    }
}

@Composable
private fun PermissionsCard(
    status: PermissionStatus,
    isLocked: Boolean,
    onGrantAccessibility: () -> Unit,
    onGrantOverlay: () -> Unit,
    onGrantDeviceAdmin: () -> Unit,
    onRequestVpnPermission: () -> Unit
) {
    ZaporCard {
        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Icon(
                imageVector = Icons.Rounded.Shield,
                contentDescription = null,
                tint = ZaporColors.AccentHover,
                modifier = Modifier.size(18.dp)
            )
            Text(
                text = "Shield Permissions",
                style = MaterialTheme.typography.titleMedium,
                color = ZaporColors.TextPrimary
            )
        }

        Spacer(modifier = Modifier.height(10.dp))

        PermissionRow(
            title = "Accessibility Service",
            subtitle = "Detects & blocks disallowed apps + Settings",
            granted = status.accessibilityEnabled,
            actionEnabled = !isLocked,
            onGrant = onGrantAccessibility
        )
        HorizontalDivider(color = ZaporColors.Border, modifier = Modifier.padding(vertical = 8.dp))
        PermissionRow(
            title = "Display Over Other Apps",
            subtitle = "Raises fullscreen BLOCKED! overlay",
            granted = status.overlayEnabled,
            actionEnabled = !isLocked,
            onGrant = onGrantOverlay
        )
        HorizontalDivider(color = ZaporColors.Border, modifier = Modifier.padding(vertical = 8.dp))
        PermissionRow(
            title = "Device Admin Guard",
            subtitle = "Optional (Recommended for strict sessions)",
            granted = status.deviceAdminEnabled,
            actionEnabled = !isLocked,
            onGrant = onGrantDeviceAdmin
        )
        HorizontalDivider(color = ZaporColors.Border, modifier = Modifier.padding(vertical = 8.dp))
        PermissionRow(
            title = "Local DNS VPN Shield",
            subtitle = "Enforces domain allowlist on-device",
            granted = status.vpnPrepared,
            actionEnabled = !isLocked,
            onGrant = onRequestVpnPermission
        )
    }
}

@Composable
private fun PermissionRow(
    title: String,
    subtitle: String,
    granted: Boolean,
    actionEnabled: Boolean,
    onGrant: () -> Unit
) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.SpaceBetween
    ) {
        Column(modifier = Modifier.weight(1f).padding(end = 12.dp)) {
            Text(
                text = title,
                style = MaterialTheme.typography.bodyMedium.copy(fontWeight = FontWeight.SemiBold),
                color = ZaporColors.TextPrimary
            )
            Text(
                text = subtitle,
                style = MaterialTheme.typography.bodySmall,
                color = ZaporColors.TextSecondary
            )
        }

        if (granted) {
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(4.dp)
            ) {
                Icon(
                    imageVector = Icons.Rounded.CheckCircle,
                    contentDescription = "Enabled",
                    tint = ZaporColors.Success,
                    modifier = Modifier.size(16.dp)
                )
                Text(
                    text = "READY",
                    style = MaterialTheme.typography.labelMedium,
                    color = ZaporColors.Success
                )
            }
        } else {
            OutlinedButton(
                onClick = onGrant,
                enabled = actionEnabled,
                contentPadding = PaddingValues(horizontal = 12.dp, vertical = 4.dp),
                border = BorderStroke(1.dp, ZaporColors.Accent),
                shape = RoundedCornerShape(8.dp)
            ) {
                Text(
                    text = "Enable",
                    style = MaterialTheme.typography.bodySmall.copy(fontWeight = FontWeight.SemiBold),
                    color = ZaporColors.AccentHover
                )
            }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun AllowlistCard(
    allowlist: AllowlistConfig,
    isLocked: Boolean,
    domainInput: String,
    domainError: String?,
    onDomainInputChange: (String) -> Unit,
    onAddDomainClick: () -> Unit,
    onRemoveDomain: (String) -> Unit,
    onToggleAllowedApp: (AllowedAppEntry) -> Unit,
    onOpenAppPicker: () -> Unit
) {
    ZaporCard {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                Icon(
                    imageVector = Icons.Rounded.Apps,
                    contentDescription = null,
                    tint = ZaporColors.AccentHover,
                    modifier = Modifier.size(18.dp)
                )
                Text(
                    text = "Allowlist (Default Deny)",
                    style = MaterialTheme.typography.titleMedium,
                    color = ZaporColors.TextPrimary
                )
            }

            if (isLocked) {
                Text(
                    text = "READ-ONLY",
                    style = MaterialTheme.typography.labelMedium,
                    color = ZaporColors.AccentHover
                )
            }
        }

        Spacer(modifier = Modifier.height(12.dp))

        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Text(
                text = "Allowed Apps (${allowlist.allowedApps.size})",
                style = MaterialTheme.typography.bodySmall.copy(fontWeight = FontWeight.SemiBold),
                color = ZaporColors.TextSecondary
            )
            TextButton(
                onClick = onOpenAppPicker,
                enabled = !isLocked
            ) {
                Icon(
                    imageVector = Icons.Rounded.Add,
                    contentDescription = null,
                    modifier = Modifier.size(16.dp)
                )
                Spacer(modifier = Modifier.width(4.dp))
                Text("Pick Apps")
            }
        }

        if (allowlist.allowedApps.isEmpty()) {
            Text(
                text = "No study apps allowed yet. Everything except Home, System UI, and ZAPOR will be blocked.",
                style = MaterialTheme.typography.bodySmall,
                color = ZaporColors.TextSecondary
            )
        } else {
            FlowRow(
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                allowlist.allowedApps.forEach { app ->
                    RemovableChip(
                        label = app.displayName,
                        removable = !isLocked,
                        iconPackageName = app.packageName,
                        onRemove = { onToggleAllowedApp(app) }
                    )
                }
            }
        }

        HorizontalDivider(color = ZaporColors.Border, modifier = Modifier.padding(vertical = 14.dp))

        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(6.dp)
        ) {
            Icon(
                imageVector = Icons.Rounded.Public,
                contentDescription = null,
                tint = ZaporColors.TextSecondary,
                modifier = Modifier.size(15.dp)
            )
            Text(
                text = "Allowed Domains (${allowlist.allowedDomains.size})",
                style = MaterialTheme.typography.bodySmall.copy(fontWeight = FontWeight.SemiBold),
                color = ZaporColors.TextSecondary
            )
        }

        Spacer(modifier = Modifier.height(8.dp))

        FlowRow(
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            allowlist.allowedDomains.forEach { domain ->
                RemovableChip(
                    label = domain,
                    removable = !isLocked,
                    mono = true,
                    onRemove = { onRemoveDomain(domain) }
                )
            }
        }

        Spacer(modifier = Modifier.height(10.dp))

        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            verticalAlignment = Alignment.Top
        ) {
            OutlinedTextField(
                value = domainInput,
                onValueChange = onDomainInputChange,
                enabled = !isLocked,
                singleLine = true,
                placeholder = {
                    Text(
                        text = "docs.kotlinlang.org",
                        style = ZaporMonoStyle.copy(fontSize = 13.sp),
                        color = ZaporColors.TextSecondary
                    )
                },
                textStyle = ZaporMonoStyle.copy(fontSize = 13.sp, color = ZaporColors.TextPrimary),
                isError = domainError != null,
                supportingText = domainError?.let { err ->
                    { Text(err, color = ZaporColors.Danger, style = MaterialTheme.typography.bodySmall) }
                },
                colors = OutlinedTextFieldDefaults.colors(
                    focusedBorderColor = ZaporColors.Accent,
                    unfocusedBorderColor = ZaporColors.Border,
                    disabledBorderColor = ZaporColors.Border,
                    focusedContainerColor = ZaporColors.SurfaceElevated,
                    unfocusedContainerColor = ZaporColors.SurfaceElevated,
                    disabledContainerColor = ZaporColors.SurfaceElevated,
                    cursorColor = ZaporColors.AccentHover
                ),
                shape = RoundedCornerShape(10.dp),
                modifier = Modifier.weight(1f)
            )

            Button(
                onClick = onAddDomainClick,
                enabled = !isLocked && domainInput.isNotBlank(),
                modifier = Modifier.height(54.dp),
                shape = RoundedCornerShape(10.dp),
                colors = ButtonDefaults.buttonColors(
                    containerColor = ZaporColors.Accent,
                    contentColor = ZaporColors.TextPrimary
                )
            ) {
                Text("Add")
            }
        }
    }
}

@Composable
private fun RemovableChip(
    label: String,
    removable: Boolean,
    mono: Boolean = false,
    iconPackageName: String? = null,
    onRemove: () -> Unit
) {
    Surface(
        color = ZaporColors.SurfaceElevated,
        shape = RoundedCornerShape(8.dp),
        border = BorderStroke(1.dp, ZaporColors.Border)
    ) {
        Row(
            modifier = Modifier.padding(
                start = if (iconPackageName != null) 6.dp else 10.dp,
                end = if (removable) 4.dp else 10.dp,
                top = 6.dp,
                bottom = 6.dp
            ),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(6.dp)
        ) {
            if (iconPackageName != null) {
                AppIconImage(
                    packageName = iconPackageName,
                    contentDescription = label,
                    size = 18.dp,
                    cornerRadius = 4.dp
                )
            }
            Text(
                text = label,
                style = if (mono) {
                    ZaporMonoStyle.copy(fontSize = 12.sp)
                } else {
                    MaterialTheme.typography.bodySmall.copy(fontWeight = FontWeight.Medium)
                },
                color = ZaporColors.TextPrimary,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
            if (removable) {
                Icon(
                    imageVector = Icons.Rounded.Close,
                    contentDescription = "Remove $label",
                    tint = ZaporColors.TextSecondary,
                    modifier = Modifier
                        .size(16.dp)
                        .clip(RoundedCornerShape(4.dp))
                        .clickable(onClick = onRemove)
                )
            }
        }
    }
}

@Composable
private fun AppPickerDialog(
    installedApps: List<AllowedAppEntry>,
    selectedPackages: Set<String>,
    onToggle: (AllowedAppEntry) -> Unit,
    onDismiss: () -> Unit
) {
    var query by remember { mutableStateOf("") }
    val filtered = remember(installedApps, query) {
        val trimmed = query.trim().lowercase()
        if (trimmed.isEmpty()) installedApps
        else installedApps.filter {
            it.displayName.lowercase().contains(trimmed) ||
                it.packageName.lowercase().contains(trimmed)
        }
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = ZaporColors.Surface,
        titleContentColor = ZaporColors.TextPrimary,
        title = {
            Text("Select Allowed Apps", style = MaterialTheme.typography.titleLarge)
        },
        text = {
            Column(modifier = Modifier.fillMaxWidth()) {
                OutlinedTextField(
                    value = query,
                    onValueChange = { query = it },
                    singleLine = true,
                    placeholder = { Text("Search apps...") },
                    leadingIcon = {
                        Icon(Icons.Rounded.Search, contentDescription = null)
                    },
                    colors = OutlinedTextFieldDefaults.colors(
                        focusedBorderColor = ZaporColors.Accent,
                        unfocusedBorderColor = ZaporColors.Border,
                        focusedContainerColor = ZaporColors.SurfaceElevated,
                        unfocusedContainerColor = ZaporColors.SurfaceElevated
                    ),
                    shape = RoundedCornerShape(10.dp),
                    modifier = Modifier.fillMaxWidth()
                )
                Spacer(modifier = Modifier.height(10.dp))
                LazyColumn(
                    modifier = Modifier
                        .fillMaxWidth()
                        .heightIn(max = 320.dp)
                ) {
                    items(filtered, key = { it.packageName }) { app ->
                        val checked = app.packageName in selectedPackages
                        Row(
                            modifier = Modifier
                                .fillMaxWidth()
                                .clip(RoundedCornerShape(8.dp))
                                .clickable { onToggle(app) }
                                .padding(vertical = 6.dp, horizontal = 4.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Checkbox(
                                checked = checked,
                                onCheckedChange = { onToggle(app) },
                                colors = CheckboxDefaults.colors(
                                    checkedColor = ZaporColors.Accent,
                                    uncheckedColor = ZaporColors.TextSecondary,
                                    checkmarkColor = ZaporColors.TextPrimary
                                )
                            )
                            AppIconImage(
                                packageName = app.packageName,
                                contentDescription = app.displayName,
                                size = 34.dp,
                                cornerRadius = 8.dp
                            )
                            Spacer(modifier = Modifier.width(10.dp))
                            Column(modifier = Modifier.weight(1f)) {
                                Text(
                                    text = app.displayName,
                                    style = MaterialTheme.typography.bodyMedium,
                                    color = ZaporColors.TextPrimary,
                                    maxLines = 1,
                                    overflow = TextOverflow.Ellipsis
                                )
                                Text(
                                    text = app.packageName,
                                    style = ZaporMonoStyle.copy(fontSize = 11.sp),
                                    color = ZaporColors.TextSecondary,
                                    maxLines = 1,
                                    overflow = TextOverflow.Ellipsis
                                )
                            }
                        }
                    }
                }
            }
        },
        confirmButton = {
            Button(
                onClick = onDismiss,
                colors = ButtonDefaults.buttonColors(containerColor = ZaporColors.Accent)
            ) {
                Text("Done")
            }
        }
    )
}

@Composable
private fun StrictStopConfirmDialog(
    onConfirm: () -> Unit,
    onDismiss: () -> Unit
) {
    var typed by remember { mutableStateOf("") }
    val matched = typed.trim() == ZaporConstants.STRICT_STOP_PHRASE

    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = ZaporColors.Surface,
        titleContentColor = ZaporColors.TextPrimary,
        title = {
            Text("Break Strict Focus?", style = MaterialTheme.typography.titleLarge)
        },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                Text(
                    text = "Type the exact phrase below to confirm ending your Strict Stopwatch lockdown:",
                    style = MaterialTheme.typography.bodyMedium,
                    color = ZaporColors.TextSecondary
                )
                Surface(
                    color = ZaporColors.SurfaceElevated,
                    shape = RoundedCornerShape(8.dp),
                    border = BorderStroke(1.dp, ZaporColors.Border)
                ) {
                    Text(
                        text = ZaporConstants.STRICT_STOP_PHRASE,
                        style = ZaporMonoStyle.copy(fontSize = 12.sp, fontWeight = FontWeight.Bold),
                        color = ZaporColors.Danger,
                        modifier = Modifier.padding(10.dp)
                    )
                }
                OutlinedTextField(
                    value = typed,
                    onValueChange = { typed = it },
                    singleLine = true,
                    placeholder = { Text("Type phrase here...") },
                    textStyle = ZaporMonoStyle.copy(fontSize = 12.sp, color = ZaporColors.TextPrimary),
                    colors = OutlinedTextFieldDefaults.colors(
                        focusedBorderColor = ZaporColors.Danger,
                        unfocusedBorderColor = ZaporColors.Border,
                        focusedContainerColor = ZaporColors.SurfaceElevated,
                        unfocusedContainerColor = ZaporColors.SurfaceElevated
                    ),
                    modifier = Modifier.fillMaxWidth()
                )
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) {
                Text("Stay Locked", color = ZaporColors.AccentHover)
            }
        },
        confirmButton = {
            Button(
                onClick = onConfirm,
                enabled = matched,
                colors = ButtonDefaults.buttonColors(
                    containerColor = ZaporColors.Danger,
                    disabledContainerColor = ZaporColors.SurfaceElevated
                )
            ) {
                Text("Unlock")
            }
        }
    )
}

@Composable
private fun AccessibilityHelperDialog(
    onOpenAppInfo: () -> Unit,
    onOpenAccessibility: () -> Unit,
    onDismiss: () -> Unit
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = ZaporColors.Surface,
        titleContentColor = ZaporColors.TextPrimary,
        shape = RoundedCornerShape(14.dp),
        title = {
            Text("Enable Accessibility Shield", style = MaterialTheme.typography.titleLarge)
        },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                Text(
                    text = "Android warns about Accessibility for all app blockers so apps can't spy on you. Zapor only checks which app is open to enforce your allowlist.",
                    style = MaterialTheme.typography.bodyMedium,
                    color = ZaporColors.TextSecondary
                )
                Surface(
                    color = ZaporColors.SurfaceElevated,
                    shape = RoundedCornerShape(10.dp),
                    border = BorderStroke(1.dp, ZaporColors.Border)
                ) {
                    Column(
                        modifier = Modifier.padding(12.dp),
                        verticalArrangement = Arrangement.spacedBy(4.dp)
                    ) {
                        Text(
                            text = "ANDROID 13+ RESTRICTED SETTINGS",
                            style = MaterialTheme.typography.labelMedium,
                            color = ZaporColors.AccentHover
                        )
                        Text(
                            text = "If the toggle is grayed out: open App Info -> 3 dots (⋮) -> Allow restricted settings, then come back and turn Zapor on.",
                            style = MaterialTheme.typography.bodySmall,
                            color = ZaporColors.TextPrimary
                        )
                    }
                }
            }
        },
        dismissButton = {
            OutlinedButton(
                onClick = onOpenAppInfo,
                border = BorderStroke(1.dp, ZaporColors.Border),
                shape = RoundedCornerShape(8.dp)
            ) {
                Text("Open App Info", color = ZaporColors.TextPrimary)
            }
        },
        confirmButton = {
            Button(
                onClick = onOpenAccessibility,
                colors = ButtonDefaults.buttonColors(
                    containerColor = ZaporColors.Accent,
                    contentColor = ZaporColors.TextPrimary
                ),
                shape = RoundedCornerShape(8.dp)
            ) {
                Text("Open Accessibility")
            }
        }
    )
}

@Composable
private fun VpnHelperDialog(
    onContinue: () -> Unit,
    onDismiss: () -> Unit
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = ZaporColors.Surface,
        titleContentColor = ZaporColors.TextPrimary,
        shape = RoundedCornerShape(14.dp),
        title = {
            Text("Enable Local DNS Shield", style = MaterialTheme.typography.titleLarge)
        },
        text = {
            Text(
                text = "Android will ask to set up a VPN connection. This filter runs 100% on your device—no external server, no tracking, and zero browsing data leaves your phone.",
                style = MaterialTheme.typography.bodyMedium,
                color = ZaporColors.TextSecondary
            )
        },
        dismissButton = {
            TextButton(onClick = onDismiss) {
                Text("Cancel", color = ZaporColors.TextSecondary)
            }
        },
        confirmButton = {
            Button(
                onClick = onContinue,
                colors = ButtonDefaults.buttonColors(
                    containerColor = ZaporColors.Accent,
                    contentColor = ZaporColors.TextPrimary
                ),
                shape = RoundedCornerShape(8.dp)
            ) {
                Text("Continue to VPN Prompt")
            }
        }
    )
}

@Composable
private fun DeviceAdminHelperDialog(
    onContinue: () -> Unit,
    onDismiss: () -> Unit
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = ZaporColors.Surface,
        titleContentColor = ZaporColors.TextPrimary,
        shape = RoundedCornerShape(14.dp),
        title = {
            Text("Device Admin Guard", style = MaterialTheme.typography.titleLarge)
        },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(
                    text = "Optional (Recommended for strict sessions)",
                    style = MaterialTheme.typography.labelMedium,
                    color = ZaporColors.AccentHover
                )
                Text(
                    text = "Prevents uninstalling Zapor mid-lockdown. To uninstall later, disable Device Admin first.",
                    style = MaterialTheme.typography.bodyMedium,
                    color = ZaporColors.TextSecondary
                )
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) {
                Text("Skip", color = ZaporColors.TextSecondary)
            }
        },
        confirmButton = {
            Button(
                onClick = onContinue,
                colors = ButtonDefaults.buttonColors(
                    containerColor = ZaporColors.Accent,
                    contentColor = ZaporColors.TextPrimary
                ),
                shape = RoundedCornerShape(8.dp)
            ) {
                Text("Enable Guard")
            }
        }
    )
}

@Composable
private fun EmptyAllowlistWarningDialog(
    onPickAppsFirst: () -> Unit,
    onLockAnyway: () -> Unit,
    onDismiss: () -> Unit
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = ZaporColors.Surface,
        titleContentColor = ZaporColors.TextPrimary,
        shape = RoundedCornerShape(14.dp),
        title = {
            Text("Start With 0 Allowed Apps?", style = MaterialTheme.typography.titleLarge)
        },
        text = {
            Text(
                text = "No study apps are allowed yet. Everything except Zapor, your Home screen, and system tools will be blocked.",
                style = MaterialTheme.typography.bodyMedium,
                color = ZaporColors.TextSecondary
            )
        },
        dismissButton = {
            OutlinedButton(
                onClick = onLockAnyway,
                border = BorderStroke(1.dp, ZaporColors.Border),
                shape = RoundedCornerShape(8.dp)
            ) {
                Text("Lock Anyway", color = ZaporColors.TextPrimary)
            }
        },
        confirmButton = {
            Button(
                onClick = onPickAppsFirst,
                colors = ButtonDefaults.buttonColors(
                    containerColor = ZaporColors.Accent,
                    contentColor = ZaporColors.TextPrimary
                ),
                shape = RoundedCornerShape(8.dp)
            ) {
                Text("Pick Apps First")
            }
        }
    )
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun AchievementsCard(
    achievements: List<AchievementBadge>,
    currentStreakDays: Int,
    longestStreakDays: Int
) {
    var expanded by remember { mutableStateOf(true) }
    val unlockedCount = achievements.count { it.isUnlocked }

    ZaporCard {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .clickable { expanded = !expanded },
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                Icon(
                    imageVector = Icons.Rounded.EmojiEvents,
                    contentDescription = null,
                    tint = ZaporColors.AccentHover,
                    modifier = Modifier.size(18.dp)
                )
                Text(
                    text = "Achievements",
                    style = MaterialTheme.typography.titleMedium,
                    color = ZaporColors.TextPrimary
                )
            }

            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(6.dp)
            ) {
                Text(
                    text = "$unlockedCount/${achievements.size}",
                    style = ZaporMonoStyle.copy(fontSize = 11.sp, fontWeight = FontWeight.SemiBold),
                    color = ZaporColors.AccentHover
                )
                Icon(
                    imageVector = if (expanded) Icons.Rounded.ExpandLess else Icons.Rounded.ExpandMore,
                    contentDescription = if (expanded) "Collapse" else "Expand",
                    tint = ZaporColors.TextSecondary,
                    modifier = Modifier.size(18.dp)
                )
            }
        }

        if (expanded) {
            Spacer(modifier = Modifier.height(10.dp))
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                Surface(
                    modifier = Modifier.weight(1f),
                    color = ZaporColors.SurfaceElevated,
                    shape = RoundedCornerShape(10.dp),
                    border = BorderStroke(1.dp, ZaporColors.Border)
                ) {
                    Column(
                        modifier = Modifier.padding(horizontal = 12.dp, vertical = 10.dp),
                        horizontalAlignment = Alignment.CenterHorizontally
                    ) {
                        Text(
                            text = "CURRENT STREAK",
                            style = MaterialTheme.typography.labelMedium,
                            color = ZaporColors.TextSecondary
                        )
                        Text(
                            text = "$currentStreakDays day${if (currentStreakDays == 1) "" else "s"}",
                            style = ZaporMonoStyle.copy(fontSize = 14.sp, fontWeight = FontWeight.Bold),
                            color = if (currentStreakDays > 0) ZaporColors.AccentHover else ZaporColors.TextPrimary
                        )
                    }
                }

                Surface(
                    modifier = Modifier.weight(1f),
                    color = ZaporColors.SurfaceElevated,
                    shape = RoundedCornerShape(10.dp),
                    border = BorderStroke(1.dp, ZaporColors.Border)
                ) {
                    Column(
                        modifier = Modifier.padding(horizontal = 12.dp, vertical = 10.dp),
                        horizontalAlignment = Alignment.CenterHorizontally
                    ) {
                        Text(
                            text = "LONGEST STREAK",
                            style = MaterialTheme.typography.labelMedium,
                            color = ZaporColors.TextSecondary
                        )
                        Text(
                            text = "$longestStreakDays day${if (longestStreakDays == 1) "" else "s"}",
                            style = ZaporMonoStyle.copy(fontSize = 14.sp, fontWeight = FontWeight.Bold),
                            color = ZaporColors.TextPrimary
                        )
                    }
                }
            }

            Spacer(modifier = Modifier.height(12.dp))

            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                achievements.chunked(2).forEach { rowBadges ->
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(8.dp)
                    ) {
                        rowBadges.forEach { badge ->
                            Surface(
                                modifier = Modifier.weight(1f),
                                color = if (badge.isUnlocked) {
                                    ZaporColors.AccentTint
                                } else {
                                    ZaporColors.SurfaceElevated
                                },
                                shape = RoundedCornerShape(10.dp),
                                border = BorderStroke(
                                    1.dp,
                                    if (badge.isUnlocked) {
                                        ZaporColors.Accent.copy(alpha = 0.6f)
                                    } else {
                                        ZaporColors.Border
                                    }
                                )
                            ) {
                                Column(modifier = Modifier.padding(horizontal = 10.dp, vertical = 9.dp)) {
                                    Row(
                                        verticalAlignment = Alignment.CenterVertically,
                                        horizontalArrangement = Arrangement.spacedBy(5.dp)
                                    ) {
                                        Icon(
                                            imageVector = if (badge.isUnlocked) {
                                                Icons.Rounded.CheckCircle
                                            } else {
                                                Icons.Rounded.Lock
                                            },
                                            contentDescription = null,
                                            tint = if (badge.isUnlocked) {
                                                ZaporColors.AccentHover
                                            } else {
                                                ZaporColors.TextSecondary
                                            },
                                            modifier = Modifier.size(13.dp)
                                        )
                                        Text(
                                            text = badge.title,
                                            style = MaterialTheme.typography.bodySmall.copy(
                                                fontWeight = FontWeight.Bold
                                            ),
                                            color = if (badge.isUnlocked) {
                                                ZaporColors.TextPrimary
                                            } else {
                                                ZaporColors.TextSecondary
                                            },
                                            maxLines = 1,
                                            overflow = TextOverflow.Ellipsis
                                        )
                                    }
                                    Spacer(modifier = Modifier.height(2.dp))
                                    Text(
                                        text = badge.description,
                                        style = MaterialTheme.typography.bodySmall.copy(fontSize = 11.sp),
                                        color = ZaporColors.TextSecondary,
                                        maxLines = 2,
                                        overflow = TextOverflow.Ellipsis
                                    )
                                }
                            }
                        }
                        if (rowBadges.size == 1) {
                            Spacer(modifier = Modifier.weight(1f))
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun ZaporCard(
    modifier: Modifier = Modifier,
    content: @Composable () -> Unit
) {
    Surface(
        modifier = modifier.fillMaxWidth(),
        color = ZaporColors.Surface,
        shape = RoundedCornerShape(14.dp),
        border = BorderStroke(1.dp, ZaporColors.Border)
    ) {
        Column(modifier = Modifier.padding(16.dp)) {
            content()
        }
    }
}
