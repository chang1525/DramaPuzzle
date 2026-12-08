using System;
using System.Collections;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>
    /// Popup Quit (Figma 276:20418 "QUIT LEVEL?"): bấm Home trong Gameplay. STAY / X = ở lại; QUIT = bỏ lượt (mất 1 vé "message") về Main.
    /// Toạ độ trong khung 770×780 tại (180, 768).
    /// </summary>
    public sealed class QuitPopup : PopupBase
    {
        [SerializeField, HideInInspector] RectTransform heartGroup, halfLeft, halfRight;
        Action onStay, onQuit;

        public static QuitPopup Build(Transform parent, GameplayArt art, FlowArt flow)
        {
            var go = new GameObject("Popup - Quit", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<QuitPopup>();
            p.CreateUi(art, flow);
            go.SetActive(false);
            return p;
        }

        void CreateUi(GameplayArt art, FlowArt flow)
        {
            BuildFrame(180, 768, 770, 780);
            var c = Content;
            Ui.Box("Art - Panel", c, 0, 64, 720, 716, Palette.Cream, 56f, 6f);
            var header = Ui.Box("Popup Header", c, 93.5f, 18.5f, 533, 121, Palette.Pink, 200f, 6f, 9f, 0.16f);
            Ui.Text("Title", header.transform, "QUIT LEVEL?", 266.5f, 26, 533, TextStyles.Bold, 62, Palette.White, 5f, 1.05f, center: true);

            CloseButton(c, 650, 24, art, () => onStay?.Invoke());

            Ui.Box("Shape - Item Slot", c, 215, 184, 290, 290, Palette.Lilac, 52f, 5f);
            // Icon - Message (284:359): bong bóng + Art - Broken Heart (325:5433: hai nửa 325:5434 / 325:5438 đung đưa, cả tim nhấp nhô)
            Ui.ImgCentered("Bubble - Lives", c, 360.04f, 327.38f, art.quitBubble, 206.68f, 174.76f);
            heartGroup = Ui.Rect("Art - Broken Heart", c, 297f, 284f, 125.6f, 89.97f);
            halfLeft = Ui.ImgCentered("Half - Left", heartGroup, LeftPivot.x, LeftPivot.y, art.quitHalfLeft, 100f, 120f).rectTransform;
            halfRight = Ui.ImgCentered("Half - Right", heartGroup, RightPivot.x, RightPivot.y, art.quitHalfRight, 100f, 120f).rectTransform;

            var cost = Ui.CenterRect("Badge - Cost", c, 486.6f, 446.6f, 132, 112, -8f);
            Ui.Box("Background", cost, 0, 0, 132, 112, Palette.Hot, 30f, 6f);
            var costText = Ui.CenterRect("Cost Text", c, 486.8f, 444.7f, 90, 88, -8f);
            var t = Ui.Text("Amount", costText, "-1", 45, 3, 90, TextStyles.Bold, 76, Palette.White, 4.5f, 1.05f, center: true);
            t.textWrappingMode = TextWrappingModes.NoWrap;

            Ui.Text("Text - Body", c, "You will lose <color=#E23070>1 message</color>!", 360, 510, 700, TextStyles.SemiBold, 46, Palette.Ink, 0f, 1.25f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;

            var stay = Ui.Box("Button - STAY", c, 60, 604, 280, 112, Palette.Lime, 56f, 5f, 9f, 0.16f);
            IdlePulse.Attach(Tween.CenterPivot(stay.rectTransform).gameObject, IdlePulse.Primary); // GDD §8.4 motion chờ
            Ui.MakeButton(stay.gameObject, () => onStay?.Invoke(), tapSound: false);
            Ui.Text("Label", stay.transform, "STAY", 77, 27.5f, 190, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f)
                .textWrappingMode = TextWrappingModes.NoWrap;
            var quit = Ui.Box("Button - QUIT", c, 380, 604, 280, 112, Palette.Hot, 56f, 5f, 9f, 0.16f);
            Ui.MakeButton(quit.gameObject, () => onQuit?.Invoke(), tapSound: false);
            Ui.Text("Label", quit.transform, "QUIT", 77, 27.5f, 190, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f)
                .textWrappingMode = TextWrappingModes.NoWrap;
        }

        public void Show(Action stay, Action quit)
        {
            onStay = stay; onQuit = quit;
            Open();
            StartCoroutine(HeartMotion());
        }

        // timeline 4 s của Figma: 2 nửa tim đung đưa ±3° (ngược chiều nhau), cả tim nhấp nhô 5 px; lặp liên tục không giật
        static readonly Vector2 LeftPivot = new Vector2(31.38f, 46.34f), RightPivot = new Vector2(93.43f, 43.76f);
        static readonly System.Func<float, float> EIO = Tween.CssEaseInOut;

        IEnumerator HeartMotion()
        {
            float t = 0f;
            while (true)
            {
                HeartPose(t);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        public void HeartPose(float t)
        {
            float rot = t < 1.2f ? Tween.Keys(t, new[] { 0f, 0.5f, 1.2f }, new[] { 0f, 0f, -3f }, new[] { null, EIO })
                                 : Tween.Keys(Mathf.Repeat(t - 1.2f, 1.4f), new[] { 0f, 0.7f, 1.4f }, new[] { -3f, 3f, -3f }, new[] { EIO, EIO });
            float bob = t < 0.5f ? 0f : Tween.Keys(Mathf.Repeat(t - 0.5f, 1.5f), new[] { 0f, 0.75f, 1.5f }, new[] { 0f, 5f, 0f }, new[] { EIO, EIO });
            halfLeft.localRotation = Quaternion.Euler(0, 0, -rot);
            halfRight.localRotation = Quaternion.Euler(0, 0, rot);
            heartGroup.anchoredPosition = new Vector2(297f, -284f + bob);
        }
    }
}
