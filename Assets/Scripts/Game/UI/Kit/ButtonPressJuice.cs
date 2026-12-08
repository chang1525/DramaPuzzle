using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>
    /// Hiệu ứng bấm nút "juice" y hệt Figma (page UI · Bubble Gossip, section "Test · Button Press Juice",
    /// frame 508:100). Một timeline 0,62 s: nhấn (tối đi 38 % + bẹp X1,03/Y0,92 + lún 6 px) → giữ → thả
    /// (giãn X0,96/Y1,08 + nhảy 10 px) → lắc tắt dần → về đúng trạng thái gốc.
    /// Cách hoạt động: không ghi đè animation sẵn có của nút (idle, enter, morph...). Đầu mỗi frame trả
    /// transform về giá trị trước khi áp, cuối frame (Canvas.willRenderCanvases) áp lại hiệu ứng lên trên giá trị
    /// hiện tại — nên mọi script khác vẫn ghi giá trị tuyệt đối như bình thường.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class ButtonPressJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        // ---- keyframe lấy từ get_motion_context của Figma 508:101 / 508:114 (giây, hệ số scale, px Figma, alpha)
        static readonly float[] Times = { 0f, 0.08f, 0.14f, 0.28f, 0.40f, 0.52f, 0.62f };
        static readonly float[] ScaleX = { 1f, 1.03f, 1.03f, 0.96f, 1.015f, 0.995f, 1f };
        static readonly float[] ScaleY = { 1f, 0.92f, 0.92f, 1.08f, 0.985f, 1.005f, 1f };
        static readonly float[] LiftY = { 0f, 6f, 6f, -10f, 2f, -0.5f, 0f };   // + = xuống (toạ độ Figma)
        static readonly Func<float, float>[] Eases =
            { Tween.CssEaseOut, Tween.Linear, Tween.CssEaseOut, Tween.CssEaseInOut, Tween.CssEaseInOut, Tween.CssEaseOut };

        static readonly float[] DimTimes = { 0f, 0.08f, 0.14f, 0.34f };
        static readonly float[] DimValues = { 0f, 0.38f, 0.38f, 0f };
        static readonly Func<float, float>[] DimEases = { Tween.CssEaseOut, Tween.Linear, Tween.CssEaseOut };

        public const float HoldAt = 0.14f;      // giữ nguyên tư thế nhấn tới mốc này nếu còn đang đè
        public const float Duration = 0.62f;
        public const float PressTime = 0.08f;
        static readonly Color DimColor = new Color(0.12f, 0.07f, 0.08f, 1f);   // Figma Dim fill
        const string DimName = "Press Dim";

        public struct Pose
        {
            public float sx, sy, lift, dim;
            public static Pose Identity => new Pose { sx = 1f, sy = 1f, lift = 0f, dim = 0f };
            public static Pose Lerp(Pose a, Pose b, float w) => new Pose
            {
                sx = Mathf.LerpUnclamped(a.sx, b.sx, w), sy = Mathf.LerpUnclamped(a.sy, b.sy, w),
                lift = Mathf.LerpUnclamped(a.lift, b.lift, w), dim = Mathf.LerpUnclamped(a.dim, b.dim, w),
            };
        }

        /// <summary>Tư thế tại thời điểm t của timeline (độc lập engine — dùng cho test).</summary>
        public static Pose Evaluate(float t) => new Pose
        {
            sx = Tween.Keys(t, Times, ScaleX, Eases),
            sy = Tween.Keys(t, Times, ScaleY, Eases),
            lift = Tween.Keys(t, Times, LiftY, Eases),
            dim = Tween.Keys(t, DimTimes, DimValues, DimEases),
        };

        struct Item
        {
            public RectTransform rt;
            public bool inUnion;
            public Vector3 savedPos, savedScale, appliedPos, appliedScale;
        }

        [SerializeField] RectTransform[] visuals;
        [SerializeField] bool useDim = true;

        Item[] items;
        Button button;
        Graphic dim;
        RectTransform dimRt;
        bool dimBuilt;
        bool applied;

        float t;
        bool playing, held, blend, skipFrame;
        Pose start, current = Pose.Identity;
        float liftScale = 1f;      // k = clamp(cao/150, 0.5, 1): nút nhỏ nhảy ít hơn

        public static ButtonPressJuice Attach(GameObject host, RectTransform[] targets = null, bool dim = true)
        {
            if (!host.TryGetComponent(out ButtonPressJuice j)) j = host.AddComponent<ButtonPressJuice>();
            j.visuals = targets != null && targets.Length > 0 ? targets : new[] { (RectTransform)host.transform };
            j.useDim = dim;
            j.items = null; j.dimBuilt = false;
            return j;
        }

        /// <summary>Hành động của nút chạy khi timeline tới mốc này (giây) — để mắt kịp thấy bẹp + nảy trước khi
        /// popup đóng / màn chuyển. Nhấn nhanh (~0,1 s) nên chờ thêm khoảng 0,1 s.</summary>
        public const float ClickAt = 0.22f;
        Action pending;

        /// <summary>Nếu hiệu ứng đang chạy và chưa tới ClickAt: giữ hành động lại, chạy sau. Trả true = đã nhận (hoặc bỏ qua bấm đúp).</summary>
        public bool TryDefer(Action action)
        {
            if (pending != null) return true;                   // đang chờ một lần bấm: bỏ qua bấm dồn
            if (!isActiveAndEnabled || !playing || t >= ClickAt) return false;
            pending = action;
            return true;
        }

        void FirePending()
        {
            var a = pending; pending = null;
            a?.Invoke();
        }

        void OnEnable() => Canvas.willRenderCanvases += ApplyPose;

        void OnDisable()
        {
            Canvas.willRenderCanvases -= ApplyPose;
            if (pending != null) FirePending();                 // bị tắt giữa chừng: đừng nuốt lần bấm
            Restore();
            playing = held = blend = false;
            current = Pose.Identity;
            SetDim(0f);
        }

        // ------------------------------------------------------------------ input
        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            if (button == null) button = GetComponent<Button>();
            if (button != null && !button.IsInteractable()) return;
            if (!BuildItems()) return;
            EnsureDim();

            // đang chạy dở (bấm dồn): nối tiếp từ tư thế hiện tại thay vì giật về 0
            blend = playing && (Mathf.Abs(current.sx - 1f) + Mathf.Abs(current.sy - 1f) + Mathf.Abs(current.lift) + current.dim) > 0.001f;
            start = current;
            if (!playing) liftScale = ComputeLiftScale();
            playing = true; held = true; t = 0f;
            skipFrame = true;       // frame đầu luôn dựng đúng t=0 (tránh dt lớn do giật làm mất đoạn nhấn)
        }

        public void OnPointerUp(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) held = false; }
        public void OnPointerExit(PointerEventData e) { held = false; }

        // ------------------------------------------------------------------ tiến trình (đầu frame)
        void Update()
        {
            Restore();
            if (!playing) return;

            if (skipFrame) skipFrame = false;
            else if (!(held && t >= HoldAt)) t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (held && t > HoldAt) t = HoldAt;

            var key = Evaluate(t);
            current = blend ? Pose.Lerp(start, key, Tween.CssEaseOut(Mathf.Clamp01(t / PressTime))) : key;
            SetDim(current.dim);

            if (pending != null && t >= ClickAt) FirePending();

            if (!held && t >= Duration)
            {
                playing = blend = false;
                current = Pose.Identity;
                SetDim(0f);
            }
        }

        // ------------------------------------------------------------------ áp / gỡ transform
        void Restore()
        {
            if (!applied || items == null) return;
            applied = false;
            for (int i = 0; i < items.Length; i++)
            {
                var rt = items[i].rt;
                if (rt == null) continue;
                // Dung sai thay vì ==: toạ độ cỡ ~1000 + đổi world↔local làm sai số float vượt ngưỡng của Vector3 ==
                // (1e-5) → bỏ sót gỡ → lần áp sau lấy vị trí đã lệch làm gốc, cộng dồn mãi. Chỉ bỏ qua khi script khác
                // ghi giá trị mới thật sự khác (> 0,05 đơn vị / 1e-3 scale).
                if ((rt.localPosition - items[i].appliedPos).sqrMagnitude < 0.0025f) rt.localPosition = items[i].savedPos;
                if ((rt.localScale - items[i].appliedScale).sqrMagnitude < 1e-6f) rt.localScale = items[i].savedScale;
            }
        }

        void ApplyPose()
        {
            if (items == null) return;
            Restore();      // willRenderCanvases có thể bắn nhiều lần/frame: luôn gỡ lần áp trước, tránh cộng dồn
            if (!playing) return;
            var p = current;
            if (Mathf.Abs(p.sx - 1f) < 1e-5f && Mathf.Abs(p.sy - 1f) < 1e-5f && Mathf.Abs(p.lift) < 1e-5f) return;

            Vector3 c = UnionCenter(out _);
            float canvasScale = CanvasScale();
            for (int i = 0; i < items.Length; i++)
            {
                var rt = items[i].rt;
                if (rt == null) continue;
                items[i].savedPos = rt.localPosition;
                items[i].savedScale = rt.localScale;

                Vector3 pivot = rt.position;
                // co giãn quanh TÂM cả cụm (Figma pivot = giữa): dời pivot của từng phần tử cho khớp
                var d = new Vector3((p.sx - 1f) * (pivot.x - c.x), (p.sy - 1f) * (pivot.y - c.y) - p.lift * liftScale * canvasScale, 0f);
                var s = rt.localScale;
                rt.localScale = new Vector3(s.x * p.sx, s.y * p.sy, s.z);
                rt.position = pivot + d;

                items[i].appliedPos = rt.localPosition;
                items[i].appliedScale = rt.localScale;
            }
            applied = true;
        }

        bool BuildItems()
        {
            if (items != null)
            {
                for (int i = 0; i < items.Length; i++) if (items[i].rt == null) { items = null; break; }
                if (items != null) return true;
            }
            if (visuals == null || visuals.Length == 0) visuals = new[] { (RectTransform)transform };
            // hit-rect trong suốt, không có con và không chỉ định hình → không có gì để nhún
            if (visuals.Length == 1 && visuals[0] == transform)
            {
                var own = GetComponent<Graphic>();
                if ((own == null || own.color.a < 0.01f) && transform.childCount == 0) return false;
            }
            var list = new System.Collections.Generic.List<Item>();
            foreach (var v in visuals) if (v != null) list.Add(new Item { rt = v, inUnion = true });
            items = list.ToArray();
            return items.Length > 0;
        }

        Vector3 UnionCenter(out Vector2 size)
        {
            var corners = new Vector3[4];
            bool any = false;
            Vector3 min = Vector3.zero, max = Vector3.zero;
            for (int i = 0; i < items.Length; i++)
            {
                if (!items[i].inUnion || items[i].rt == null) continue;
                items[i].rt.GetWorldCorners(corners);
                for (int k = 0; k < 4; k++)
                {
                    if (!any) { min = max = corners[k]; any = true; continue; }
                    min = Vector3.Min(min, corners[k]); max = Vector3.Max(max, corners[k]);
                }
            }
            size = any ? new Vector2(max.x - min.x, max.y - min.y) : Vector2.zero;
            return (min + max) * 0.5f;
        }

        float CanvasScale()
        {
            var cv = GetComponentInParent<Canvas>();
            if (cv == null) return 1f;
            cv = cv.rootCanvas;
            float s = cv.transform.lossyScale.y;
            return s > 1e-5f ? s : 1f;
        }

        float ComputeLiftScale()
        {
            UnionCenter(out var size);
            float heightPx = size.y / CanvasScale();
            return Mathf.Clamp(heightPx / 150f, 0.5f, 1f);
        }

        // ------------------------------------------------------------------ lớp tối (Dim)
        void EnsureDim()
        {
            if (dimBuilt) return;
            dimBuilt = true;
            if (!useDim) return;

            Graphic baseG = null;
            float best = 0f;
            foreach (var v in visuals)
            {
                if (v == null) continue;
                foreach (var g in v.GetComponentsInChildren<Graphic>(false))
                {
                    if (g is TMP_Text || g.name == DimName || g.name.Contains("Veil")) continue;
                    if (g.color.a < 0.05f || !(g is Image || g is RoundedBox)) continue;
                    var r = g.rectTransform.rect;
                    float area = r.width * r.height;
                    if (area > best) { best = area; baseG = g; }
                }
            }
            if (baseG == null) return;

            var baseRt = baseG.rectTransform;
            bool childCase = baseRt.childCount > 0;
            var parent = childCase ? baseRt : (RectTransform)baseRt.parent;
            var old = parent.Find(DimName);
            if (old != null) Destroy(old.gameObject);

            var go = new GameObject(DimName, typeof(RectTransform));
            go.layer = baseG.gameObject.layer;
            dimRt = (RectTransform)go.transform;
            dimRt.SetParent(parent, false);

            if (baseG is RoundedBox rb)
            {
                var d = go.AddComponent<RoundedBox>();
                d.Set(DimColor, rb.Radius, rb.BorderWidth, 0f);
                d.SetBorder(DimColor, rb.BorderWidth);
                dim = d;
            }
            else
            {
                var b = (Image)baseG;
                var d = go.AddComponent<Image>();
                d.sprite = b.sprite; d.type = b.type; d.preserveAspect = b.preserveAspect;
                d.fillCenter = b.fillCenter; d.pixelsPerUnitMultiplier = b.pixelsPerUnitMultiplier;
                dim = d;
            }
            dim.raycastTarget = false;

            int index;
            if (childCase)
            {
                dimRt.anchorMin = Vector2.zero; dimRt.anchorMax = Vector2.one; dimRt.pivot = new Vector2(0.5f, 0.5f);
                dimRt.offsetMin = dimRt.offsetMax = Vector2.zero;
                index = 0;
                for (int i = 0; i < parent.childCount; i++) if (IsFx(parent.GetChild(i).name) && parent.GetChild(i) != dimRt) index = i + 1;
            }
            else
            {
                dimRt.anchorMin = baseRt.anchorMin; dimRt.anchorMax = baseRt.anchorMax; dimRt.pivot = baseRt.pivot;
                dimRt.anchoredPosition = baseRt.anchoredPosition; dimRt.sizeDelta = baseRt.sizeDelta;
                dimRt.localScale = baseRt.localScale; dimRt.localRotation = baseRt.localRotation;
                index = baseRt.GetSiblingIndex() + 1;
                while (index < parent.childCount && IsFx(parent.GetChild(index).name) && parent.GetChild(index) != dimRt) index++;
            }
            dimRt.SetSiblingIndex(Mathf.Min(index, parent.childCount - 1));
            SetDim(0f);

            // lớp tối nằm ngoài cụm nút (anh em của hình nền) thì phải đi cùng cụm
            bool inside = false;
            foreach (var v in visuals) if (v != null && dimRt.IsChildOf(v)) { inside = true; break; }
            if (!inside)
            {
                var list = new System.Collections.Generic.List<Item>(items) { new Item { rt = dimRt, inUnion = false } };
                items = list.ToArray();
            }
        }

        static bool IsFx(string n) => n.StartsWith("FX") || n.StartsWith("Highlight") || n.StartsWith("Shine");

        void SetDim(float a)
        {
            if (dim == null) return;
            a = Mathf.Clamp01(a);
            dim.color = dim is RoundedBox ? new Color(1f, 1f, 1f, a) : new Color(DimColor.r, DimColor.g, DimColor.b, a);
            dim.enabled = a > 0.001f;
        }
    }
}
