using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>
    /// Kiểu chữ Figma → TMP. Viền chữ Figma (stroke OUTSIDE, CSS xuất ra 8 text-shadow) = Outline TMP độ dày s
    /// + FaceDilate s/2 để mép trong của viền trùng mép chữ gốc (thiết kế §4.4). RATIOS_OFF để số px chính xác.
    /// Font asset cần padding đủ lớn (Fredoka 600/700: padding 20 → viền tới ~11% cỡ chữ).
    /// </summary>
    public static class TextStyles
    {
        static TMP_FontAsset bold, semi;
        static readonly Dictionary<(TMP_FontAsset, int, int), Material> cache = new Dictionary<(TMP_FontAsset, int, int), Material>();

        public static TMP_FontAsset Bold => bold != null ? bold : bold = Resources.Load<FontRegistry>("FontRegistry")?.bold;
        static TMP_FontAsset nBold;
        public static TMP_FontAsset NunitoBold => nBold != null ? nBold : nBold = Resources.Load<FontRegistry>("FontRegistry")?.nunitoBold;
        public static TMP_FontAsset SemiBold => semi != null ? semi : semi = Resources.Load<FontRegistry>("FontRegistry")?.semiBold;

        /// <summary>Tạo/áp kiểu chữ: font, cỡ, màu, viền ngoài (px theo Figma, 0 = không viền), leading Figma.</summary>
        public static TextMeshProUGUI Apply(TextMeshProUGUI t, TMP_FontAsset font, float size, Color color, float strokePx = 0f, float leading = 1.05f)
        {
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.enableAutoSizing = false;
            t.richText = true;
            t.raycastTarget = false;
            t.extraPadding = strokePx > 0f;
            t.lineSpacing = LineSpacingFor(font, leading);
            t.fontSharedMaterial = font.material;
            if (strokePx > 0f) OutlinedText.Attach(t, strokePx, Palette.Ink);
            return t;
        }

        /// <summary>Độ lệch từ đỉnh hộp chữ Figma tới đỉnh hộp TMP (căn nửa leading như CSS).</summary>
        public static float TopOffset(TMP_FontAsset font, float size, float leading)
        {
            var fi = font.faceInfo;
            float content = (fi.ascentLine - fi.descentLine) / fi.pointSize;
            return (leading - content) * 0.5f * size;
        }

        static float LineSpacingFor(TMP_FontAsset font, float leading)
        {
            var fi = font.faceInfo;
            float native = fi.lineHeight / fi.pointSize;      // em
            return (leading - native) * 100f;                  // TMP: đơn vị 1/100 em
        }

        /// <summary>Mặt chữ nở ra đúng strokePx (dùng cho lớp viền phía sau — OutlinedText).</summary>
        public static Material Dilated(TMP_FontAsset font, float size, float strokePx)
        {
            var key = (font, Mathf.RoundToInt(size * 10), -Mathf.RoundToInt(strokePx * 100));
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(font.material) { name = $"{font.name} dilate{strokePx:0.##}@{size:0.#}" };
            float gs = m.GetFloat(ShaderUtilities.ID_GradientScale);
            float k = gs * size / font.faceInfo.pointSize;     // px màn hình cho 1 đơn vị dilate (mép dịch k/2 mỗi đơn vị)
            m.EnableKeyword(ShaderUtilities.Keyword_Ratios);   // RATIOS_OFF
            m.SetFloat(ShaderUtilities.ID_ScaleRatio_A, 1f);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, Mathf.Clamp(2f * strokePx / k, 0f, 1f));
            cache[key] = m;
            return m;
        }

        public static Material Outlined(TMP_FontAsset font, float size, float strokePx)
        {
            var key = (font, Mathf.RoundToInt(size * 10), Mathf.RoundToInt(strokePx * 100));
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(font.material) { name = $"{font.name} s{strokePx:0.##}@{size:0.#}" };
            float gs = m.GetFloat(ShaderUtilities.ID_GradientScale);
            float k = gs * size / font.faceInfo.pointSize;     // px màn hình cho 1 đơn vị outline
            float w = Mathf.Clamp01(strokePx / k);
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            m.EnableKeyword(ShaderUtilities.Keyword_Ratios);   // RATIOS_OFF
            m.SetFloat(ShaderUtilities.ID_ScaleRatio_A, 1f);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, w);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, w);
            m.SetColor(ShaderUtilities.ID_OutlineColor, Palette.Ink);
            m.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0f);
            cache[key] = m;
            return m;
        }
    }
}
