using System;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    public enum NavTab { Series = 0, Home = 1, Shop = 2, Shame = 3 }

    /// <summary>
    /// Nav v2 (Figma 536:110 / 533:409): Shame | Series | Home | SOON | Shop. Bốn tab có màn (Shame/Series/Home/Shop) chuyển bằng
    /// viên pill hồng; SOON mở Coming Soon. Chỉ các layer tương ứng hoạt hình giữa hai tab.
    /// </summary>
    public sealed class NavBar : MonoBehaviour
    {
        public const float Duration = 0.35f;
        static readonly Func<float, float> EaseOutBack = Tween.Bezier(0.34f, 1.56f, 0.64f, 1f);
        static readonly float[] PillX = { 208f, 424f, 848f, 0f };
        // (x, y, w, h) icon lúc được chọn / lúc nghỉ
        static readonly Vector4[] Selected =
        {
            new Vector4(237.75f, 2096.75f, 172.5f, 172.5f),
            new Vector4(455f, 2103f, 170f, 163.639f),
            new Vector4(879f, 2110.618f, 170f, 148.404f),
            new Vector4(33f, 2108f, 150f, 150f),          // Shame chọn (533:671)
        };
        static readonly Vector4[] Idle =
        {
            new Vector4(265f, 2174f, 118f, 118f),
            new Vector4(485f, 2182.058f, 110f, 105.884f),
            new Vector4(917f, 2186.987f, 110f, 96.026f),
            new Vector4(49f, 2174f, 118f, 118f),
        };
        FlowArt art;
        CanvasGroup group;
        RectTransform pill, shameNew;
        readonly Image[] icons = new Image[4];
        Graphic[] labels;
        RoundedBox d214, d430, d862;
        readonly float[] weights = new float[4], fromWeights = new float[4];
        float badgeTime = -1f;
        float pillX, fromPillX, elapsed;
        NavTab destination;
        public bool IsTransitioning { get; private set; }
        public NavTab Current => destination;

        public static NavBar Build(Transform parent, FlowArt art, Action onShame, Action onSeries, Action onHome, Action onSoon, Action onShop)
        {
            var root = Ui.Stretch("Nav / Bar", parent);
            root.gameObject.AddComponent<RectMask2D>();
            var nav = root.gameObject.AddComponent<NavBar>();
            nav.art = art;
            nav.group = root.gameObject.AddComponent<CanvasGroup>();
            nav.CreateUi(root, onShame, onSeries, onHome, onSoon, onShop);
            nav.SetSelection(NavTab.Home);
            return nav;
        }

        void CreateUi(RectTransform root, Action onShame, Action onSeries, Action onHome, Action onSoon, Action onShop)
        {
            Ui.Box("Bar", root, 0f, 2130f, 1080f, 210f, Palette.Lavender, 0f, 5f);
            var lockIcon = Ui.Img("Icon - Lock", root, 756f - 41.59f, 2177f, art.navLock);
            var soonTag = Ui.Img("Tag - Soon", root, 756f - 60.5f, 2262f, art.navSoonTag, 121f, 54f);
            AddHit(root, "Hit - Soon", 648f, onSoon, false, lockIcon.rectTransform, soonTag.rectTransform);

            d214 = Divider(root, 214f);
            Divider(root, 646f);
            d430 = Divider(root, 430f);
            d862 = Divider(root, 862f);

            pill = Ui.Box("Selected Pill", root, 424f, 2086f, 232f, 254f, Palette.Pink, 48f, 5f, 10f, 0.16f).rectTransform;
            icons[3] = Ui.Img("Icon - Shame", root, 0f, 0f, art.navShame);
            var shameLabel = Ui.Text("Label - Shame", root, "Shame", 116f, 2267f, 216f, TextStyles.Bold, 46f, Palette.White, 3.5f, 1.05f, center: true);
            shameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            var badge = Ui.Rect("Badge NEW", root, 120f, 2120f, 92f, 46f);
            Ui.Box("Bg", badge, 0f, 0f, 92f, 46f, Palette.Hot, 23f, 4f);
            Ui.Text("NEW", badge, "NEW", 46f, 3f, 92f, TextStyles.Bold, 30f, Palette.White, 0f, 1.2f, center: true).textWrappingMode = TextWrappingModes.NoWrap;
            shameNew = Tween.CenterPivot(badge);
            shameNew.gameObject.SetActive(false);
            icons[0] = Ui.Img("Icon - Series", root, 0f, 0f, art.navSeries);
            icons[1] = Ui.Img("Icon - Home", root, 0f, 0f, art.navHome);
            icons[2] = Ui.Img("Icon - Shop", root, 0f, 0f, art.navShopSelected);
            var seriesLabel = Ui.Text("Label - Series", root, "Series", 324f, 2267f, 216f, TextStyles.Bold, 46f, Palette.White, 3.5f, 1.05f, center: true);
            seriesLabel.textWrappingMode = TextWrappingModes.NoWrap;
            var homeLabel = Ui.Img("Label - Home", root, 476.088f, 2274.014f, art.navHomeLabel, 126.987f, 45.106f);
            var shopLabel = Ui.Img("Label - Shop", root, 907.438f, 2272.312f, art.navShopLabel, 112.690f, 56.054f);
            labels = new Graphic[] { seriesLabel, homeLabel, shopLabel, shameLabel };
            AddHit(root, "Hit - Shame", 0f, onShame, true, icons[3].rectTransform, shameLabel.rectTransform);
            AddHit(root, "Hit - Series", 216f, onSeries, true, icons[0].rectTransform, seriesLabel.rectTransform);
            AddHit(root, "Hit - Home", 432f, onHome, true, icons[1].rectTransform, homeLabel.rectTransform);
            AddHit(root, "Hit - Shop", 864f, onShop, true, icons[2].rectTransform, shopLabel.rectTransform);
        }

        static RoundedBox Divider(Transform root, float x) =>
            Ui.Box("Divider " + x, root, x, 2160f, 4f, 150f, Palette.WithAlpha(Palette.Ink, 0.25f), 2f);

        // Tab nav: hiệu ứng bấm chỉ nhún icon + nhãn (không có nền để tối đi, như Figma "Tab Shop").
        static void AddHit(Transform root, string name, float x, Action press, bool tapSound, params RectTransform[] visuals) =>
            Ui.MakeButton(Ui.Rect(name, root, x, 2086f, 216f, 254f).gameObject, press, tapSound, visuals, dim: false);

        public void SetInput(bool enabled) => group.interactable = group.blocksRaycasts = enabled;

        /// <summary>Icon tab Shame (đích bay của overlay "Dán lên bảng").</summary>
        public RectTransform ShameIcon => icons[3].rectTransform;

        /// <summary>Badge NEW trên tab Shame (có ảnh chưa xem).</summary>
        public void SetShameNew(bool on) { if (shameNew != null) { shameNew.gameObject.SetActive(on); shameNew.localScale = Vector3.one; shameNew.localRotation = Quaternion.identity; } }

        /// <summary>Badge NEW bật ra khi một ảnh chạm vào tab Shame (Figma 537:375: 590:362).</summary>
        public void AnimateShameBadge()
        {
            badgeTime = 2.1f;
            SetShameNew(true);
        }

        public void SetSelection(NavTab tab)
        {
            destination = tab;
            IsTransitioning = false;
            for (int i = 0; i < 4; i++) weights[i] = i == (int)tab ? 1f : 0f;
            pillX = PillX[(int)tab];
            Render();
        }

        public void Navigate(NavTab tab)
        {
            if (tab == destination && !IsTransitioning) return;
            if (tab == destination) return;
            Array.Copy(weights, fromWeights, 4);
            fromPillX = pillX;
            destination = tab;
            elapsed = 0f;
            IsTransitioning = true;
        }

        void Update()
        {
            if (IsTransitioning) PoseTransition(elapsed + Time.unscaledDeltaTime);
            if (badgeTime < 0f) return;
            if (shameNew != null && shameNew.gameObject.activeSelf)
            {
                float scale = MotionLibrary.Track("537:375", "590:362", "SCALE_XY").S(badgeTime, 1f);
                float rotation = MotionLibrary.Track("537:375", "590:362", "ROTATION").S(badgeTime, 0f);
                shameNew.localScale = new Vector3(scale, scale, 1f);
                shameNew.localRotation = Quaternion.Euler(0f, 0f, -rotation);
            }
            badgeTime += Time.unscaledDeltaTime;
            if (badgeTime > 2.8f) badgeTime = -1f;
        }

        /// <summary>Evaluate the current transition at a known time for frame capture.</summary>
        public void PoseTransition(float seconds)
        {
            if (!IsTransitioning) return;
            elapsed = Mathf.Clamp(seconds, 0f, Duration);
            IsTransitioning = elapsed < Duration;
            float e = EaseOutBack(elapsed / Duration);
            for (int i = 0; i < 4; i++) weights[i] = Mathf.LerpUnclamped(fromWeights[i], i == (int)destination ? 1f : 0f, e);
            pillX = Mathf.LerpUnclamped(fromPillX, PillX[(int)destination], e);
            Render();
        }

        void Render()
        {
            pill.anchoredPosition = new Vector2(pillX, -2086f);
            // Ảnh lớn dùng khi đang biến hình; lúc nghỉ dùng đúng ảnh xuất cho trạng thái đó.
            icons[1].sprite = !IsTransitioning && weights[1] <= 0f ? art.navHomeIdle : art.navHome;
            icons[2].sprite = !IsTransitioning && weights[2] <= 0f ? art.navShop : art.navShopSelected;
            for (int i = 0; i < 4; i++)
            {
                PlaceIcon(icons[i].rectTransform, Vector4.LerpUnclamped(Idle[i], Selected[i], weights[i]));
                // canvasRenderer alpha làm mờ cả viền chữ TMP (chỉnh color.a thì outline vẫn còn → chữ "Series" lộ khi chưa chọn)
                float a = Mathf.Clamp01(weights[i]);
                labels[i].color = Palette.WithAlpha(labels[i].color, a);
                labels[i].canvasRenderer.SetAlpha(a);
                labels[i].enabled = a > 0.001f;
            }
            d214.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(Mathf.Max(weights[0], weights[3])));
            d430.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(Mathf.Max(weights[0], weights[1])));
            d862.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(weights[2]));
        }

        static void PlaceIcon(RectTransform rect, Vector4 pose)
        {
            rect.anchoredPosition = new Vector2(pose.x, -pose.y);
            rect.sizeDelta = new Vector2(pose.z, pose.w);
        }
    }
}
