using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>
    /// Viền chữ kiểu Figma (stroke OUTSIDE nằm dưới mọi mặt chữ): một bản sao TMP đứng ngay sau chữ chính,
    /// mặt chữ nở ra đúng strokePx bằng FaceDilate và tô màu viền. Không dùng Outline TMP vì viền của ký tự sau
    /// sẽ đè lên mặt ký tự trước khi các quad chồng nhau.
    /// </summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class OutlinedText : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI back;
        [SerializeField] float strokePx;
        [SerializeField] float strokeAlpha = 1f;
        TextMeshProUGUI main;

        public static void Attach(TextMeshProUGUI t, float strokePx, Color strokeColor)
        {
            var o = t.GetComponent<OutlinedText>() ?? t.gameObject.AddComponent<OutlinedText>();
            o.main = t;
            o.strokePx = strokePx;
            if (o.back == null)
            {
                var go = new GameObject(t.gameObject.name + " (Stroke)", typeof(RectTransform));
                go.layer = t.gameObject.layer;
                go.transform.SetParent(t.transform.parent, false);
                go.transform.SetSiblingIndex(t.transform.GetSiblingIndex());
                o.back = go.AddComponent<TextMeshProUGUI>();
                o.back.raycastTarget = false;
            }
            o.back.font = t.font;
            o.back.fontSharedMaterial = TextStyles.Dilated(t.font, t.fontSize, strokePx);
            o.back.color = strokeColor;
            o.strokeAlpha = strokeColor.a;
            o.Sync(true);
        }

        void Awake() { if (main == null) main = GetComponent<TextMeshProUGUI>(); }
        void OnEnable() { if (back != null) back.gameObject.SetActive(true); }
        void OnDisable() { if (back != null) back.gameObject.SetActive(false); }
        void OnDestroy() { if (back != null) Destroy(back.gameObject); }
        void LateUpdate() => Sync(false);

        void Sync(bool force)
        {
            if (main == null || back == null) return;
            var a = main.rectTransform; var b = back.rectTransform;
            if (force || b.anchoredPosition != a.anchoredPosition || b.sizeDelta != a.sizeDelta)
            {
                b.anchorMin = a.anchorMin; b.anchorMax = a.anchorMax; b.pivot = a.pivot;
                b.anchoredPosition = a.anchoredPosition; b.sizeDelta = a.sizeDelta;
            }
            // xoay/scale đổi mỗi frame khi chữ lắc/nảy (EPISODE, x5!/x10!!, caption) → luôn chép, kể cả khi vị trí không đổi
            if (b.localScale != a.localScale) b.localScale = a.localScale;
            if (b.localRotation != a.localRotation) b.localRotation = a.localRotation;
            if (b.localPosition.z != a.localPosition.z) b.localPosition = new Vector3(b.localPosition.x, b.localPosition.y, a.localPosition.z);
            if (force || back.text != main.text || back.fontSize != main.fontSize || back.alignment != main.alignment)
            {
                back.text = main.text;
                back.fontSize = main.fontSize;
                back.alignment = main.alignment;
                back.textWrappingMode = main.textWrappingMode;
                back.overflowMode = main.overflowMode;
                back.lineSpacing = main.lineSpacing;
                back.fontStyle = main.fontStyle;
                back.extraPadding = true;
                back.enableAutoSizing = false;
            }
            // viền mờ/ẩn theo chữ chính (trước đây tính alpha nhưng không gán → viền còn khi chữ đã mờ)
            var c = back.color; c.a = strokeAlpha * main.color.a;
            back.color = c;
            back.canvasRenderer.SetAlpha(main.canvasRenderer.GetAlpha());
            if (back.enabled != main.enabled) back.enabled = main.enabled;
        }
    }
}
