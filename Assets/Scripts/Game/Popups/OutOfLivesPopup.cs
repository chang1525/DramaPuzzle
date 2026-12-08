using System;
using System.Collections;
using DramaPuzzle.Game.Audio;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>
    /// Out of Lives (Figma 276:21061 đủ Gold / 276:21006 thiếu Gold). Toạ độ trong khung 830×1014 tại (150,681).
    /// GET +2 = Rewarded giả lập, 450 = Continue bằng Gold, NO THANKS / X = No Thanks (GDD §4.1).
    /// </summary>
    public sealed class OutOfLivesPopup : PopupBase
    {
        protected override bool SilentOpen => true; // đã có nhạc thua + tim vỡ
        const float LowExtra = 22f; // biến thể thiếu Gold: panel cao thêm 44, nội dung dời lên/xuống 22 (đo từ ảnh)
        [SerializeField, HideInInspector] RoundedBox panel;
        [SerializeField, HideInInspector] RectTransform top, buttons, noThanks;
        [SerializeField, HideInInspector] CanvasGroup goldButton;
        [SerializeField, HideInInspector] GameObject goldVeil;
        [SerializeField, HideInInspector] GameObject notEnough;
        [SerializeField, HideInInspector] RectTransform heartGroup, halfLeft, halfRight;
        [SerializeField, HideInInspector] UnityEngine.UI.Image redLeft, redRight;
        Action onAd, onGold, onNoThanks;

        public static OutOfLivesPopup Build(Transform parent, GameplayArt art)
        {
            var go = new GameObject("Popup - Out of Lives", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<OutOfLivesPopup>();
            p.Create(art);
            go.SetActive(false);
            return p;
        }

        void Create(GameplayArt art)
        {
            BuildFrame(150, 681, 830, 1014);
            var c = Content;
            panel = Ui.Box("Art - Panel", c, 0, 64, 780, 816, Palette.Cream, 56f, 6f);
            top = Ui.Rect("Top", c, 0, 0, 830, 700);
            var header = Ui.Box("Popup Header", top, 114.5f, 18.5f, 551, 121, Palette.Hot, 200f, 6f, 9f, 0.16f);
            Ui.Text("Title", header.transform, "OUT OF LIVES", 275.5f, 26, 551, TextStyles.Bold, 62, Palette.White, 5f, 1.05f, center: true);
            CloseButton(top, 710, 24, art, () => onNoThanks?.Invoke());

            Ui.Box("Shape - Item Slot", top, 240, 184, 300, 300, Palette.Lilac, 52f, 5f);
            // Art - Broken Heart (327:37): hai nửa tim (327:27 / 327:31) ép sát nhau, bật ra ở 0,9 s rồi lắc nhẹ
            heartGroup = Tween.CenterPivot(Ui.Rect("Art - Broken Heart", top, 279, 268, 220, 157));
            halfLeft = Ui.ImgCentered("Half - Left", heartGroup, LeftPivot.x, LeftPivot.y, art.brokenHalfLeft).rectTransform;
            halfRight = Ui.ImgCentered("Half - Right", heartGroup, RightPivot.x, RightPivot.y, art.brokenHalfRight).rectTransform;
            // Figma 327:28 / 327:32: ban đầu tim ĐỎ (#FF5C8A / #FF3D72), từ 0,95 s đổi dần sang xám (#B4A9B0 / #9D9199) trong 0,4 s
            redLeft = Ui.Img("Fill - Red", halfLeft, 0, 0, art.brokenHalfLeftRed);
            redRight = Ui.Img("Fill - Red", halfRight, 0, 0, art.brokenHalfRightRed);
            var badge = Ui.Box("Badge - Refill Amount", top, 299.5f, 504, 181, 76.83f, Palette.Pink, 40f, 5f);
            Ui.Text("Amount", badge.transform, "+2", 33, 13.42f, 80, TextStyles.Bold, 48, Palette.White, 4f, 1.05f);
            Ui.Img("Icon / Heart", badge.transform, 94, 13, art.iconHeartSmall);
            Ui.Text("Text - Body", top, "Refill your lives and play on!", 390, 610, 760, TextStyles.SemiBold, 46, Palette.Ink, 0f, 1.25f, center: true);

            buttons = Ui.Rect("Buttons", c, 0, 704, 830, 160);
            var ad = Ui.Box("Button - GET +2", buttons, 50, 0, 330, 112, Palette.Lime, 56f, 5f, 9f, 0.16f);
            Ui.MakeButton(ad.gameObject, () => onAd?.Invoke());
            Ui.Img("Icon / Video Ad", ad.transform, 36.5f - 3f, 22.53f - 3f, art.iconVideoAd);
            Ui.Text("Label", ad.transform, "GET +2", 115.5f, 25.5f, 220, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f);
            var gold = Ui.Box("Button - 450", buttons, 404, 0, 330, 112, Palette.Lemon, 56f, 5f, 9f, 0.16f);
            IdlePulse.Attach(Tween.CenterPivot(gold.rectTransform).gameObject, IdlePulse.Primary); // GDD §8.4 motion chờ
            goldButton = gold.gameObject.AddComponent<CanvasGroup>();
            Ui.MakeButton(gold.gameObject, () => onGold?.Invoke());
            Ui.Img("Icon", gold.transform, 63.33f, 5.91f, art.coinFace, 105.61f, 104.44f);
            Ui.Text("Label", gold.transform, "450", 160, 27.5f, 160, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f);
            // Mờ 45% kiểu Figma bằng lớp phủ kem 55% (alpha CanvasGroup làm viền chữ lộ xuyên qua mặt chữ)
            goldVeil = Ui.Box("Disabled Veil", gold.transform, 0, 0, 330, 112, Palette.WithAlpha(Palette.Cream, 0.55f), 56f).gameObject;
            var ne = Ui.Text("Text - Insufficient Coins", buttons, "NOT ENOUGH COINS", 404 + 165 + 8, 112 + 9, 330, TextStyles.NunitoBold, 32, Palette.NotEnough, 0f, 1.05f, center: true);
            ne.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            notEnough = ne.gameObject;

            noThanks = Ui.Rect("Button - No Thanks", c, 0, 870, 780, 144);
            Ui.MakeButton(noThanks.gameObject, () => onNoThanks?.Invoke(), tapSound: false);
            Ui.Text("Label", noThanks, "NO THANKS", 390, 46.5f, 600, TextStyles.Bold, 46, Palette.White, 3f, 1.1f, center: true);
        }

        public void Show(bool enoughGold, Action watchAd, Action payGold, Action noThanksAction)
        {
            onAd = watchAd; onGold = payGold; onNoThanks = noThanksAction;
            float e = enoughGold ? 0f : LowExtra;
            ((RectTransform)panel.transform).anchoredPosition = new Vector2(0, -(64 - e));
            ((RectTransform)panel.transform).sizeDelta = new Vector2(780, 816 + 2 * e);
            top.anchoredPosition = new Vector2(0, e);
            buttons.anchoredPosition = new Vector2(0, -(704 - e));
            noThanks.anchoredPosition = new Vector2(0, -(870 + e));
            goldVeil.SetActive(!enoughGold); // mờ 45% đo từ ảnh Figma 276:21006
            goldButton.interactable = enoughGold;
            notEnough.SetActive(!enoughGold);
            Open();
            StartCoroutine(HeartMotion());
        }

        // ---------------------------------------------------------------- motion tim vỡ (timeline 4 s của Figma)
        static readonly Vector2 LeftPivot = new Vector2(54f, 78f), RightPivot = new Vector2(165.5f, 73.5f);
        static readonly Func<float, float> EO = Tween.CssEaseOut, EIO = Tween.CssEaseInOut, OV = Tween.Overshoot;
        const float CrackAt = 0.9f;      // 22,5 % của 4 s: hai nửa bật ra
        const float CrackLead = 0.4f;    // tiếng HeartCrack có 0,4 s "căng" trước vết nứt chính → phát sớm hơn bấy nhiêu
        // nhóm: lắc 0,5–0,9 s rồi phồng nhịp 0,85–1,2 s
        static readonly float[] GrpRotT = { 0f, 0.5f, 0.56f, 0.62f, 0.68f, 0.76f, 0.9f, 4f }, GrpRotV = { 0f, 0f, -5f, 5f, -4f, 3f, 0f, 0f };
        static readonly float[] GrpScT = { 0f, 0.5f, 0.85f, 0.95f, 1.2f, 4f }, GrpScV = { 1f, 1f, 1.12f, 1.16f, 1f, 1f };
        // nửa trái (độ CSS, dương = cùng chiều kim đồng hồ): +9° (thẳng lại) → -4° → 0 rồi đung đưa ±3° chu kỳ 1,2 s
        static readonly float[] LRotT = { 0f, 0.9f, 1.12f, 1.3f }, LRotV = { 9f, 9f, -4f, 0f };
        static readonly float[] LTxT = { 0f, 0.9f, 1.12f, 1.3f }, LTxV = { 12f, 12f, -6f, 0f };
        static readonly float[] SwayT = { 0f, 0.6f, 1.2f }, SwayV = { -3f, 3f, -3f };

        IEnumerator HeartMotion()
        {
            float t = 0f;
            bool cracked = false;
            while (true)
            {
                if (!cracked && t >= CrackAt - CrackLead) { cracked = true; AudioManager.Play(Sfx.HeartCrack); }
                HeartPose(t);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        public void HeartPose(float t)
        {
            heartGroup.localRotation = Quaternion.Euler(0, 0, -Tween.Keys(t, GrpRotT, GrpRotV, new[] { null, EIO, EIO, EIO, EIO, EIO, null }));
            heartGroup.localScale = Vector3.one * Tween.Keys(t, GrpScT, GrpScV, new[] { null, EO, EO, EIO, null });
            float rot, tx;
            if (t < 1.3f)
            {
                rot = Tween.Keys(t, LRotT, LRotV, new[] { null, OV, EIO });
                tx = Tween.Keys(t, LTxT, LTxV, new[] { null, OV, EIO });
            }
            else
            {
                float ph = Mathf.Repeat(t - 1.9f, 1.2f);
                rot = t < 1.9f ? Tween.Keys(t, new[] { 1.3f, 1.9f }, new[] { 0f, -3f }, new[] { EIO }) : Tween.Keys(ph, SwayT, SwayV, new[] { EIO, EIO });
                tx = 0f;
            }
            float red = 1f - EIO(Mathf.Clamp01((t - 0.95f) / 0.4f));
            redLeft.color = redRight.color = new Color(1, 1, 1, red);
            halfLeft.localRotation = Quaternion.Euler(0, 0, -rot);
            halfLeft.anchoredPosition = new Vector2(LeftPivot.x + tx, -LeftPivot.y);
            halfRight.localRotation = Quaternion.Euler(0, 0, rot);
            halfRight.anchoredPosition = new Vector2(RightPivot.x - tx, -RightPivot.y);
        }
    }
}
