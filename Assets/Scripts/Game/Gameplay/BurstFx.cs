using System.Collections.Generic;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.Board;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// §8.5.1 pháo giấy sau lưng + 3 lấp lánh v2 của một lượt đặt đúng, dựng từ <see cref="ConfettiBurst"/> (bản sao thuật toán Figma Feel 01).
    /// Mỗi mảnh có 2 bản: back (ActorLayer, ngay dưới actor, bay lên) và front (overlay, rơi xuống trước mặt); đổi bản bằng OPACITY HOLD đúng mốc Figma.
    /// Đơn vị: px Figma = đơn vị local Board; toạ độ mảnh tương đối điểm phun (tâm ngang, 32% chiều cao từ đỉnh actor), Y Figma hướng xuống.
    /// </summary>
    public sealed class BurstFx
    {
        struct Item { public RectTransform rt; public Image img; public MotionLayer l; public float rot0; public bool local, burst; public Vector3 origin; public float unit; }

        readonly List<Item> items = new List<Item>();
        /// <summary>Lệch giờ: giờ Figma của mảnh = giờ timeline actor + shift (lượt 2 Feel 01 phun ở 1.9 nhưng chạy trên timeline Alex 0.9).</summary>
        double shift;
        public float EndTime { get; private set; }
        /// <summary>Vị trí con đầu tiên của FX trong overlay — flash combo chèn dưới lấp lánh/pháo front như thứ tự frame Figma.</summary>
        public int FirstOverlayIndex { get; private set; }

        public static BurstFx Create(ActorView view, BoardView board, RectTransform overlay, int combo, float px)
        {
            var fx = new BurstFx();
            bool big = combo >= 3;
            var cfg = ConfettiBurst.ForCombo(combo);
            fx.shift = cfg.T0 - (big ? PlacementFeel.ComboBurstT0 : PlacementFeel.CorrectBurstT0);
            fx.FirstOverlayIndex = overlay != null ? overlay.childCount : 0;

            // hộp actor lúc nghỉ (trước khi animate): góc 1 = trên-trái, 3 = dưới-phải
            var c = new Vector3[4];
            view.Rect.GetWorldCorners(c);
            float boxW = Vector3.Distance(c[1], c[2]) / px, boxH = Vector3.Distance(c[0], c[1]) / px;
            Vector3 topLeft = c[1];
            Vector3 emitter = topLeft + new Vector3(boxW * 0.5f, -boxH * (float)ConfettiBurst.EmitterFraction, 0f) * px;

            var layer = board.ActorLayer;
            int below = view.transform.parent == layer ? view.transform.GetSiblingIndex() : -1;
            foreach (var p in ConfettiBurst.Generate(cfg, boxW, boxH))
            {
                var sprite = PieceSprite(p, out var sizePx);
                if (layer != null)
                {
                    var back = NewImage(layer, p.Back.Name, sprite);
                    if (below >= 0) back.rectTransform.SetSiblingIndex(below); // ngay dưới actor; mảnh sau nằm trên mảnh trước
                    float unit = px / Mathf.Max(1e-6f, layer.lossyScale.x);
                    back.rectTransform.sizeDelta = sizePx * unit;
                    fx.items.Add(new Item { rt = back.rectTransform, img = back, l = p.Back, rot0 = (float)p.Rot0, local = true, burst = true, origin = layer.InverseTransformPoint(emitter), unit = unit });
                }
                if (overlay != null)
                {
                    var front = NewImage(overlay, p.Front.Name, sprite);
                    front.rectTransform.SetAsLastSibling();
                    front.rectTransform.sizeDelta = sizePx * (px / Mathf.Max(1e-6f, overlay.lossyScale.x));
                    fx.items.Add(new Item { rt = front.rectTransform, img = front, l = p.Front, rot0 = (float)p.Rot0, local = false, burst = true, origin = emitter, unit = px });
                }
                fx.EndTime = Mathf.Max(fx.EndTime, (float)(p.End - fx.shift));
            }

            // 3 lấp lánh v2: neo theo tỉ lệ hộp actor Figma (Alex cho thường, Table cho combo); twinkle là con trực tiếp của frame → overlay
            if (overlay != null)
            {
                var ids = big ? PlacementFeel.ComboTwinkles : PlacementFeel.CorrectTwinkles;
                var at = PlacementFeel.TwinkleAnchors(big, out var box);
                for (int i = 0; i < ids.Length; i++)
                {
                    var l = MotionLibrary.Layer(PlacementFeel.CorrectFrame, ids[i]);
                    if (l == null) continue;
                    float size = PlacementFeel.TwinkleSizes[i];
                    var sprite = TwinkleSprite(size, out var sizePx);
                    var img = NewImage(overlay, "FX - Twinkle v2", sprite);
                    img.rectTransform.SetAsLastSibling();
                    img.rectTransform.SetSiblingIndex(fx.FirstOverlayIndex + i); // dưới pháo front
                    img.rectTransform.sizeDelta = sizePx * (px / Mathf.Max(1e-6f, overlay.lossyScale.x));
                    float u = (at[i].x - box.x) / box.width, v = (at[i].y - box.y) / box.height;
                    var center = topLeft + new Vector3(u * boxW, -v * boxH, 0f) * px;
                    fx.items.Add(new Item { rt = img.rectTransform, img = img, l = l, rot0 = 0f, local = false, origin = center, unit = px, });
                    var op = l.Track("OPACITY");
                    if (op != null && op.Count > 2) fx.EndTime = Mathf.Max(fx.EndTime, (float)op.TimeAt(2));
                }
            }
            fx.Update(-1f);
            return fx;
        }

        static Image NewImage(RectTransform parent, string name, Sprite sprite)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.raycastTarget = false; img.color = new Color(1, 1, 1, 0);
            return img;
        }

        /// <summary>Cập nhật tại giờ Figma <paramref name="t"/> trên timeline actor của tier.</summary>
        public void Update(float t)
        {
            foreach (var it in items)
            {
                if (it.rt == null) continue;
                double tt = it.burst ? t + shift : t;
                float a = (float)it.l.Sample("OPACITY", tt, 0);
                var col = it.img.color; col.a = a; it.img.color = col;
                if (a <= 0f) continue;
                float x = (float)it.l.Sample("TRANSLATION_X", tt, 0), y = (float)it.l.Sample("TRANSLATION_Y", tt, 0);
                var d = new Vector3(x, -y, 0f) * it.unit;
                if (it.local) it.rt.localPosition = it.origin + d; else it.rt.position = it.origin + d;
                float s = (float)it.l.Sample("SCALE_XY", tt, 1);
                it.rt.localScale = new Vector3(s, s, 1f);
                it.rt.localRotation = Quaternion.Euler(0f, 0f, it.rot0 + (float)it.l.Sample("ROTATION", tt, 0));
            }
        }

        public void Destroy()
        {
            foreach (var it in items) if (it.rt != null) Object.Destroy(it.rt.gameObject);
            items.Clear();
        }

        // ------------------------------------------------------------------ Sprite vẽ bằng code (khớp hình Figma)
        const float Density = 4f, Pad = 1f; // texel / px Figma; viền chừa cho khử răng cưa
        static readonly Dictionary<string, (Sprite s, Vector2 size)> cache = new Dictionary<string, (Sprite, Vector2)>();

        /// <summary>Mảnh pháo: chữ nhật bo góc / sao 5 cánh (inner 0.45) / tròn; viền INSIDE, màu nền + viền đúng Figma.</summary>
        static Sprite PieceSprite(BurstPiece p, out Vector2 sizePx)
        {
            string key = $"{p.Shape}|{p.W:F3}|{p.H:F3}|{p.StrokeWeight:F3}|{p.Radius:F3}|{p.Fill[0]:F4},{p.Fill[1]:F4},{p.Fill[2]:F4}|{p.Stroke[0]:F4},{p.Stroke[1]:F4},{p.Stroke[2]:F4}";
            if (cache.TryGetValue(key, out var hit)) { sizePx = hit.size; return hit.s; }
            float w = (float)p.W, h = (float)p.H, sw = (float)p.StrokeWeight, r = (float)p.Radius;
            int tw = Mathf.CeilToInt((w + 2 * Pad) * Density), th = Mathf.CeilToInt((h + 2 * Pad) * Density);
            sizePx = new Vector2(tw / Density, th / Density);
            Color fill = new Color((float)p.Fill[0], (float)p.Fill[1], (float)p.Fill[2]);
            Color stroke = new Color((float)p.Stroke[0], (float)p.Stroke[1], (float)p.Stroke[2]);
            var star = p.Shape == BurstShape.Star ? StarPoly(ConfettiBurst.StarPoints, (float)ConfettiBurst.StarInner, w / 2, h / 2) : null;
            var px = new Color[tw * th];
            float aa = 1f / Density;
            for (int j = 0; j < th; j++)
                for (int i = 0; i < tw; i++)
                {
                    float x = (i + 0.5f) / Density - sizePx.x / 2, y = (j + 0.5f) / Density - sizePx.y / 2;
                    float d = p.Shape == BurstShape.Rect ? RoundRect(x, y, w / 2, h / 2, r)
                            : p.Shape == BurstShape.Star ? Poly(star, x, y)
                            : Ellipse(x, y, w / 2, h / 2);
                    float a = Mathf.Clamp01(0.5f - d / aa), inner = Mathf.Clamp01(0.5f - (d + sw) / aa);
                    Color c = a > 0f ? (fill * inner + stroke * (a - inner)) / a : fill;
                    c.a = a;
                    px[j * tw + i] = c;
                }
            var sprite = Bake(px, tw, th);
            cache[key] = (sprite, sizePx);
            return sprite;
        }

        /// <summary>Lấp lánh v2 (Figma 623:110…): sao 4 cánh inner 0.28 #FFDB52; DROP_SHADOW trắng a.95 r10 spread 2 + vàng nhạt (1,.93,.6) a.8 r22, offset 0.
        /// Blur Figma = Gaussian σ = r/2. Quầng nằm trong texture nên scale/xoay cùng hình như Figma.</summary>
        static Sprite TwinkleSprite(float size, out Vector2 sizePx)
        {
            string key = $"twinkle|{size:F1}";
            if (cache.TryGetValue(key, out var hit)) { sizePx = hit.size; return hit.s; }
            const float D = 2f, pad = 36f;
            int n = Mathf.CeilToInt((size + 2 * pad) * D);
            sizePx = new Vector2(n / D, n / D);
            var poly = StarPoly(4, 0.28f, size / 2, size / 2);
            var shape = new float[n * n]; var white = new float[n * n];
            float aa = 1f / D;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) / D - sizePx.x / 2, y = (j + 0.5f) / D - sizePx.y / 2;
                    float d = Poly(poly, x, y);
                    shape[j * n + i] = Mathf.Clamp01(0.5f - d / aa);
                    white[j * n + i] = Mathf.Clamp01(0.5f - (d - 2f) / aa);
                }
            var yellow = Blur((float[])shape.Clone(), n, 11f * D);
            white = Blur(white, n, 5f * D);
            var fill = new Color(1f, 0.86f, 0.32f); var cw = Color.white; var cy = new Color(1f, 0.93f, 0.6f);
            var px = new Color[n * n];
            for (int k = 0; k < px.Length; k++)
            {
                // dưới → trên: bóng vàng r22, bóng trắng r10, hình sao
                Color c = Over(new Color(cy.r, cy.g, cy.b, 0.8f * yellow[k]), new Color(0, 0, 0, 0));
                c = Over(new Color(cw.r, cw.g, cw.b, 0.95f * white[k]), c);
                c = Over(new Color(fill.r, fill.g, fill.b, shape[k]), c);
                px[k] = c;
            }
            var sprite = Bake(px, n, n);
            cache[key] = (sprite, sizePx);
            return sprite;
        }

        /// <summary>Sao lấp lánh lúc xu vào ô (Figma 695:1120): sao 4 cánh #FFDB52, bóng trắng .95 r8 spread 1.</summary>
        public static Sprite SparkleSprite(float size, out Vector2 sizePx)
        {
            string key = $"sparkle|{size:F1}";
            if (cache.TryGetValue(key, out var hit)) { sizePx = hit.size; return hit.s; }
            const float D = 3f, pad = 14f;
            int n = Mathf.CeilToInt((size + 2 * pad) * D);
            sizePx = new Vector2(n / D, n / D);
            var poly = StarPoly(4, 0.28f, size / 2, size / 2);
            var shape = new float[n * n]; var white = new float[n * n];
            float aa = 1f / D;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) / D - sizePx.x / 2, y = (j + 0.5f) / D - sizePx.y / 2;
                    float d = Poly(poly, x, y);
                    shape[j * n + i] = Mathf.Clamp01(0.5f - d / aa);
                    white[j * n + i] = Mathf.Clamp01(0.5f - (d - 1f) / aa);
                }
            white = Blur(white, n, 4f * D);
            var fill = new Color(1f, 0.86f, 0.32f);
            var px = new Color[n * n];
            for (int k = 0; k < px.Length; k++)
                px[k] = Over(new Color(fill.r, fill.g, fill.b, shape[k]), new Color(1f, 1f, 1f, 0.95f * white[k]));
            var sprite = Bake(px, n, n);
            cache[key] = (sprite, sizePx);
            return sprite;
        }

        /// <summary>Vẽ sẵn sprite lấp lánh (blur ~275 ms) và mảnh pháo của cả 3 đợt (~55 ms; kích thước/màu không phụ thuộc actor)
        /// lúc vào game, để lượt đặt đúng/combo đầu tiên không giật.</summary>
        public static void Prewarm()
        {
            foreach (var s in PlacementFeel.TwinkleSizes) TwinkleSprite(s, out _);
            foreach (var s in new[] { 34f, 24f, 20f }) SparkleSprite(s, out _);
            foreach (var cfg in new[] { ConfettiBurst.Normal1, ConfettiBurst.Normal2, ConfettiBurst.Combo })
                foreach (var p in ConfettiBurst.Generate(cfg, 150, 235)) PieceSprite(p, out _);
        }

        static Color Over(Color src, Color dst)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0f) return new Color(0, 0, 0, 0);
            Color c = (src * src.a + dst * dst.a * (1f - src.a)) / a;
            c.a = a;
            return c;
        }

        static float[] Blur(float[] m, int n, float sigma)
        {
            int r = Mathf.CeilToInt(sigma * 3f);
            var k = new float[2 * r + 1]; float sum = 0f;
            for (int i = -r; i <= r; i++) { k[i + r] = Mathf.Exp(-i * i / (2f * sigma * sigma)); sum += k[i + r]; }
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            var tmp = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0f;
                    for (int i = -r; i <= r; i++) { int xx = x + i; if (xx >= 0 && xx < n) v += m[y * n + xx] * k[i + r]; }
                    tmp[y * n + x] = v;
                }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0f;
                    for (int i = -r; i <= r; i++) { int yy = y + i; if (yy >= 0 && yy < n) v += tmp[yy * n + x] * k[i + r]; }
                    m[y * n + x] = v;
                }
            return m;
        }

        static Sprite Bake(Color[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "FX - Burst" };
            tex.SetPixels(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static float RoundRect(float x, float y, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(x) - (hx - r), qy = Mathf.Abs(y) - (hy - r);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float Ellipse(float x, float y, float a, float b)
        {
            float k = new Vector2(x / a, y / b).magnitude;
            return (k - 1f) * Mathf.Min(a, b);
        }

        /// <summary>Sao Figma: đỉnh đầu hướng lên, bán kính trong = inner × bán kính ngoài, nội tiếp hộp w×h.</summary>
        static Vector2[] StarPoly(int points, float inner, float ax, float ay)
        {
            var v = new Vector2[points * 2];
            for (int k = 0; k < v.Length; k++)
            {
                float ang = Mathf.PI / 2f - k * Mathf.PI / points, rr = (k % 2 == 0) ? 1f : inner;
                v[k] = new Vector2(Mathf.Cos(ang) * ax * rr, Mathf.Sin(ang) * ay * rr);
            }
            return v;
        }

        /// <summary>Khoảng cách có dấu tới đa giác (âm = bên trong).</summary>
        static float Poly(Vector2[] v, float x, float y)
        {
            var p = new Vector2(x, y);
            float d = Vector2.Dot(p - v[0], p - v[0]), s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i], w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }
    }
}
