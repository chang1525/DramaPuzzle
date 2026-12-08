#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

namespace DramaPuzzle.Game.Dev
{
    /// <summary>
    /// Chỉ trong Editor: mặc định Input System tắt chuột khi Unity mất focus / Game view chưa được click,
    /// nên kéo thả lúc được lúc không. Bật input luôn đi vào Game view và bật lại chuột khi Play.
    /// (Chỉ đổi cấu hình trong bộ nhớ, không ghi vào project; bản build không bị ảnh hưởng.)
    /// </summary>
    internal static class EditorInputFocusFix
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Apply()
        {
            var s = InputSystem.settings;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var d in InputSystem.devices) if (!d.enabled) InputSystem.EnableDevice(d);
            InputSystem.onDeviceChange -= Keep;
            InputSystem.onDeviceChange += Keep;
        }

        static void Keep(InputDevice d, InputDeviceChange c)
        {
            if (c == InputDeviceChange.Disabled && d is Pointer) InputSystem.EnableDevice(d);
        }
    }
}
#endif
