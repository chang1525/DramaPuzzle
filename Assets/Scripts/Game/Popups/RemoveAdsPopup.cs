using System;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>Remove Ads (Figma 276:20538): nút ADS ở Gameplay. ₱99 mua giả lập, X đóng. Khung 770×1140 tại (180, 588).</summary>
    public sealed class RemoveAdsPopup : PopupBase
    {
        const string Frame = "276:20538", SignLayer = "331:99", LetteringLayer = "300:11";
        const float IconCycle = 4f;
        [SerializeField, HideInInspector] RectTransform sign, lettering;
        [SerializeField, HideInInspector] Vector2 signRest, letteringRest;
        float openedAt;
        Action onBuy, onClose;

        public static RemoveAdsPopup Build(Transform parent, GameplayArt art, FlowArt flow)
        {
            var go = new GameObject("Popup - Remove Ads", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<RemoveAdsPopup>();
            p.CreateUi(art, flow);
            go.SetActive(false);
            return p;
        }

        void CreateUi(GameplayArt art, FlowArt flow)
        {
            BuildFrame(180, 588, 770, 1140);
            var c = Content;
            Ui.Box("Art - Panel", c, 0, 64, 720, 1076, Palette.Cream, 56f, 6f);
            Header(c, 91.5f, 537, Palette.Pink, "REMOVE ADS");
            CloseButton(c, 650, 24, art, () => onClose?.Invoke());
            Ui.Box("Shape - Item Slot", c, 160, 174, 400, 400, Palette.Lilac, 52f, 5f);
            sign = Ui.CenterRect("Art - No Ads Sign", c, 361.467f, 353.467f, 182f, 182f);
            Ui.Img("Art", sign, -4.386f, -4.386f, flow.adsSign, 190.771f, 190.771f);
            signRest = sign.anchoredPosition;
            lettering = Ui.CenterRect("Text - ADS", c, 362.067f, 457.603f, 214.135f, 91.205f);
            Ui.Img("Art", lettering, 5.947f, 3.608f, flow.adsLettering, 201.371f, 89.216f);
            letteringRest = lettering.anchoredPosition;

            Ui.ImgCentered("Benefit 1", c, 106, 654, flow.benefitRequired);
            Ui.Text("Text", c, "Remove required ads", 166, 629.5f, 520, TextStyles.SemiBold, 44, Palette.Ink, 0f, 1.25f).textWrappingMode = TextWrappingModes.NoWrap;
            Ui.ImgCentered("Benefit 2", c, 106, 754, flow.benefitBanner);
            Ui.Text("Text", c, "Remove bottom banner ads", 166, 729.5f, 540, TextStyles.SemiBold, 44, Palette.Ink, 0f, 1.25f).textWrappingMode = TextWrappingModes.NoWrap;
            Ui.ImgCentered("Benefit 3", c, 106, 854, flow.benefitReward);
            Ui.Text("Text", c, "Keep optional ads for rewards", 166, 832, 500, TextStyles.SemiBold, 44, Palette.Ink, 0f, 1.25f);

            var buy = Ui.Box("Button - 99", c, 130, 964, 460, 112, Palette.Lime, 56f, 5f, 9f, 0.16f);
            IdlePulse.Attach(Tween.CenterPivot(buy.rectTransform).gameObject, IdlePulse.Primary); // GDD §8.4 motion chờ
            Ui.MakeButton(buy.gameObject, () => onBuy?.Invoke());
            // "₱" là Nunito (Fredoka không có glyph này), số 99 là Fredoka — như Figma
            var peso = Ui.Text("Peso", buy.transform, "₱", 196, 27.5f, 70, TextStyles.NunitoBold, 54.58f, Palette.White, 3.2f, 1.05f);
            var num = Ui.Text("Price", buy.transform, "99", 224, 27.5f, 120, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f);
            peso.textWrappingMode = num.textWrappingMode = TextWrappingModes.NoWrap;
        }

        public void Show(Action buy, Action close)
        {
            onBuy = buy;
            onClose = close;
            openedAt = Time.unscaledTime;
            PoseIcon(0f);
            Open();
        }

        void Update()
        {
            if (IsOpen) PoseIcon(Mathf.Repeat(Time.unscaledTime - openedAt, IconCycle));
        }

        void PoseIcon(float t)
        {
            sign.anchoredPosition = signRest - Vector2.up * MotionLibrary.Track(Frame, SignLayer, "TRANSLATION_Y").S(t, 0f);
            sign.localRotation = Quaternion.AngleAxis(MotionLibrary.Track(Frame, SignLayer, "ROTATION").S(t, 0f), Vector3.forward);
            lettering.anchoredPosition = letteringRest - Vector2.up * MotionLibrary.Track(Frame, LetteringLayer, "TRANSLATION_Y").S(t, 0f);
            lettering.localScale = new Vector3(
                MotionLibrary.Track(Frame, LetteringLayer, "SCALE_X").S(t, 1f),
                MotionLibrary.Track(Frame, LetteringLayer, "SCALE_Y").S(t, 1f), 1f);
        }
    }
}
