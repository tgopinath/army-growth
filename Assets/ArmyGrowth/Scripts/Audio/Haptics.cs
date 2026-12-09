using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Short vibration pulses on Android (gate pass, hits, explosions, boss slams). Uses the platform
    /// Vibrator with millisecond control; Handheld.Vibrate is referenced so Unity adds the VIBRATE
    /// permission. A no-op on other platforms and when the player turns vibration off.
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;
        static float lastPulse;

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static bool resolved;
#endif

        public static void Light() => Pulse(12);
        public static void Medium() => Pulse(28);
        public static void Heavy() => Pulse(60);

        public static void Pulse(long milliseconds)
        {
            if (!Enabled) return;
            if (Time.unscaledTime - lastPulse < 0.06f) return; // avoid a constant buzz
            lastPulse = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!resolved)
                {
                    resolved = true;
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                if (vibrator != null) vibrator.Call("vibrate", milliseconds);
                else Handheld.Vibrate();
            }
            catch (System.Exception)
            {
                vibrator = null;
            }
#endif
        }
    }
}
