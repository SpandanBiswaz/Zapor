package com.spandan.zapor.data

import java.util.concurrent.atomic.AtomicInteger

/**
 * Canonical copy displayed on the fullscreen BLOCKED! overlay.
 * Synchronized verbatim with:
 *   - src/Zapor.Core/Engine/RoastMessages.cs
 *   - web-blocked/assets/blocked.js
 *   - src/Zapor.Network/Fallback/blocked-offline.html
 */
object RoastMessages {
    const val HEADLINE = "BLOCKED!"
    const val SUB_MESSAGE = "Spandan thinks it's bad to be distracted"

    val rotatingRoasts: List<String> = listOf(
        "Spandan is watching your Deep Focus timer burn to 00:00...",
        "Nice try. Spandan wrote this bolt to stay locked.",
        "Go back to studying before Spandan resets your streak again.",
        "Bro really tried to sneak past the bolt. Back to the books.",
        "Spandan didn't spend his night coding this so you could watch Reels.",
        "Your Deep Focus timer just vaporized. Was it worth it?",
        "Task failed successfully: you got caught by your own blocker."
    )

    private val cursor = AtomicInteger(0)

    fun next(): String {
        val index = Math.floorMod(cursor.getAndIncrement(), rotatingRoasts.size)
        return rotatingRoasts[index]
    }

    fun at(index: Int): String {
        if (rotatingRoasts.isEmpty()) return SUB_MESSAGE
        return rotatingRoasts[Math.floorMod(index, rotatingRoasts.size)]
    }
}
