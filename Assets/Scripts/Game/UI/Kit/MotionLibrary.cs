using System;
using System.Collections;
using DramaPuzzle.Core.Motion;
using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>Giữ MotionSpec đã parse (một lần mỗi phiên) và phát track theo thời gian thực.</summary>
    public static class MotionLibrary
    {
        static MotionSpec spec;
        static TextAsset source;

        public static MotionSpec Spec => spec;

        public static void Init(TextAsset json)
        {
            if (json == null || json == source) return;
            try { spec = MotionSpec.Parse(json.text); source = json; }
            catch (Exception e) { Debug.LogError($"[Motion] Không đọc được motion_spec.json: {e.Message}"); }
        }

        public static MotionTrack Track(string frame, string layer, string field) => spec?.Track(frame, layer, field);
        public static MotionLayer Layer(string frame, string layer) => spec?.Layer(frame, layer);

        /// <summary>Gọi <paramref name="apply"/> mỗi frame với t (giây theo timeline Figma) từ <paramref name="from"/> tới <paramref name="to"/>.</summary>
        public static IEnumerator Play(float from, float to, Action<float> apply)
        {
            float t = from;
            while (t < to)
            {
                apply(t);
                yield return null;
                t += Time.unscaledDeltaTime;
            }
            apply(to);
        }

        public static float S(this MotionTrack track, float t, float fallback) => track != null ? (float)track.Sample(t) : fallback;
    }
}
