using UnityEngine;

public static class HapticManager
{
    private const long PulseMilliseconds = 45L;
    private static bool androidErrorLogged;

    public static void Vibrate()
    {
        float strength = GameSettings.HapticsIntensity;
        if (strength <= 0f) return;

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                int sdk = version.GetStatic<int>("SDK_INT");
                using (var vibrator = GetVibrator(activity, sdk))
                {
                    if (vibrator == null || !vibrator.Call<bool>("hasVibrator")) return;
                    if (sdk >= 26)
                    {
                        bool amplitudeControl = vibrator.Call<bool>("hasAmplitudeControl");
                        int amplitude = amplitudeControl ? Mathf.Clamp(Mathf.RoundToInt(strength * 255f), 1, 255) : -1;
                        using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                        using (var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", PulseMilliseconds, amplitude))
                            vibrator.Call("vibrate", effect);
                    }
                    else
                    {
                        vibrator.Call("vibrate", PulseMilliseconds);
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            if (!androidErrorLogged)
            {
                androidErrorLogged = true;
                Debug.LogWarning("Haptics: native vibration unavailable: " + e.Message);
            }
            Handheld.Vibrate();
        }
#elif UNITY_IOS && !UNITY_EDITOR
        // iOS fallback: zero disables; positive values use system vibration.
        // Core Haptics is required for genuine intensity control on iOS.
        Handheld.Vibrate();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject GetVibrator(AndroidJavaObject activity, int sdk)
    {
        if (sdk >= 31)
        {
            using (var manager = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager"))
            {
                if (manager != null)
                    return manager.Call<AndroidJavaObject>("getDefaultVibrator");
            }
        }
        return activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
    }
#endif
}
