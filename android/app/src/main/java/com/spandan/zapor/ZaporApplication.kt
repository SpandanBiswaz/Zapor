package com.spandan.zapor

import android.app.Application
import com.spandan.zapor.data.ZaporPreferences
import com.spandan.zapor.engine.DualTimerEngine

/**
 * Application entry point ensuring shared ZaporPreferences and DualTimerEngine
 * are initialized before any Activity or background Service runs.
 */
class ZaporApplication : Application() {

    lateinit var preferences: ZaporPreferences
        private set

    lateinit var timerEngine: DualTimerEngine
        private set

    override fun onCreate() {
        super.onCreate()
        preferences = ZaporPreferences(this)
        timerEngine = DualTimerEngine.getInstance(preferences)
    }
}
