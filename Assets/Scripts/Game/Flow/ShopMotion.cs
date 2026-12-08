using System;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>Keyframes of the five-second Shop loop in shop_motion_table.md.</summary>
    public static class ShopMotion
    {
        public const float Duration = 5f;

        static readonly Func<float, float> In = Tween.CssEaseIn;
        static readonly Func<float, float> Out = Tween.CssEaseOut;
        static readonly Func<float, float> InOut = Tween.CssEaseInOut;
        static readonly Func<float, float> Hold = t => t >= 1f ? 1f : 0f;

        static readonly float[] BoxTime = { 0f, 1.92f, 2f, 2.18f, 2.36f, 2.6f, 5f };
        static readonly float[] BoxScaleX = { 1f, 1f, 1.06f, 0.96f, 1.06f, 1f, 1f };
        static readonly float[] BoxScaleY = { 1f, 1f, 0.94f, 1.05f, 0.94f, 1f, 1f };
        static readonly Func<float, float>[] BoxEase = { null, Out, Out, In, Tween.Overshoot };
        static readonly float[] JumpTime = { 0f, 2f, 2.18f, 2.36f, 5f };
        static readonly float[] JumpY = { 0f, 0f, 22f, 0f, 0f };
        static readonly Func<float, float>[] JumpEase = { null, Out, In };

        static readonly float[] BuyTime = { 0f, 0.4f, 0.52f, 0.64f, 0.76f, 0.95f, 2.5f };
        static readonly float[] BuyScale = { 1f, 1f, 1.07f, 1f, 1.045f, 1f, 1f };
        static readonly Func<float, float>[] BuyEase = { null, Out, InOut, Out, InOut };
        static readonly float[] ShineTime = { 0f, 1.1f, 1.6f, 3.6f, 4.1f, 5f };
        static readonly float[] ShineX = { 0f, 0f, 788f, 0f, 788f, 788f };
        static readonly Func<float, float>[] ShineEase = { null, InOut, Hold, InOut };

        static readonly float[] TagTime = { 0f, 0.08f, 0.18f, 0.28f, 0.38f, 0.5f };
        static readonly float[] TagAngle = { 0f, 8f, -7f, 5f, -3f, 0f };
        static readonly Func<float, float>[] TagEase = { Out, InOut, InOut, InOut, InOut };
        static readonly float[] TagScaleTime = { 0f, 0.1f, 0.5f };
        static readonly float[] TagScale = { 1f, 1.1f, 1f };
        static readonly Func<float, float>[] TagScaleEase = { Out, InOut };

        public static float RaysAngle(float time) => -20f * Mathf.Clamp01(time / Duration);

        /// <summary>Returns local Y offset and X/Y scale.</summary>
        public static Vector3 WelcomeBox(float time) => new Vector3(
            Tween.Keys(time, JumpTime, JumpY, JumpEase),
            Tween.Keys(time, BoxTime, BoxScaleX, BoxEase),
            Tween.Keys(time, BoxTime, BoxScaleY, BoxEase));

        public static float BuyButtonScale(float time) => Tween.Keys(Mathf.Repeat(time, 2.5f), BuyTime, BuyScale, BuyEase);
        public static float ShineOffset(float time) => Tween.Keys(time, ShineTime, ShineX, ShineEase);

        public static Vector2 Discount(float time) => Wobble(time, 1.4f);
        public static Vector2 Popular(float time) => Wobble(time, 1.75f);
        public static Vector2 BestValue(float time) => Wobble(time, 1.95f);

        // Vector is local Z rotation and uniform scale. Each tag has a distinct start time.
        static Vector2 Wobble(float time, float start)
        {
            float relative = Mathf.Repeat(time, 2.5f) - start;
            return new Vector2(Tween.Keys(relative, TagTime, TagAngle, TagEase),
                Tween.Keys(relative, TagScaleTime, TagScale, TagScaleEase));
        }
    }
}
