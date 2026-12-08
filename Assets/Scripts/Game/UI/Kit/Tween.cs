using System;
using System.Collections;
using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>Motion tự viết (không dùng thư viện tween — thiết kế §3). Mọi hàm là coroutine.</summary>
    public static class Tween
    {
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) / 2f;
        public static float OutBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f); }

        /// <summary>Gentle spring reference from the Main morph table. Normalize at the endpoint and keep the overshoot.</summary>
        public static float GentleSpring(float seconds, float duration)
        {
            if (seconds >= duration) return 1f;
            if (seconds <= 0f) return 0f;
            return GentleResponse(seconds) / GentleResponse(duration);
        }

        static float GentleResponse(float seconds)
        {
            // Mass 1, stiffness 100, damping 15, initially at rest.
            const float decay = 7.5f;
            float frequency = Mathf.Sqrt(100f - decay * decay);
            float angle = frequency * seconds;
            return 1f - Mathf.Exp(-decay * seconds) * (Mathf.Cos(angle) + decay / frequency * Mathf.Sin(angle));
        }

        /// <summary>cubic-bezier(x1,y1,x2,y2) kiểu CSS — dùng cho easing trích từ Figma (get_motion_context).</summary>
        public static Func<float, float> Bezier(float x1, float y1, float x2, float y2)
        {
            return t =>
            {
                if (t <= 0f) return 0f; if (t >= 1f) return 1f;
                float u = t;
                for (int i = 0; i < 8; i++)
                {
                    float x = Cx(u, x1, x2) - t;
                    float dx = 3f * (1 - u) * (1 - u) * x1 + 6f * (1 - u) * u * (x2 - x1) + 3f * u * u * (1 - x2);
                    if (Mathf.Abs(dx) < 1e-5f) break;
                    u = Mathf.Clamp01(u - x / dx);
                }
                return Cx(u, y1, y2);
            };
        }
        static float Cx(float u, float a, float b) => 3f * (1 - u) * (1 - u) * u * a + 3f * (1 - u) * u * u * b + u * u * u;

        public static readonly Func<float, float> Linear = t => t;
        public static readonly Func<float, float> CssEaseOut = Bezier(0f, 0f, 0.58f, 1f);
        public static readonly Func<float, float> CssEaseIn = Bezier(0.42f, 0f, 1f, 1f);
        public static readonly Func<float, float> CssEaseInOut = Bezier(0.42f, 0f, 0.58f, 1f);
        public static readonly Func<float, float> Overshoot = Bezier(0.45f, 1.45f, 0.8f, 1f); // cubic-bezier(0.45,1.45,0.8,1) của Figma

        /// <summary>Giá trị tại thời điểm t theo danh sách keyframe (times tăng dần, ease[i] áp cho đoạn i→i+1, null = tuyến tính).</summary>
        public static float Keys(float t, float[] times, float[] values, Func<float, float>[] eases = null)
        {
            if (t <= times[0]) return values[0];
            for (int i = 0; i < times.Length - 1; i++)
            {
                if (t > times[i + 1]) continue;
                float k = (t - times[i]) / Mathf.Max(times[i + 1] - times[i], 1e-5f);
                var e = eases != null && i < eases.Length ? eases[i] : null;
                return Mathf.LerpUnclamped(values[i], values[i + 1], e != null ? e(k) : k);
            }
            return values[values.Length - 1];
        }

        /// <summary>Đổi pivot về giữa mà không làm phần tử nhảy chỗ (để scale/xoay quanh tâm).</summary>
        public static RectTransform CenterPivot(RectTransform rt)
        {
            if (rt.pivot == new Vector2(0.5f, 0.5f)) return rt; // đã căn giữa (gọi lại không làm lệch)
            var size = rt.sizeDelta;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += new Vector2(size.x * 0.5f, -size.y * 0.5f);
            return rt;
        }

        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null)
        {
            ease = ease ?? OutCubic;
            float t = 0f;
            while (t < duration)
            {
                step(ease(Mathf.Clamp01(t / duration)));
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            step(1f);
        }

        public static IEnumerator MoveWorld(Transform tr, Vector3 to, float duration, Func<float, float> ease = null)
        {
            var from = tr.position;
            yield return Run(duration, k => tr.position = Vector3.LerpUnclamped(from, to, k), ease);
        }

        public static IEnumerator Anchored(RectTransform rt, Vector2 to, float duration, Func<float, float> ease = null)
        {
            var from = rt.anchoredPosition;
            yield return Run(duration, k => rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k), ease);
        }

        public static IEnumerator Scale(Transform tr, float to, float duration, Func<float, float> ease = null)
        {
            var from = tr.localScale.x;
            yield return Run(duration, k => tr.localScale = Vector3.one * Mathf.LerpUnclamped(from, to, k), ease);
        }

        /// <summary>Rung ngang tắt dần (đặt sai).</summary>
        public static IEnumerator Shake(Transform tr, float amplitude = 18f, float duration = 0.32f)
        {
            var basePos = tr.localPosition;
            yield return Run(duration, k =>
            {
                float damp = 1f - k;
                tr.localPosition = basePos + Vector3.right * Mathf.Sin(k * Mathf.PI * 6f) * amplitude * damp;
            }, t => t);
            tr.localPosition = basePos;
        }

        public static IEnumerator Fade(CanvasGroup g, float to, float duration)
        {
            float from = g.alpha;
            yield return Run(duration, k => g.alpha = Mathf.Lerp(from, to, k), t => t);
        }
    }
}
