package com.spandan.zapor

import android.net.Uri

/**
 * Shared constants across ZAPOR Android components.
 * Kept aligned with Zapor.Core.Interop.ZaporConstants and web-blocked/.
 */
object ZaporConstants {
    const val PRODUCT_NAME = "Zapor"
    const val PRODUCT_DISPLAY_NAME = "ZAPOR"

    const val BLOCKED_REDIRECT_BASE_URL = "https://zapor.pages.dev/blocked"
    const val STRICT_STOP_PHRASE = "I AM CHOOSING TO BREAK MY FOCUS"
    const val DEFAULT_CUSTOM_DURATION_SECONDS = 3600L

    val DEFAULT_ALLOWED_DOMAINS: List<String> = listOf(
        "ncert.nic.in",
        "github.com",
        "khanacademy.org",
        "zapor.pages.dev"
    )

    // System packages blocked unconditionally during active lockdown.
    val ALWAYS_BLOCKED_PACKAGES: Set<String> = setOf(
        "com.android.settings"
    )

    // Design tokens (exact match to zapor.pages.dev & Zapor.App KazhdyyDark.xaml)
    const val COLOR_BACKGROUND = 0xFF111318
    const val COLOR_SURFACE = 0xFF14171D
    const val COLOR_SURFACE_ELEVATED = 0xFF1C2029
    const val COLOR_BORDER = 0xFF262B36
    const val COLOR_ACCENT = 0xFF8B5CF6
    const val COLOR_ACCENT_HOVER = 0xFFA78BFA
    const val COLOR_ACCENT_TINT = 0x248B5CF6
    const val COLOR_TEXT_PRIMARY = 0xFFF3F4F6
    const val COLOR_TEXT_SECONDARY = 0xFF9CA3AF
    const val COLOR_DANGER = 0xFFEF4444

    fun buildBlockedRedirectUrl(domain: String, deepReset: Boolean = true): String {
        val safeDomain = Uri.encode(domain.trim().ifBlank { "unknown" })
        val resetFlag = if (deepReset) "1" else "0"
        return "$BLOCKED_REDIRECT_BASE_URL?site=$safeDomain&deep_reset=$resetFlag"
    }
}
