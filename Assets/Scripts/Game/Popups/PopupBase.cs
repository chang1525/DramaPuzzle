using System.Collections;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.Audio;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>
    /// Popup phủ cả khung 1080×2340: lớp dim #1F1214 75% (Figma "Overlay - Dim") chặn thao tác gameplay + nội dung.
    /// Nút đóng cùng chuyển động với nội dung popup.
    /// </summary>
    public abstract class PopupBase : MonoBehaviour
    {
        protected RectTransform Root => (RectTransform)transform;
        // Popup được dựng sẵn trong scene lúc Build → mọi tham chiếu phải serialize, nếu không sẽ null khi Play.
        [SerializeField, HideInInspector] protected RectTransform Content;
        [SerializeField, HideInInspector] CanvasGroup group;
        [SerializeField, HideInInspector] Image dim;

        bool closing;

        public bool IsOpen => gameObject.activeSelf && !closing;
        /// <summary>Đang chạy animation mở — IdlePulse đợi xong mới phồng (GDD §8.4).</summary>
        public bool IsAnimatingOpen { get; private set; }

        protected void BuildFrame(float x, float y, float w, float h, bool closeOnDim = false)
        {
            var rt = Root;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            group = gameObject.AddComponent<CanvasGroup>();
            var d = Ui.Stretch("Overlay - Dim", rt);
            dim = d.gameObject.AddComponent<Image>();
            dim.color = Palette.WithAlpha(Palette.Overlay, 0.75f);
            dim.raycastTarget = true;
            if (closeOnDim) Ui.MakeButton(d.gameObject, Close, tapSound: false, juice: false);
            Content = Ui.Rect("Popup Content", rt, x, y, w, h);
            PlaceContent(x, y, w, h);
        }

        protected void PlaceContent(float x, float y, float w, float h)
        {
            Content.pivot = new Vector2(0.5f, 0.5f);
            Content.sizeDelta = new Vector2(w, h);
            Content.anchoredPosition = new Vector2(x + w / 2f, -(y + h / 2f));
            ContentBase = Content.anchoredPosition;
        }

        protected void Open()
        {
            if (!IsOpen)
            {
                if (!SilentOpen) AudioManager.Play(Sfx.PopupOpen);
                AudioManager.PopupOpened();
            }
            closing = false;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            StopAllCoroutines();
            group.interactable = true;
            Content.localScale = Vector3.one;
            if (popHeaders == null) FindPopPieces();
            if (FitHeaderToPanel) FitHeaders();
            StartCoroutine(OpenAnim());
        }

        protected virtual bool FitHeaderToPanel => true;
        /// <summary>Popup đã có âm riêng thì bỏ tiếng mở chung (vẫn muffle nhạc).</summary>
        protected virtual bool SilentOpen => false;

        // GDD §8.4: pill tiêu đề tối đa 600 px (không chạm nút X), cỡ chữ gốc theo Figma; chữ dài thì giảm nhẹ (≥ 50) cho vừa lề ≥ 40 px.
        const float MaxPill = 600f, MinTitleSize = 50f, MinPad = 40f;
        readonly System.Collections.Generic.Dictionary<TMPro.TMP_Text, float> titleBase = new System.Collections.Generic.Dictionary<TMPro.TMP_Text, float>();

        void FitHeaders()
        {
            foreach (var h in popHeaders)
            {
                var title = h.Find("Title") != null ? h.Find("Title").GetComponent<TMPro.TMP_Text>() : null;
                if (title == null) continue;
                if (!titleBase.TryGetValue(title, out float baseSize)) titleBase[title] = baseSize = title.fontSize;
                title.enableAutoSizing = false;
                title.fontSize = baseSize;
                float pill = Mathf.Min(h.sizeDelta.x, MaxPill);
                float avail = pill - 2f * MinPad;
                float w = title.GetPreferredValues(title.text, 10000f, 1000f).x;
                while (w > avail && title.fontSize > MinTitleSize)
                {
                    title.fontSize = Mathf.Max(MinTitleSize, title.fontSize - 1f);
                    w = title.GetPreferredValues(title.text, 10000f, 1000f).x;
                }
                if (Mathf.Approximately(pill, h.sizeDelta.x)) continue;
                h.sizeDelta = new Vector2(pill, h.sizeDelta.y);   // pivot giữa → giữ nguyên tâm
                var tr = title.rectTransform;
                tr.anchoredPosition = new Vector2(0f, tr.anchoredPosition.y);
                tr.sizeDelta = new Vector2(pill, tr.sizeDelta.y);
            }
        }

        // Figma: dim 0 → 0,75 trong 0,2s ease-out; nội dung scale 0,6 → 1,06 (0,24s) → 0,98 (0,38s) → 1 (0,5s), opacity 0→1 trong 0,1s.
        static readonly float[] ScaleT = { 0f, 0.24f, 0.38f, 0.5f };
        static readonly float[] ScaleV = { 0.6f, 1.06f, 0.98f, 1f };
        // Popup Header: scale 0,4 (giữ 0,16s) → 1,12 (0,34s, ease-out) → 1 (0,48s).
        static readonly float[] HeaderT = { 0f, 0.16f, 0.34f, 0.48f };
        static readonly float[] HeaderV = { 0.4f, 0.4f, 1.12f, 1f };
        const float CloseDuration = 0.16f;

        /// <summary>Thời gian của animation mở (dim, nội dung và header).</summary>
        protected virtual float OpenDuration => 0.6f;
        protected virtual float OpeningDimAlpha(float t) => DimAlphaAt(t);
        protected virtual float OpeningHeaderScale(float t) => HeaderScaleAt(t);
        [SerializeField, HideInInspector] Vector2 contentBase;
        protected Vector2 ContentBase { get => contentBase; private set => contentBase = value; }

        /// <summary>Tư thế nội dung tại thời điểm t (giây từ lúc mở). Mặc định: scale + mờ dần kiểu Figma; popup đặc biệt (Drama Exposed) override.</summary>
        protected virtual void OpenPose(float t)
        {
            Content.localScale = Vector3.one * ContentScaleAt(t);
            ContentGroup.alpha = ContentAlphaAt(t);
        }

        RectTransform[] popHeaders;

        void FindPopPieces()
        {
            var h = new System.Collections.Generic.List<RectTransform>();
            foreach (var rt in Content.GetComponentsInChildren<RectTransform>(true))
                if (rt.name == "Popup Header") h.Add(Tween.CenterPivot(rt));
            popHeaders = h.ToArray();
        }

        // Nguồn chuẩn: motion_spec frame Series "02 · Unlock" (536:165) — Dim 536:166, Content 536:167, Header 536:169.
        const string SpecFrame = "536:165";
        static MotionTrack SpecTrack(string layer, string field) => MotionLibrary.Track(SpecFrame, layer, field);

        /// <summary>Scale nội dung theo spec (fallback bảng cũ khi chưa nạp spec).</summary>
        public static float ContentScaleAt(float t) => SpecTrack("536:167", "SCALE_XY").S(t,
            Tween.Keys(t, ScaleT, ScaleV, new System.Func<float, float>[] { Tween.CssEaseOut, Tween.CssEaseInOut, Tween.CssEaseInOut }));
        public static float ContentAlphaAt(float t) => SpecTrack("536:167", "OPACITY").S(t, Tween.CssEaseOut(Mathf.Clamp01(t / 0.1f)));
        public static float HeaderScaleAt(float t) => SpecTrack("536:169", "SCALE_XY").S(t,
            Tween.Keys(t, HeaderT, HeaderV, new System.Func<float, float>[] { null, Tween.CssEaseOut, Tween.CssEaseInOut }));
        public static float DimAlphaAt(float t) => SpecTrack("536:166", "OPACITY").S(t, 0.75f * Tween.CssEaseOut(Mathf.Clamp01(t / 0.2f)));

        IEnumerator OpenAnim()
        {
            IsAnimatingOpen = true;
            if (popHeaders == null) FindPopPieces();
            group.alpha = 1f;
            var c = Palette.Overlay;
            float t = 0f;
            while (t < OpenDuration)
            {
                t += Time.unscaledDeltaTime;
                dim.color = new Color(c.r, c.g, c.b, OpeningDimAlpha(t));
                OpenPose(t);
                float hs = OpeningHeaderScale(t);
                foreach (var r in popHeaders) r.localScale = Vector3.one * hs;
                yield return null;
            }
            dim.color = new Color(c.r, c.g, c.b, 0.75f);
            OpenPose(OpenDuration + 10f);
            foreach (var r in popHeaders) r.localScale = Vector3.one;
            Content.anchoredPosition = ContentBase;
            ContentGroup.alpha = 1f;
            IsAnimatingOpen = false;
        }

        CanvasGroup contentGroup;
        protected CanvasGroup ContentGroup
        {
            get
            {
                if (contentGroup == null && !Content.TryGetComponent(out contentGroup)) contentGroup = Content.gameObject.AddComponent<CanvasGroup>();
                return contentGroup;
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            AudioManager.Play(Sfx.PopupClose);
            AudioManager.PopupClosed();
            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                gameObject.SetActive(false);
                return;
            }

            closing = true;
            IsAnimatingOpen = false;
            group.interactable = false;
            StopAllCoroutines();
            StartCoroutine(CloseAnim());
        }

        IEnumerator CloseAnim()
        {
            Vector3 startScale = Content.localScale;
            for (float t = 0f; t < CloseDuration; t += Time.unscaledDeltaTime)
            {
                float p = Tween.CssEaseOut(t / CloseDuration);
                group.alpha = 1f - p;
                Content.localScale = startScale * Mathf.Lerp(1f, 0.9f, p);
                yield return null;
            }
            gameObject.SetActive(false);
        }

        void OnDisable()
        {
            if (!closing) return;
            closing = false;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>Nút X đỏ (viền, bóng trong, icon ×) + vùng bấm 144×144 — chung mọi popup Figma.</summary>
        protected RectTransform CloseButton(RectTransform c, float boxX, float boxY, GameplayArt art, System.Action onClick)
        {
            var close = Ui.Box("Button - Close", c, boxX, boxY, 96, 96, Palette.Hot, 48f, 5f, 9f, 0.18f);
            var ci = Ui.Img("Icon - Close", close.transform, 0, 0, art.iconClose);
            ci.rectTransform.anchoredPosition = new Vector2(48 - ci.rectTransform.sizeDelta.x / 2f, -(48 - ci.rectTransform.sizeDelta.y / 2f));
            var hit = Ui.Rect("Hit Area", c, boxX - 24, boxY - 24, 144, 144);
            Ui.MakeButton(hit.gameObject, onClick, tapSound: false, juice: false);
            return close.rectTransform;
        }

        /// <summary>Tiêu đề viên thuốc (header) màu bất kỳ, chữ giữa.</summary>
        protected RoundedBox Header(RectTransform c, float x, float w, Color color, string title, float size = 62f)
        {
            var header = Ui.Box("Popup Header", c, x, 18.5f, w, 121, color, 200f, 6f, 9f, 0.16f);
            Ui.Text("Title", header.transform, title, w / 2f, size >= 62f ? 26f : 31f, w, TextStyles.Bold, size, Palette.White, size >= 62f ? 5f : 4.3f, 1.05f, center: true)
                .textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            return header;
        }

        /// <summary>Vùng bắt chạm; <paramref name="visuals"/> = phần nhìn thấy sẽ nhún khi bấm (bỏ trống = chỉ bắt chạm).</summary>
        protected Button Hit(RectTransform parent, float x, float y, float w, float h, System.Action onClick, bool tapSound = true, params RectTransform[] visuals)
        {
            var r = Ui.Rect("Hit Area", parent, x, y, w, h);
            return Ui.MakeButton(r.gameObject, onClick, tapSound, visuals != null && visuals.Length > 0 ? visuals : null);
        }
    }
}
