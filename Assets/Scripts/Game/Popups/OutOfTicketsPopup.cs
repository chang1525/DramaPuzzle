using System;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>
    /// Out of Tickets = popup "MESSAGES" (Figma 276:20388; "message" là tên vé trên UI). Hiện đồng hồ hồi vé,
    /// nút 100 Gold vào MỘT lượt, nút +1 xem Rewarded (tối đa 2 lần/ngày), X = đóng (GDD §5.1).
    /// Toạ độ trong khung 870×878,5 tại (130, 718,75).
    /// </summary>
    public sealed class OutOfTicketsPopup : PopupBase
    {
        const string MotionFrame = "276:20388", MessageLayer = "284:345";
        const float IconMotionStart = 0.5f, IconMotionEnd = 3.5f;
        [SerializeField, HideInInspector] TextMeshProUGUI nextText, leftText;
        [SerializeField, HideInInspector] CanvasGroup goldButton, adButton;
        [SerializeField, HideInInspector] GameObject goldVeil, adVeil;
        [SerializeField, HideInInspector] RectTransform messageIcon;
        [SerializeField, HideInInspector] Vector2 messageRest;
        Action onGold, onAd, onClose;
        Func<string> timer;
        float nextTick, openedAt;

        public static OutOfTicketsPopup Build(Transform parent, GameplayArt art, FlowArt flow)
        {
            var go = new GameObject("Popup - Out of Tickets", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<OutOfTicketsPopup>();
            p.CreateUi(art, flow);
            go.SetActive(false);
            return p;
        }

        void CreateUi(GameplayArt art, FlowArt flow)
        {
            BuildFrame(130, 718.75f, 870, 878.5f);
            var c = Content;
            Ui.Box("Art - Panel", c, 0, 64, 820, 814.5f, Palette.Cream, 56f, 6f);
            var header = Ui.Box("Popup Header", c, 176, 18.5f, 468, 121, Palette.Lavender, 200f, 6f, 9f, 0.16f);
            Ui.Text("Title", header.transform, "MESSAGES", 234, 26, 468, TextStyles.Bold, 62, Palette.White, 5f, 1.05f, center: true);

            CloseButton(c, 750, 24, art, () => onClose?.Invoke());

            Ui.Box("Shape - Item Slot", c, 240, 184, 340, 340, Palette.Lilac, 52f, 5f);
            messageIcon = Ui.CenterRect("Icon - Message", c, 410f, 354f, 231.2f, 197.854f);
            Ui.Img("Art", messageIcon, -5.558f, -5.558f, flow.iconMessage, 242.316f, 204.886f);
            messageRest = messageIcon.anchoredPosition;
            nextText = Ui.Text("Text - Next", c, "NEXT MESSAGE IN 29:10", 410, 564, 820, TextStyles.Bold, 50, Palette.Ink, 0f, 1.1f, center: true);
            nextText.textWrappingMode = TextWrappingModes.NoWrap;

            var gold = Ui.Box("Button - 100", c, 60, 654, 320, 112, Palette.Lemon, 56f, 5f, 9f, 0.16f);
            goldButton = gold.gameObject.AddComponent<CanvasGroup>();
            Ui.MakeButton(gold.gameObject, () => onGold?.Invoke());
            Ui.Img("Icon", gold.transform, 60.83f, 5.91f, art.coinFace, 105.61f, 104.44f);
            Ui.Text("Label", gold.transform, "100", 157.5f, 27.5f, 150, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f)
                .textWrappingMode = TextWrappingModes.NoWrap;
            goldVeil = Ui.Box("Disabled Veil", gold.transform, 0, 0, 320, 112, Palette.WithAlpha(Palette.Cream, 0.55f), 56f).gameObject;
            Ui.Text("Text - Play 1 Round", c, "PLAY 1 ROUND", 106, 768.5f, 280, TextStyles.Bold, 38, Palette.NotEnough, 0f, 1f)
                .textWrappingMode = TextWrappingModes.NoWrap;

            var ad = Ui.Box("Button - +1", c, 440, 654, 320, 112, Palette.Lime, 56f, 5f, 9f, 0.16f);
            IdlePulse.Attach(Tween.CenterPivot(ad.rectTransform).gameObject, IdlePulse.Primary); // GDD §8.4 motion chờ
            adButton = ad.gameObject.AddComponent<CanvasGroup>();
            Ui.MakeButton(ad.gameObject, () => onAd?.Invoke());
            Ui.Text("Label", ad.transform, "+1", 175.5f, 25.5f, 120, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Img("Icon / Video Ad", ad.transform, 96.5f, 22.5f, art.iconVideoAd);
            adVeil = Ui.Box("Disabled Veil", ad.transform, 0, 0, 320, 112, Palette.WithAlpha(Palette.Cream, 0.55f), 56f).gameObject;
            leftText = Ui.Text("Text - Left Today", c, "2 LEFT TODAY", 485.5f, 768.5f, 300, TextStyles.Bold, 38, Palette.NotEnough, 0f, 1f);
            leftText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        /// <param name="timerProvider">Trả "mm:ss" tới vé kế (cập nhật mỗi giây khi popup mở).</param>
        public void Show(bool enoughGold, int adsLeftToday, Func<string> timerProvider, Action payGold, Action watchAd, Action close)
        {
            onGold = payGold; onAd = watchAd; onClose = close; timer = timerProvider;
            goldVeil.SetActive(!enoughGold); goldButton.interactable = enoughGold;
            adVeil.SetActive(adsLeftToday <= 0); adButton.interactable = adsLeftToday > 0;
            leftText.text = $"{Mathf.Max(0, adsLeftToday)} LEFT TODAY";
            Refresh();
            openedAt = Time.unscaledTime;
            PoseIcon(IconMotionStart);
            Open();
        }

        void Refresh() => nextText.text = "NEXT MESSAGE IN " + (timer != null ? timer() : "--:--");

        void Update()
        {
            if (!IsOpen) return;
            float phase = Mathf.Repeat(Time.unscaledTime - openedAt, IconMotionEnd - IconMotionStart);
            PoseIcon(IconMotionStart + phase);
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 0.5f;
            Refresh();
        }

        void PoseIcon(float t)
        {
            messageIcon.anchoredPosition = messageRest - Vector2.up * MotionLibrary.Track(MotionFrame, MessageLayer, "TRANSLATION_Y").S(t, 0f);
            messageIcon.localRotation = Quaternion.AngleAxis(MotionLibrary.Track(MotionFrame, MessageLayer, "ROTATION").S(t, 0f), Vector3.forward);
        }
    }
}
