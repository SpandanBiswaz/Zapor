package com.spandan.zapor.ui

import android.content.Intent
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.OnBackPressedCallback
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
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
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.spandan.zapor.R
import com.spandan.zapor.ZaporApplication
import com.spandan.zapor.data.AllowedAppEntry
import com.spandan.zapor.data.RoastMessages
import com.spandan.zapor.ui.theme.ZaporColors
import com.spandan.zapor.ui.theme.ZaporMonoStyle
import com.spandan.zapor.ui.theme.ZaporTheme
import kotlinx.coroutines.delay

/**
 * Fullscreen, back-button-disabled BLOCKED! overlay raised whenever the user opens
 * a disallowed app, tries to enter System Settings, or requests a disallowed domain.
 */
class BlockedActivity : ComponentActivity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        // Disable hardware/gesture back button completely.
        onBackPressedDispatcher.addCallback(this, object : OnBackPressedCallback(true) {
            override fun handleOnBackPressed() {
                // Intentionally blocked until user chooses an allowed study app or Zapor.
            }
        })

        renderFromIntent(intent)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        setIntent(intent)
        renderFromIntent(intent)
    }

    private fun renderFromIntent(sourceIntent: Intent?) {
        val target = sourceIntent?.getStringExtra(EXTRA_BLOCKED_TARGET).orEmpty()
            .ifBlank { "unknown" }
        val deepReset = sourceIntent?.getBooleanExtra(EXTRA_DEEP_RESET, true) ?: true
        val initialRoast = sourceIntent?.getStringExtra(EXTRA_ROAST_MESSAGE)
            ?: RoastMessages.at(0)
        val redirectUrl = sourceIntent?.getStringExtra(EXTRA_REDIRECT_URL)

        val engine = (application as? ZaporApplication)?.timerEngine
        val allowedApps = engine?.allowlist?.value?.allowedApps.orEmpty()

        setContent {
            ZaporTheme {
                BackHandler(enabled = true) {
                    // Back navigation disabled on the BLOCKED! overlay.
                }
                BlockedOverlayContent(
                    blockedTarget = target,
                    deepReset = deepReset,
                    initialRoast = initialRoast,
                    redirectUrl = redirectUrl,
                    allowedApps = allowedApps,
                    onSelectStudyApp = { app -> openAllowedApp(app.packageName) },
                    onBackToZapor = { openZaporDashboard() }
                )
            }
        }
    }

    private fun openAllowedApp(targetPackage: String) {
        val engine = (application as? ZaporApplication)?.timerEngine
        engine?.dismissBlockedOverlay()

        val launchIntent = packageManager.getLaunchIntentForPackage(targetPackage)?.apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
        }

        if (launchIntent != null) {
            startActivity(launchIntent)
            finish()
        } else {
            openZaporDashboard()
        }
    }

    private fun openZaporDashboard() {
        val engine = (application as? ZaporApplication)?.timerEngine
        engine?.dismissBlockedOverlay()

        val dashboardIntent = Intent(this, MainActivity::class.java).apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
        }
        startActivity(dashboardIntent)
        finish()
    }

    companion object {
        const val EXTRA_BLOCKED_TARGET = "extra_blocked_target"
        const val EXTRA_IS_DOMAIN = "extra_is_domain"
        const val EXTRA_DEEP_RESET = "extra_deep_reset"
        const val EXTRA_ROAST_MESSAGE = "extra_roast_message"
        const val EXTRA_REDIRECT_URL = "extra_redirect_url"
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun BlockedOverlayContent(
    blockedTarget: String,
    deepReset: Boolean,
    initialRoast: String,
    redirectUrl: String?,
    allowedApps: List<AllowedAppEntry>,
    onSelectStudyApp: (AllowedAppEntry) -> Unit,
    onBackToZapor: () -> Unit
) {
    val roasts = remember(initialRoast) {
        val list = RoastMessages.rotatingRoasts
        val startIndex = list.indexOf(initialRoast).takeIf { it >= 0 } ?: 0
        List(list.size) { offset -> list[(startIndex + offset) % list.size] }
    }
    var roastIndex by remember(roasts) { mutableIntStateOf(0) }

    LaunchedEffect(roasts) {
        while (true) {
            delay(4000L)
            roastIndex = (roastIndex + 1) % roasts.size
        }
    }

    Box(
        modifier = Modifier
            .fillMaxSize()
            .background(ZaporColors.Background)
            .padding(20.dp),
        contentAlignment = Alignment.Center
    ) {
        Surface(
            modifier = Modifier.fillMaxWidth(),
            color = ZaporColors.Surface,
            shape = RoundedCornerShape(16.dp),
            border = BorderStroke(1.dp, ZaporColors.Border)
        ) {
            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .verticalScroll(rememberScrollState())
                    .padding(horizontal = 24.dp, vertical = 30.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.Center
            ) {
                Box(
                    modifier = Modifier
                        .size(64.dp)
                        .clip(RoundedCornerShape(14.dp))
                        .background(ZaporColors.SurfaceElevated)
                        .border(1.dp, ZaporColors.Border, RoundedCornerShape(14.dp)),
                    contentAlignment = Alignment.Center
                ) {
                    Image(
                        painter = painterResource(id = R.drawable.zapor_logo),
                        contentDescription = "ZAPOR logo",
                        contentScale = ContentScale.Fit,
                        modifier = Modifier.size(44.dp)
                    )
                }

                Spacer(modifier = Modifier.height(20.dp))

                Text(
                    text = RoastMessages.HEADLINE,
                    style = MaterialTheme.typography.headlineLarge.copy(
                        fontSize = 44.sp,
                        fontWeight = FontWeight.ExtraBold,
                        letterSpacing = 1.sp
                    ),
                    color = ZaporColors.TextPrimary,
                    textAlign = TextAlign.Center
                )

                Spacer(modifier = Modifier.height(8.dp))

                Text(
                    text = RoastMessages.SUB_MESSAGE,
                    style = MaterialTheme.typography.titleMedium.copy(
                        fontSize = 17.sp,
                        fontWeight = FontWeight.SemiBold
                    ),
                    color = ZaporColors.AccentHover,
                    textAlign = TextAlign.Center
                )

                Spacer(modifier = Modifier.height(20.dp))

                Surface(
                    color = ZaporColors.SurfaceElevated,
                    shape = RoundedCornerShape(10.dp),
                    border = BorderStroke(1.dp, ZaporColors.Danger.copy(alpha = 0.5f)),
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Column(
                        modifier = Modifier.padding(horizontal = 14.dp, vertical = 12.dp),
                        horizontalAlignment = Alignment.CenterHorizontally
                    ) {
                        val badgeText = if (deepReset) {
                            "Blocked: $blockedTarget — Deep Focus Timer reset to 00:00"
                        } else {
                            "Blocked: $blockedTarget"
                        }
                        Text(
                            text = badgeText,
                            style = ZaporMonoStyle.copy(
                                fontSize = 12.sp,
                                fontWeight = FontWeight.SemiBold
                            ),
                            color = ZaporColors.TextPrimary,
                            textAlign = TextAlign.Center
                        )
                        if (!redirectUrl.isNullOrBlank()) {
                            Spacer(modifier = Modifier.height(4.dp))
                            Text(
                                text = redirectUrl,
                                style = ZaporMonoStyle.copy(fontSize = 10.sp),
                                color = ZaporColors.TextSecondary,
                                textAlign = TextAlign.Center
                            )
                        }
                    }
                }

                Spacer(modifier = Modifier.height(16.dp))

                Text(
                    text = roasts[roastIndex],
                    style = MaterialTheme.typography.bodyMedium,
                    color = ZaporColors.TextSecondary,
                    textAlign = TextAlign.Center,
                    modifier = Modifier.padding(horizontal = 4.dp)
                )

                Spacer(modifier = Modifier.height(24.dp))

                if (allowedApps.isNotEmpty()) {
                    Text(
                        text = "RETURN TO STUDY APP",
                        style = MaterialTheme.typography.labelMedium,
                        color = ZaporColors.AccentHover,
                        modifier = Modifier.fillMaxWidth(),
                        textAlign = TextAlign.Center
                    )

                    Spacer(modifier = Modifier.height(10.dp))

                    FlowRow(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally),
                        verticalArrangement = Arrangement.spacedBy(8.dp)
                    ) {
                        allowedApps.forEach { app ->
                            Surface(
                                color = ZaporColors.SurfaceElevated,
                                shape = RoundedCornerShape(10.dp),
                                border = BorderStroke(1.dp, ZaporColors.Accent.copy(alpha = 0.45f)),
                                modifier = Modifier.clickable { onSelectStudyApp(app) }
                            ) {
                                Row(
                                    modifier = Modifier.padding(horizontal = 12.dp, vertical = 9.dp),
                                    verticalAlignment = Alignment.CenterVertically,
                                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                                ) {
                                    AppIconImage(
                                        packageName = app.packageName,
                                        contentDescription = app.displayName,
                                        size = 24.dp,
                                        cornerRadius = 6.dp
                                    )
                                    Text(
                                        text = app.displayName,
                                        style = MaterialTheme.typography.bodyMedium.copy(
                                            fontWeight = FontWeight.SemiBold
                                        ),
                                        color = ZaporColors.TextPrimary,
                                        maxLines = 1,
                                        overflow = TextOverflow.Ellipsis
                                    )
                                }
                            }
                        }
                    }

                    Spacer(modifier = Modifier.height(14.dp))

                    OutlinedButton(
                        onClick = onBackToZapor,
                        border = BorderStroke(1.dp, ZaporColors.Border),
                        shape = RoundedCornerShape(10.dp)
                    ) {
                        Text(
                            text = "Back to Zapor",
                            style = MaterialTheme.typography.bodySmall.copy(fontWeight = FontWeight.SemiBold),
                            color = ZaporColors.TextSecondary
                        )
                    }
                } else {
                    Button(
                        onClick = onBackToZapor,
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(50.dp),
                        shape = RoundedCornerShape(10.dp),
                        colors = ButtonDefaults.buttonColors(
                            containerColor = ZaporColors.Accent,
                            contentColor = ZaporColors.TextPrimary
                        )
                    ) {
                        Text(
                            text = "Back to Zapor",
                            style = MaterialTheme.typography.titleMedium.copy(fontWeight = FontWeight.SemiBold)
                        )
                    }
                }
            }
        }
    }
}
