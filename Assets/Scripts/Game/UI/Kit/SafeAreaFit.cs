using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>
    /// Đặt khung thiết kế 1080×2340 (Figma) vào giữa safe area và thu nhỏ đều nếu safe area nhỏ hơn,
    /// để mọi toạ độ Figma giữ nguyên tương quan trên mọi tỉ lệ màn.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFit : MonoBehaviour
    {
        public RectTransform designFrame;
        public Vector2 designSize = new Vector2(1080, 2340);
        Rect lastSafe;
        Vector2 lastScreen;
        Vector2 lastArea;

        void OnEnable() => Apply();

        void Update()
        {
            var area = ((RectTransform)transform).rect.size;
            // CanvasScaler can resize the parent after Screen reports the new resolution.
            if (Screen.safeArea != lastSafe || new Vector2(Screen.width, Screen.height) != lastScreen || area != lastArea)
                Apply();
        }

        void Apply()
        {
            lastSafe = Screen.safeArea;
            lastScreen = new Vector2(Screen.width, Screen.height);
            var rt = (RectTransform)transform;
            if (Screen.width > 0 && Screen.height > 0)
            {
                var s = Screen.safeArea;
                // Game view của Editor đôi khi trả safeArea cũ/vượt khỏi màn (vd 1170 rộng trên màn 1080) → coi như không có tai thỏ.
                if (s.xMin < 0 || s.yMin < 0 || s.xMax > Screen.width + 0.5f || s.yMax > Screen.height + 0.5f || s.width <= 0 || s.height <= 0)
                    s = new Rect(0, 0, Screen.width, Screen.height);
                rt.anchorMin = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
                rt.anchorMax = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            lastArea = rt.rect.size;
            if (designFrame == null) return;
            designFrame.anchorMin = designFrame.anchorMax = new Vector2(0.5f, 0.5f);
            designFrame.pivot = new Vector2(0.5f, 0.5f);
            designFrame.sizeDelta = designSize;
            designFrame.anchoredPosition = Vector2.zero;
            var area = lastArea;
            float k = Mathf.Min(1f, area.x / designSize.x, area.y / designSize.y);
            if (area.x <= 0 || area.y <= 0) k = 1f;
            designFrame.localScale = Vector3.one * k;
        }
    }
}
