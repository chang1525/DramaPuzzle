using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// Main Reveal (GDD §2.3, Figma "06c · MOTION · Main Reveal" 564:487): khung Notes giãn thành khung reveal,
    /// tag đổi thành "PLOT TWIST!", câu reveal bay vào từng chữ (tên nhân vật là chip hồng), rồi hiện
    /// "TAP TO CONTINUE" và chờ người chơi bấm. Bấm trước khi hiện xong không có tác dụng.
    /// Số liệu timeline lấy từ motion_spec (frame 564:487), toạ độ theo Figma 1080×2340.
    /// </summary>
    public sealed class MainRevealView : MonoBehaviour
    {
        public const string Frame = "564:487";
        const float PanelX = 24f, PanelY = 1720f, PanelW = 1032f, PanelH = 616f;
        const float TextCenterY = 1979f;          // tâm khối chữ 2 dòng trong Figma (1896 → 2062)
        const float MaxLineW = 912f, MaxLines = 4;
        const float FontSize = 56f, Leading = 1.214f, ChipH = 74f, ChipPad = 18f, LinePitch = 92f, Gap = 16f, WordDrop = 8f;
        const float TokenStart = 0.85f, TokenStagger = 0.035f, TokenSpan = 0.485f, TapAt = 1.65f;

        // Độ lệch bay vào (dx, dy, xoay) của 10 token trong Figma (565:61…72), dùng xoay vòng.
        static readonly Vector3[] Fly =
        {
            new Vector3(-60, 90, -12), new Vector3(13, 131, 1), new Vector3(-34, 112, -10), new Vector3(39, 93, 3), new Vector3(-8, 134, -8),
            new Vector3(-55, 115, 5), new Vector3(18, 96, -6), new Vector3(-29, 137, 7), new Vector3(44, 118, -4), new Vector3(-3, 99, 9),
        };

        static readonly Color ChipFill = Palette.Hex(0xFFE5F0);
        static readonly Color TapFill = Palette.Hex(0xCCB8F7);

        RectTransform root, panel, plotTag, tokenLayer, tapButton, tapVisual;
        RectTransform notesPanel, notesTag;
        CanvasGroup notesGroup, tapGroup;
        CanvasGroup[] fadeGroups;
        Transform notesTagParent; int notesTagIndex; Vector2 notesTagPos; Vector2 notesTagPivot;
        Vector2 notesPanelPos, notesPanelPivot;
        readonly List<Token> tokens = new List<Token>();
        bool tapReady;
        Action onContinue;

        struct Token { public RectTransform rt; public CanvasGroup g; public Vector2 rest; public Vector3 fly; public float start, peak; }

        public bool IsPlaying { get; private set; }

        public static MainRevealView Build(RectTransform parent, RectTransform notesPanel, RectTransform notesTag, params RectTransform[] fadeOut)
        {
            var rt = Ui.Stretch("Main Reveal · Comic", parent);
            var v = rt.gameObject.AddComponent<MainRevealView>();
            v.root = rt;
            v.notesPanel = notesPanel;
            v.notesTag = notesTag;
            v.fadeGroups = new CanvasGroup[fadeOut.Length];
            for (int i = 0; i < fadeOut.Length; i++) v.fadeGroups[i] = Group(fadeOut[i].gameObject);
            v.notesGroup = Group(notesPanel.gameObject);

            // Reveal Panel 568:10 (trắng, viền ink 5, bo 44)
            var p = Ui.Box("Reveal Panel", rt, PanelX, PanelY, PanelW, PanelH, Palette.White, 44f, 5f);
            v.panel = Tween.CenterPivot(p.rectTransform);

            // Tag - Plot Twist 568:11 (lavender, chữ trắng viền ink)
            var tag = Ui.Box("Tag - Plot Twist", rt, 44, 1670, 425, 92, Palette.Lavender, 200f, 5f, 9f, 0.16f);
            var tt = Ui.Text("Title", tag.transform, "PLOT TWIST!", 212.5f, 15, 425, TextStyles.Bold, 55, Palette.White, 3.5f, 1.05f, center: true);
            tt.textWrappingMode = TextWrappingModes.NoWrap;
            v.plotTag = Tween.CenterPivot(tag.rectTransform);

            v.tokenLayer = Ui.Stretch("Reveal Words", rt);

            // Tap to continue 565:84: pill #CCB8F7 viền 5, bóng đổ 0 8.5 ink 30 %, chữ 30.6 tracking 0.04em, tam giác chỉ phải
            var tap = Ui.Rect("Tap to continue", rt, 347.05f, 2194f, 385.9f, 73.1f);
            v.tapVisual = Tween.CenterPivot(Ui.Rect("Visual", tap, 0, 0, 385.9f, 73.1f));
            Ui.Box("Shadow", v.tapVisual, 0, 8.5f, 385.9f, 73.1f, Palette.WithAlpha(Palette.Ink, 0.3f), 36.55f);
            Ui.Box("Rectangle", v.tapVisual, 0, 0, 385.9f, 73.1f, TapFill, 36.55f, 5f);
            var label = Ui.Text("Label", v.tapVisual, "TAP TO CONTINUE", 37.4f, 17.85f, 300, TextStyles.Bold, 30.6f, Palette.Ink, 0f, 1.214f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.characterSpacing = 4f;
            var tri = Ui.ImgCentered("Polygon", v.tapVisual, 329.8f + 12.75f, 23.8f + 12.75f, Triangle(), 25.5f, 25.5f);
            tri.color = Palette.Ink;
            v.tapButton = tap;
            v.tapGroup = Group(tap.gameObject);

            // Bắt chạm cả màn khi đã hiện TAP TO CONTINUE
            var catcher = Ui.Stretch("Tap Catcher", rt);
            Ui.MakeButton(catcher.gameObject, v.OnTap, true, null, false, false, () => v.tapReady);

            v.HideImmediate();
            return v;
        }

        static CanvasGroup Group(GameObject go) => go.TryGetComponent(out CanvasGroup g) ? g : go.AddComponent<CanvasGroup>();

        /// <summary>Trả mọi thứ về trạng thái gameplay bình thường (lượt mới / huỷ giữa chừng).</summary>
        public void HideImmediate()
        {
            StopAllCoroutines();
            IsPlaying = false; tapReady = false; onContinue = null;
            ClearTokens();
            if (notesTagParent != null && notesTag != null)
            {
                notesTag.SetParent(notesTagParent, false);
                notesTag.SetSiblingIndex(notesTagIndex);
                notesTag.pivot = notesTagPivot; notesTag.anchoredPosition = notesTagPos;
                notesTag.localScale = Vector3.one;
                notesTag.gameObject.SetActive(true);
                notesTagParent = null;
            }
            if (notesPanelPivot != default)
            {
                notesPanel.pivot = notesPanelPivot; notesPanel.anchoredPosition = notesPanelPos;
                notesPanelPivot = default;
            }
            if (notesPanel != null) notesPanel.localScale = Vector3.one;
            if (notesGroup != null) { notesGroup.alpha = 1f; notesGroup.blocksRaycasts = true; }
            if (fadeGroups != null) foreach (var g in fadeGroups) if (g != null) { g.alpha = 1f; g.blocksRaycasts = true; }
            if (root != null) root.gameObject.SetActive(false);
        }

        /// <summary>Hiện Main Reveal với câu reveal gốc (có token {M01}) và bảng tên; gọi <paramref name="continued"/> khi người chơi bấm.</summary>
        public void Show(string revealText, IReadOnlyDictionary<string, string> names, Action continued)
        {
            HideImmediate();
            IsPlaying = true;
            onContinue = continued;
            root.gameObject.SetActive(true);
            StartCoroutine(Run(revealText, names));
        }

        IEnumerator Run(string revealText, IReadOnlyDictionary<string, string> names)
        {
            root.SetAsLastSibling();
            int dragIndex = root.parent.Find("Drag Layer")?.GetSiblingIndex() ?? -1;
            if (dragIndex >= 0) root.SetSiblingIndex(dragIndex);

            // Tag Notes vào trong nhóm reveal (vẽ trên panel như Figma)
            notesTagParent = notesTag.parent; notesTagIndex = notesTag.GetSiblingIndex();
            notesTagPivot = notesTag.pivot; notesTagPos = notesTag.anchoredPosition;
            notesTag.SetParent(root, false);
            notesTag.SetSiblingIndex(panel.GetSiblingIndex() + 1);
            Tween.CenterPivot(notesTag);
            var tagRest = notesTag.anchoredPosition;

            notesPanelPivot = notesPanel.pivot; notesPanelPos = notesPanel.anchoredPosition;
            Tween.CenterPivot(notesPanel);
            notesGroup.blocksRaycasts = false;
            foreach (var g in fadeGroups) g.blocksRaycasts = false;

            float tokensEnd = BuildTokens(revealText, names);
            float tapAt = Mathf.Max(TapAt, tokensEnd + 0.165f);
            var panelRest = panel.anchoredPosition;
            var tapRest = tapVisual.anchoredPosition;

            var L = MotionLibrary.Layer(Frame, "568:10");
            var tagL = MotionLibrary.Layer(Frame, "564:911");
            var ptL = MotionLibrary.Layer(Frame, "568:11");
            var tapL = MotionLibrary.Layer(Frame, "565:84");
            var noteL = MotionLibrary.Layer(Frame, "564:877");
            var btnL = MotionLibrary.Layer(Frame, "564:928");

            float t = 0f;
            while (true)
            {
                // Notes cũ mờ + co (564:877…910), nút Help/ADS mờ (564:928/946/962)
                notesGroup.alpha = (float)S(noteL, "OPACITY", t, Lerp01(t, 0.05f, 0.23f, 1f, 0f));
                float ns = (float)S(noteL, "SCALE_X", t, 1f);
                notesPanel.localScale = new Vector3(ns, ns, 1f);
                float ba = (float)S(btnL, "OPACITY", t, Lerp01(t, 0.1f, 0.3f, 1f, 0f));
                foreach (var g in fadeGroups) g.alpha = ba;

                // Panel giãn: scaleY 0.789 → 1.025 → 1, dịch 65 → -3 → 0
                panel.localScale = new Vector3(1f, (float)S(L, "SCALE_Y", t, 1f), 1f);
                panel.anchoredPosition = panelRest + Vector2.down * (float)S(L, "TRANSLATION_Y", t, 0f);

                // Tag Notes bay lên 130 rồi gập ngang; PLOT TWIST! bật ra, lắc
                notesTag.anchoredPosition = tagRest + Vector2.down * (float)S(tagL, "TRANSLATION_Y", t, 0f);
                notesTag.localScale = new Vector3((float)S(tagL, "SCALE_X", t, 1f), 1f, 1f);
                notesTag.gameObject.SetActive(S(tagL, "OPACITY", t, 1f) > 0.5);
                plotTag.gameObject.SetActive(S(ptL, "OPACITY", t, 1f) > 0.5);
                plotTag.localScale = new Vector3((float)S(ptL, "SCALE_X", t, 1f), (float)S(ptL, "SCALE_Y", t, 1f), 1f);
                plotTag.localRotation = Quaternion.Euler(0, 0, -(float)S(ptL, "ROTATION", t, 0f));

                foreach (var k in tokens) ApplyToken(k, t);

                // TAP TO CONTINUE: bật ra rồi nhún −8 px mỗi 0.5 s (lặp mãi)
                float tt = t - tapAt + TapAt;
                tapGroup.alpha = (float)S(tapL, "OPACITY", Mathf.Min(tt, 1.8f), tt >= TapAt ? 1f : 0f);
                float ts = (float)S(tapL, "SCALE_X", Mathf.Min(tt, 1.9f), 1f);
                tapVisual.localScale = new Vector3(ts, ts, 1f);
                float bobT = tt < 2.45f ? tt : 2.45f + Mathf.Repeat(tt - 2.45f, 1f);
                tapVisual.anchoredPosition = tapRest + Vector2.down * (float)S(tapL, "TRANSLATION_Y", bobT, 0f);
                if (!tapReady && tt >= 1.8f) tapReady = true;

                yield return null;
                t += Time.unscaledDeltaTime;
            }
        }

        void OnTap()
        {
            if (!tapReady || !IsPlaying) return;
            tapReady = false;
            var cb = onContinue; onContinue = null;
            cb?.Invoke();
        }

        static double S(MotionLayer l, string field, float t, float fallback) => l != null ? l.Sample(field, t, fallback) : fallback;
        static float Lerp01(float t, float a, float b, float from, float to) => Mathf.Lerp(from, to, Mathf.InverseLerp(a, b, t));

        // ------------------------------------------------------------------ chữ reveal
        static readonly Regex TokenRx = new Regex(@"\{([^{}]+)\}");

        float BuildTokens(string text, IReadOnlyDictionary<string, string> names)
        {
            ClearTokens();
            var items = Split(text ?? "", names);
            if (items.Count == 0) return TokenStart;

            float scale = 1f;
            List<List<(string text, bool chip, bool glue)>> lines = null;
            for (; scale >= 0.55f; scale -= 0.05f)
            {
                lines = Wrap(items, scale);
                if (lines.Count <= MaxLines) break;
            }
            scale = Mathf.Max(scale, 0.55f);

            float pitch = LinePitch * scale, chipH = ChipH * scale;
            float blockH = (lines.Count - 1) * pitch + chipH;
            float top = TextCenterY - blockH * 0.5f;
            int idx = 0;
            for (int li = 0; li < lines.Count; li++)
            {
                var line = lines[li];
                float w = LineWidth(line, scale);
                float x = 540f - w * 0.5f;
                float y = top + li * pitch;
                for (int i = 0; i < line.Count; i++)
                {
                    var it = line[i];
                    if (i > 0) x += it.glue ? 2f * scale : Gap * scale;
                    float iw = ItemWidth(it, scale);
                    var rt = it.chip ? MakeChip(it.text, x, y, iw, scale) : MakeWord(it.text, x, y + WordDrop * scale, iw, scale);
                    var g = Group(rt.gameObject);
                    g.alpha = 0f;
                    float start = TokenStart + TokenStagger * idx;
                    tokens.Add(new Token { rt = rt, g = g, rest = rt.anchoredPosition, fly = Fly[idx % Fly.Length], start = start, peak = it.chip ? 1.12f : 1.04f });
                    x += iw;
                    idx++;
                }
            }
            return TokenStart + TokenStagger * (idx - 1) + TokenSpan;
        }

        static List<(string text, bool chip, bool glue)> Split(string text, IReadOnlyDictionary<string, string> names)
        {
            var list = new List<(string, bool, bool)>();
            int pos = 0;
            bool afterChip = false;
            foreach (Match m in TokenRx.Matches(text))
            {
                AddWords(list, text.Substring(pos, m.Index - pos), ref afterChip);
                string id = m.Groups[1].Value;
                bool isName = names != null && names.TryGetValue(id, out var n);
                string shown = isName ? names[id] : m.Value;
                bool glue = list.Count > 0 && m.Index > 0 && !char.IsWhiteSpace(text[m.Index - 1]);
                list.Add((shown.Trim(), isName, glue));
                afterChip = true;
                pos = m.Index + m.Length;
            }
            AddWords(list, text.Substring(pos), ref afterChip);
            return list;
        }

        static void AddWords(List<(string, bool, bool)> list, string seg, ref bool afterChip)
        {
            if (string.IsNullOrEmpty(seg)) return;
            bool glueFirst = afterChip && !char.IsWhiteSpace(seg[0]);
            var parts = seg.Split(new[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++) list.Add((parts[i], false, i == 0 && glueFirst));
            afterChip = false;
        }

        List<List<(string text, bool chip, bool glue)>> Wrap(List<(string text, bool chip, bool glue)> items, float scale)
        {
            var lines = new List<List<(string, bool, bool)>> { new List<(string, bool, bool)>() };
            float w = 0f;
            foreach (var it in items)
            {
                float iw = ItemWidth(it, scale);
                var cur = lines[lines.Count - 1];
                float add = cur.Count == 0 ? iw : iw + (it.glue ? 2f : Gap) * scale;
                if (cur.Count > 0 && w + add > MaxLineW && !it.glue)
                {
                    lines.Add(new List<(string, bool, bool)> { (it.text, it.chip, false) });
                    w = iw;
                }
                else { cur.Add(it); w += add; }
            }
            return lines;
        }

        float LineWidth(List<(string text, bool chip, bool glue)> line, float scale)
        {
            float w = 0f;
            for (int i = 0; i < line.Count; i++) w += ItemWidth(line[i], scale) + (i > 0 ? (line[i].glue ? 2f : Gap) * scale : 0f);
            return w;
        }

        TextMeshProUGUI measure;
        float TextWidth(string s, float size)
        {
            if (measure == null)
            {
                measure = Ui.Text("Measure", root, "", 0, 0, 2000, TextStyles.Bold, FontSize, Palette.Ink, 0f, Leading);
                measure.textWrappingMode = TextWrappingModes.NoWrap;
                measure.gameObject.SetActive(false);
            }
            measure.fontSize = size;
            return measure.GetPreferredValues(s).x;
        }

        float ItemWidth((string text, bool chip, bool glue) it, float scale) =>
            TextWidth(it.text, FontSize * scale) + (it.chip ? 2f * ChipPad * scale : 0f);

        RectTransform MakeWord(string s, float x, float y, float w, float scale)
        {
            var rt = Ui.Rect("Word · " + s, tokenLayer, x, y, w, FontSize * Leading * scale);
            var t = Ui.Text("Text", rt, s, 0, 0, w + 4f, TextStyles.Bold, FontSize * scale, Palette.Ink, 0f, Leading);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return Tween.CenterPivot(rt);
        }

        RectTransform MakeChip(string s, float x, float y, float w, float scale)
        {
            var box = Ui.Box("Chip · " + s, tokenLayer, x, y, w, ChipH * scale, ChipFill, ChipH * 0.5f * scale, 3f * scale);
            box.SetBorder(Palette.Hot, 3f * scale);
            var t = Ui.Text("Text", box.transform, s, ChipPad * scale, 3f * scale, w, TextStyles.Bold, FontSize * scale, Palette.Hot, 0f, Leading);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return Tween.CenterPivot(box.rectTransform);
        }

        static readonly Func<double, double> EOut = MotionEasing.EaseOut, EInOut = MotionEasing.EaseInOut;

        static void ApplyToken(Token k, float t)
        {
            float u = t - k.start;
            if (u < 0f) { k.g.alpha = 0f; return; }
            k.g.alpha = Mathf.Clamp01(u / 0.06f);
            float m = (float)EOut(Mathf.Clamp01(u / 0.3f));
            k.rt.anchoredPosition = k.rest + new Vector2(k.fly.x * (1f - m), -k.fly.y * (1f - m));
            k.rt.localRotation = Quaternion.Euler(0, 0, -k.fly.z * (1f - m));
            float s = u < 0.22f
                ? Mathf.Lerp(0.5f, k.peak, (float)EOut(u / 0.22f))
                : Mathf.Lerp(k.peak, 1f, (float)EInOut(Mathf.Clamp01((u - 0.22f) / 0.1f)));
            k.rt.localScale = new Vector3(s, s, 1f);
        }

        void ClearTokens()
        {
            foreach (var k in tokens) if (k.rt != null) Destroy(k.rt.gameObject);
            tokens.Clear();
        }

        static Sprite triangle;
        /// <summary>Tam giác đều chỉ sang phải (Figma 565:83: polygon xoay 90°), vẽ một lần.</summary>
        static Sprite Triangle()
        {
            if (triangle != null) return triangle;
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Reveal Triangle" };
            var px = new Color32[N * N];
            // đỉnh phải (0.93N, N/2), cạnh trái x = 0.18N từ y 0.07N…0.93N (polygon cắt 1/4 cạnh đáy như Figma)
            Vector2 a = new Vector2(0.18f * N, 0.067f * N), b = new Vector2(0.18f * N, 0.933f * N), c = new Vector2(0.93f * N, 0.5f * N);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(Edge(a, b, p), Mathf.Min(Edge(b, c, p), Edge(c, a, p)));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(d + 0.5f) * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return triangle = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        static float Edge(Vector2 a, Vector2 b, Vector2 p)
        {
            var e = b - a; var n = new Vector2(e.y, -e.x).normalized;
            return Vector2.Dot(p - a, n);
        }
    }
}
