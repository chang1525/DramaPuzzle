using System;
using UnityEngine;

namespace DramaPuzzle.Game.Audio
{
    /// <summary>
    /// Rung (GDD §8.2: bật/tắt độc lập với Music/Sound). Android dùng Vibrator để rung ngắn theo mẫu;
    /// iOS chỉ có Handheld.Vibrate (dài) nên chỉ dùng cho khoảnh khắc mạnh. Editor/PC: không làm gì.
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;

        public static void Light() => Run(new long[] { 0, 30 }, false);              // bật công tắc
        public static void Wrong() => Run(new long[] { 0, 70 }, false);              // đặt sai
        public static void Success() => Run(new long[] { 0, 40, 80, 90 }, false);    // đặt nhân vật cuối
        public static void Heavy() => Run(new long[] { 0, 180 }, true);              // hết tim, splat khổng lồ

        /// <param name="pattern">mili giây: chờ, rung, nghỉ, rung…</param>
        static void Run(long[] pattern, bool strong)
        {
            if (!Enabled || !Application.isMobilePlatform) return;
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    if (version.GetStatic<int>("SDK_INT") >= 26)
                        using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
                        using (var effect = effects.CallStatic<AndroidJavaObject>("createWaveform", pattern, -1))
                            vibrator.Call("vibrate", effect);
                    else vibrator.Call("vibrate", pattern, -1);
                }
#elif UNITY_IOS && !UNITY_EDITOR
                if (strong) Handheld.Vibrate();
#endif
            }
            catch (Exception e) { Debug.LogWarning("[Haptics] " + e.Message); }
        }

#if UNITY_ANDROID || UNITY_IOS
        // Có tham chiếu Handheld.Vibrate thì Unity mới tự thêm quyền VIBRATE vào AndroidManifest.
        [UnityEngine.Scripting.Preserve]
        static void KeepVibratePermission() => Handheld.Vibrate();
#endif
    }
}
