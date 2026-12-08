using System;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>Figma loops 238:1464 and 427:2. Keyframes are recorded in gameplay_idle_motion.md.</summary>
    public static class GameplayIdleMotion
    {
        public const float IdleDuration = 5f;
        public const float NotesDuration = 2f;
        public const float BlendSeconds = 0.16f;
        const float AdsCycle = IdleDuration / 2f;

        public enum ActorTrack { Alex, Bobo, Swing, Table }

        static readonly Func<float, float> In = Tween.CssEaseIn;
        static readonly Func<float, float> Out = Tween.CssEaseOut;
        static readonly Func<float, float> InOut = Tween.CssEaseInOut;

        static readonly Track AlexY = new Track(
            new[] { 0f, 1.25f, 2.5f, 3.75f, 5f },
            new[] { -8f, 0f, -8f, 0f, -8f },
            InOut, InOut, InOut, In);

        static readonly Track AlexAngle = new Track(
            new[] { 0f, 0.6441f, 1.28825f, 1.93235f, 2.5765f, 5f },
            new[] { 0f, 0.5f, 0f, -0.35f, 0f, 0f },
            InOut, InOut, InOut, InOut);

        static readonly Track BoboY = new Track(
            new[] { 0f, 0.45f, 1.7f, 2.95f, 4.2f, 5f },
            new[] { -5.703f, -8f, 0f, -8f, 0f, -5.703f },
            Out, InOut, InOut, InOut, In);

        static readonly Track SwingY = new Track(
            new[] { 0f, 0.85f, 2.1f, 3.35f, 4.6f, 5f },
            new[] { -1.857f, -8f, 0f, -8f, 0f, -1.857f },
            Out, InOut, InOut, InOut, In);

        static readonly Track SwingAngle = new Track(
            new[] { 0f, 0.6441f, 1.28825f, 1.93235f, 2.5765f, 5f },
            new[] { 0f, 0.6f, 0f, -0.4f, 0f, 0f },
            InOut, InOut, InOut, InOut);

        static readonly Track TableY = new Track(
            new[] { 0f, 0.25f, 1.5f, 2.75f, 4f, 5f },
            new[] { -7.236f, -8f, 0f, -8f, 0f, -7.236f },
            Out, InOut, InOut, InOut, In);

        static readonly Track NotesAlexY = new Track(
            new[] { 0f, 0.64412f, 1.28824f, 1.93238f, 2f },
            new[] { 0f, -5f, 0f, 2.5f, 0f },
            InOut, InOut, InOut, InOut);

        static readonly Track NotesAlexAngle = new Track(
            new[] { 0f, 0.64412f, 1.28824f, 1.93238f, 2f },
            new[] { 0f, 0.5f, 0f, -0.35f, 0f },
            InOut, InOut, InOut, InOut);

        static readonly Track NotesSwingY = new Track(
            new[] { 0f, 0.64412f, 1.28824f, 1.93238f, 2f },
            new[] { 0f, -6f, 0f, 3f, 0f },
            InOut, InOut, InOut, InOut);

        static readonly Track NotesSwingAngle = new Track(
            new[] { 0f, 0.64412f, 1.28824f, 1.93238f, 2f },
            new[] { 0f, 0.6f, 0f, -0.4f, 0f },
            InOut, InOut, InOut, InOut);

        static readonly Track ButtonScale = new Track(
            new[] { 0f, 1.25f, 2.5f },
            new[] { 1f, 1.025f, 1f },
            InOut, InOut);

        static readonly Track SignY = new Track(
            new[] { 0f, 0.9f, 1.18f, 1.6f, 1.76f, 1.86f, 1.96f, 2.5f },
            new[] { 0f, 0f, -36f, -36f, 0f, -4f, 0f, 0f },
            null, Out, null, In, Out, In);

        static readonly Track SignAngle = new Track(
            new[] { 0f, 1.18f, 1.28f, 1.38f, 1.47f, 1.55f, 1.6f, 2.5f },
            new[] { 0f, 0f, -13f, 12f, -9f, 5f, 0f, 0f },
            null, InOut, InOut, InOut, InOut, InOut);

        static readonly Track AdsXScale = new Track(
            new[] { 0f, 1.76f, 1.82f, 1.94f, 2.06f, 2.5f },
            new[] { 1f, 1f, 1.14f, 0.95f, 1f, 1f },
            null, Out, InOut, Tween.Overshoot);

        static readonly Track AdsYScale = new Track(
            new[] { 0f, 1.76f, 1.82f, 1.94f, 2.06f, 2.5f },
            new[] { 1f, 1f, 0.78f, 1.06f, 1f, 1f },
            null, Out, InOut, Tween.Overshoot);

        static readonly Track AdsY = new Track(
            new[] { 0f, 1.76f, 1.82f, 1.94f, 2.06f, 2.5f },
            new[] { 0f, 0f, 5.5f, -1.5f, 0f, 0f },
            null, Out, InOut, InOut);

        internal static (ActorTrack track, float offset) AssignTrack(bool fixedActor, int index, int fixedCount)
        {
            if (fixedActor)
            {
                if (index == 2) return (ActorTrack.Bobo, 0f);
                return (index % 2 == 0 ? ActorTrack.Swing : ActorTrack.Table, Mathf.Max(0, index - 2) * 0.19f);
            }
            int extra = fixedCount >= 3 ? 1 : 0;
            return (index % 2 == 0 ? ActorTrack.Alex : ActorTrack.Bobo, Mathf.Max(0, index - 1 + extra) * 0.19f);
        }

        /// <summary>Returns Unity Y offset and Z rotation for a Figma cast track.</summary>
        public static Vector2 SampleActor(ActorTrack track, float idleTime, float notesTime, float notesBlend)
        {
            float t = Mathf.Repeat(idleTime, IdleDuration);
            var idle = track switch
            {
                ActorTrack.Alex => new Vector2(-AlexY.At(t), -AlexAngle.At(t)),
                ActorTrack.Bobo => new Vector2(-BoboY.At(t), 0f),
                ActorTrack.Swing => new Vector2(-SwingY.At(t), -SwingAngle.At(t)),
                _ => new Vector2(-TableY.At(t), 0f)
            };
            if (notesBlend <= 0f) return idle;
            float n = Mathf.Repeat(notesTime, NotesDuration);
            var open = track switch
            {
                ActorTrack.Alex => new Vector2(-NotesAlexY.At(n), -NotesAlexAngle.At(n)),
                ActorTrack.Swing => new Vector2(-NotesSwingY.At(n), -NotesSwingAngle.At(n)),
                _ => Vector2.zero
            };
            return Vector2.Lerp(idle, open, notesBlend);
        }

        public static float SampleAdsScale(float time) => ButtonScale.At(Mathf.Repeat(time, AdsCycle));

        public static Vector2 SampleSign(float time)
        {
            float t = Mathf.Repeat(time, AdsCycle);
            return new Vector2(-SignY.At(t), -SignAngle.At(t));
        }

        public static Vector3 SampleAdsLabel(float time)
        {
            float t = Mathf.Repeat(time, AdsCycle);
            return new Vector3(AdsXScale.At(t), AdsYScale.At(t), -AdsY.At(t));
        }

        readonly struct Track
        {
            readonly float[] times;
            readonly float[] values;
            readonly Func<float, float>[] eases;

            public Track(float[] times, float[] values, params Func<float, float>[] eases)
            {
                this.times = times;
                this.values = values;
                this.eases = eases;
            }

            public float At(float time) => Tween.Keys(time, times, values, eases);
        }
    }
}
