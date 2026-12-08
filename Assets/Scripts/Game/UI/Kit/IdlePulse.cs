using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.Popups;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>
    /// Motion chờ dùng chung toàn game (GDD §8.4): phồng–xẹp nhẹ cho nút cần bấm (1.03–1.04, ~1.3 s) và phần thưởng (1.07).
    /// Chạy sau khi popup cha vào xong, dừng (về 1) khi người chơi đang chạm, chạy lại sau khi nhả.
    /// Đường cong lấy từ motion_spec (Series 536:50 "Button - Continue": 1 → 1.03 → 1 IO, chu kỳ 1.3 s); biên độ đổi theo preset.
    /// </summary>
    public sealed class IdlePulse : MonoBehaviour
    {
        public const string SpecFrame = "536:5", SpecLayer = "536:50";
        public const float Primary = 1.03f, Strong = 1.04f, Reward = 1.07f;

        [SerializeField] float amplitude = Primary;
        [SerializeField] float period = 1.3f;
        [SerializeField] float phase;

        Transform target;
        PopupBase popup;
        float t, weight, resumeAt;

        /// <summary>Gắn motion chờ cho <paramref name="host"/> (scale chính transform đó).</summary>
        public static IdlePulse Attach(GameObject host, float amplitude = Primary, float phase = 0f)
        {
            if (!host.TryGetComponent(out IdlePulse p)) p = host.AddComponent<IdlePulse>();
            p.amplitude = amplitude; p.phase = phase;
            return p;
        }

        void OnEnable()
        {
            target = transform;
            popup = GetComponentInParent<PopupBase>(true);
            t = phase; weight = 0f; resumeAt = 0f;
        }

        void OnDisable() { if (target != null) target.localScale = Vector3.one; }

        /// <summary>Hệ số scale tại thời điểm <paramref name="seconds"/> (đã chuẩn hoá biên độ). Dùng cho test.</summary>
        public static float Evaluate(float seconds, float amplitude, float period = 1.3f)
        {
            var track = MotionLibrary.Track(SpecFrame, SpecLayer, "SCALE_XY");
            float specAmp = 0.03f, specPeriod = 1.3f;
            float k = Mathf.Repeat(seconds, period) / period * specPeriod;
            float raw = track != null ? (float)track.Sample(k) : 1f + specAmp * (float)MotionEasing.EaseInOut(k < 0.65f ? k / 0.65f : 1f - (k - 0.65f) / 0.65f);
            return 1f + (raw - 1f) / specAmp * (amplitude - 1f);
        }

        bool UserTouching()
        {
            var p = Pointer.current;
            return p != null && p.press.isPressed;
        }

        void Update()
        {
            bool blocked = popup != null && popup.IsAnimatingOpen;
            if (UserTouching()) resumeAt = Time.unscaledTime + 0.7f; // đợi nhún nút (0.62 s) xong
            bool run = !blocked && Time.unscaledTime >= resumeAt;
            weight = Mathf.MoveTowards(weight, run ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (run) t += Time.unscaledDeltaTime;
            if (weight <= 0f) { if (!blocked) t = phase; return; }
            float s = Mathf.LerpUnclamped(1f, Evaluate(t, amplitude, period), weight);
            target.localScale = new Vector3(s, s, 1f);
        }
    }
}
