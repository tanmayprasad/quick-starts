package com.tmesto.quickstarts

import android.content.Context
import android.os.Build
import android.os.VibrationAttributes
import android.os.VibrationEffect
import android.os.Vibrator
import android.os.VibratorManager
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel

class MainActivity : FlutterActivity() {
    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        // The touchpad's haptics. Flutter's own HapticFeedback goes through the system's touch-feedback setting, which
        // some phones leave silent for a light tap; these are the phone's own crisp effects (click, tick, heavy click).
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "com.tmesto.quickstarts/haptics").setMethodCallHandler { call, result ->
            if (call.method == "play") result.success(play(call.argument<String>("effect") ?: "click")) else result.notImplemented()
        }
    }

    private fun vibrator(): Vibrator? =
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            (getSystemService(Context.VIBRATOR_MANAGER_SERVICE) as? VibratorManager)?.defaultVibrator
        } else {
            @Suppress("DEPRECATION")
            getSystemService(Context.VIBRATOR_SERVICE) as? Vibrator
        }

    /** True when a vibration was started. */
    private fun play(name: String): Boolean {
        val vibrator = vibrator() ?: return false
        if (!vibrator.hasVibrator()) return false
        val effect = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            VibrationEffect.createPredefined(
                when (name) {
                    "tick" -> VibrationEffect.EFFECT_TICK
                    "heavy" -> VibrationEffect.EFFECT_HEAVY_CLICK
                    "double" -> VibrationEffect.EFFECT_DOUBLE_CLICK
                    else -> VibrationEffect.EFFECT_CLICK
                }
            )
        } else {
            VibrationEffect.createOneShot(
                when (name) {
                    "tick" -> 8L
                    "heavy", "double" -> 30L
                    else -> 16L
                },
                VibrationEffect.DEFAULT_AMPLITUDE
            )
        }
        // Marked as touch feedback, so the phone's own intensity setting for it applies.
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            vibrator.vibrate(effect, VibrationAttributes.createForUsage(VibrationAttributes.USAGE_TOUCH))
        } else {
            vibrator.vibrate(effect)
        }
        return true
    }
}
