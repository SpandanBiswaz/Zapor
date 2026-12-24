package com.spandan.zapor.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import com.spandan.zapor.ZaporConstants

/**
 * Exact dark-slate palette tokens matching zapor.pages.dev and Zapor.App KazhdyyDark.xaml.
 */
object ZaporColors {
    val Background = Color(ZaporConstants.COLOR_BACKGROUND)
    val Surface = Color(ZaporConstants.COLOR_SURFACE)
    val SurfaceElevated = Color(ZaporConstants.COLOR_SURFACE_ELEVATED)
    val Border = Color(ZaporConstants.COLOR_BORDER)
    val Accent = Color(ZaporConstants.COLOR_ACCENT)
    val AccentHover = Color(ZaporConstants.COLOR_ACCENT_HOVER)
    val AccentTint = Color(ZaporConstants.COLOR_ACCENT_TINT)
    val TextPrimary = Color(ZaporConstants.COLOR_TEXT_PRIMARY)
    val TextSecondary = Color(ZaporConstants.COLOR_TEXT_SECONDARY)
    val Danger = Color(ZaporConstants.COLOR_DANGER)
    val DangerTint = Color(0x22EF4444)
    val Success = Color(0xFF22C55E)
    val SuccessTint = Color(0x2222C55E)
}

private val ZaporDarkColorScheme = darkColorScheme(
    primary = ZaporColors.Accent,
    onPrimary = ZaporColors.TextPrimary,
    primaryContainer = ZaporColors.AccentTint,
    onPrimaryContainer = ZaporColors.AccentHover,
    secondary = ZaporColors.AccentHover,
    onSecondary = ZaporColors.Background,
    background = ZaporColors.Background,
    onBackground = ZaporColors.TextPrimary,
    surface = ZaporColors.Surface,
    onSurface = ZaporColors.TextPrimary,
    surfaceVariant = ZaporColors.SurfaceElevated,
    onSurfaceVariant = ZaporColors.TextSecondary,
    outline = ZaporColors.Border,
    error = ZaporColors.Danger,
    onError = ZaporColors.TextPrimary
)

val ZaporMonoStyle = TextStyle(
    fontFamily = FontFamily.Monospace,
    fontFeatureSettings = "tnum"
)

private val ZaporTypography = Typography(
    headlineLarge = TextStyle(
        fontFamily = FontFamily.SansSerif,
        fontWeight = FontWeight.ExtraBold,
        fontSize = 32.sp,
        lineHeight = 36.sp,
        letterSpacing = (-0.5).sp
    ),
    titleLarge = TextStyle(
        fontFamily = FontFamily.SansSerif,
        fontWeight = FontWeight.Bold,
        fontSize = 20.sp,
        lineHeight = 26.sp
    ),
    titleMedium = TextStyle(
        fontFamily = FontFamily.SansSerif,
        fontWeight = FontWeight.SemiBold,
        fontSize = 15.sp,
        lineHeight = 20.sp
    ),
    bodyMedium = TextStyle(
        fontFamily = FontFamily.SansSerif,
        fontWeight = FontWeight.Normal,
        fontSize = 14.sp,
        lineHeight = 20.sp
    ),
    bodySmall = TextStyle(
        fontFamily = FontFamily.SansSerif,
        fontWeight = FontWeight.Normal,
        fontSize = 12.sp,
        lineHeight = 16.sp
    ),
    labelMedium = TextStyle(
        fontFamily = FontFamily.Monospace,
        fontWeight = FontWeight.SemiBold,
        fontSize = 11.sp,
        letterSpacing = 0.6.sp,
        fontFeatureSettings = "tnum"
    )
)

@Composable
fun ZaporTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = ZaporDarkColorScheme,
        typography = ZaporTypography,
        content = content
    )
}
