using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>Tạo phần tử UI theo toạ độ Figma: (x, y) là góc trên-trái so với góc trên-trái của parent, y hướng xuống.</summary>
    public static class Ui
    {
        public static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Place(rt, x, y, w, h);
            return rt;
        }

        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rt = Rect(name, parent, 0, 0, 0, 0);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static RoundedBox Box(string name, Transform parent, float x, float y, float w, float h,
            Color fill, float radius, float border = 0f, float shadow = 0f, float shadowAlpha = 0.16f)
        {
            var rt = Rect(name, parent, x, y, w, h);
            var b = rt.gameObject.AddComponent<RoundedBox>();
            b.Set(fill, radius, border, shadow, shadowAlpha);
            b.raycastTarget = false;
            return b;
        }

        public static Image Img(string name, Transform parent, float x, float y, Sprite sprite, float w = -1, float h = -1)
        {
            var size = sprite != null ? sprite.rect.size : new Vector2(10, 10);
            var rt = Rect(name, parent, x, y, w < 0 ? size.x : w, h < 0 ? size.y : h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.preserveAspect = false;
            return img;
        }

        /// <summary>Chữ theo hộp Figma (left, top, width). center=true: x là tâm (Figma -translate-x-1/2).</summary>
        public static TextMeshProUGUI Text(string name, Transform parent, string text, float x, float top, float w,
            TMP_FontAsset font, float size, Color color, float strokePx = 0f, float leading = 1.05f,
            bool center = false, float h = -1f)
        {
            float off = font != null ? TextStyles.TopOffset(font, size, leading) : 0f;
            if (h < 0) h = size * leading;
            var rt = Rect(name, parent, center ? x - w * 0.5f : x, top + off, w, h - off);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) TextStyles.Apply(t, font, size, color, strokePx, leading);
            t.alignment = center ? TextAlignmentOptions.Top : TextAlignmentOptions.TopLeft;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.text = text;
            return t;
        }

        /// <summary>Số dư Gold ở HUD tự co trong vùng chữ bên phải biểu tượng xu.</summary>
        public static TextMeshProUGUI CoinBalance(Transform parent, string value, float leading = 1f)
        {
            const float designSize = 60f;
            var rect = CenterRect("Coins", parent, 227.65f, 190f, 130f, 80f);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            TextStyles.Apply(label, TextStyles.Bold, designSize, Palette.Ink, leading: leading);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Truncate;
            label.fontSizeMin = 10f;
            label.fontSizeMax = designSize;
            label.enableAutoSizing = true;
            label.text = value;
            return label;
        }

        /// <summary>Phần tử pivot ở giữa, đặt theo TÂM (cx, cy) kiểu Figma — xoay quanh tâm.</summary>
        public static RectTransform CenterRect(string name, Transform parent, float cx, float cy, float w, float h, float rotationZ = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            rt.sizeDelta = new Vector2(w, h);
            rt.localRotation = Quaternion.Euler(0, 0, rotationZ);
            return rt;
        }

        /// <summary>Ảnh đặt theo tâm (Figma tính theo tâm khi có xoay).</summary>
        public static Image ImgCentered(string name, Transform parent, float cx, float cy, Sprite sprite, float w = -1, float h = -1)
        {
            var size = sprite != null ? sprite.rect.size : new Vector2(10, 10);
            var rt = CenterRect(name, parent, cx, cy, w < 0 ? size.x : w, h < 0 ? size.y : h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.raycastTarget = false;
            return img;
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> generated = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>Nền chuyển màu dọc (Loading: #3A2150 → #6B2F6E).</summary>
        public static Sprite VerticalGradient(Color top, Color bottom)
        {
            string key = $"g{ColorUtility.ToHtmlStringRGBA(top)}{ColorUtility.ToHtmlStringRGBA(bottom)}";
            if (generated.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(2, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = key };
            for (int y = 0; y < 256; y++)
            {
                var c = Color.Lerp(bottom, top, y / 255f);
                tex.SetPixel(0, y, c); tex.SetPixel(1, y, c);
            }
            tex.Apply(false, true);
            return generated[key] = Sprite.Create(tex, new Rect(0, 0, 2, 256), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Sprite trắng bo góc dùng làm mặt nạ cho component Mask (ảnh bị cắt theo góc bo).</summary>
        public static Sprite RoundedMask(int w, int h, float radius)
        {
            string key = $"m{w}x{h}r{radius}";
            if (generated.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = key };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(radius - (x + 0.5f), (x + 0.5f) - (w - radius), 0f);
                    float dy = Mathf.Max(radius - (y + 0.5f), (y + 0.5f) - (h - radius), 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;      // <0 trong bo góc
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return generated[key] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Nút bấm. Mặc định có hiệu ứng bấm "juice" (ButtonPressJuice, y hệt Figma): <paramref name="visuals"/> là phần nhìn thấy
        /// của nút khi hit-rect tách khỏi hình (mặc định chính go). Hit-rect trong suốt không có con → không có hiệu ứng.
        /// <paramref name="juice"/>=false cho vùng bắt chạm/overlay không phải nút nhìn thấy; <paramref name="dim"/>=false cho nút không có nền để tối đi.
        /// </summary>
        public static Button MakeButton(GameObject go, System.Action onClick, bool tapSound = true,
            RectTransform[] visuals = null, bool juice = true, bool dim = true, System.Func<bool> tapWhen = null)
        {
            var g = go.GetComponent<Graphic>();
            if (g == null) { var img = go.AddComponent<Image>(); img.color = new Color(1, 1, 1, 0); g = img; }
            g.raycastTarget = true;
            var b = go.GetComponent<Button>() ?? go.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() =>
            {
                if (tapSound && (tapWhen == null || tapWhen())) DramaPuzzle.Game.Audio.AudioManager.Play(DramaPuzzle.Game.Audio.Sfx.Tap);
                if (onClick == null) return;
                // chờ hiệu ứng bấm chạy qua đoạn nhún rồi mới thực thi (popup đóng/chuyển màn không cắt mất hiệu ứng)
                var j = go != null ? go.GetComponent<ButtonPressJuice>() : null;
                if (j != null && j.TryDefer(onClick)) return;
                onClick.Invoke();
            });
            if (juice) ButtonPressJuice.Attach(go, visuals, dim);   // hit-rect trống không con: tự bỏ qua lúc bấm
            return b;
        }
    }
}
