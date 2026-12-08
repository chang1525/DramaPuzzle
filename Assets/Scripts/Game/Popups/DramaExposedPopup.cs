using System;
using System.Collections;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>
    /// Victory/Ending một popup "Drama Exposed" bản B1 Post (Figma 469:2). Toạ độ trong khung nội dung 860×1333 tại (110,619).
    /// Ảnh ending, câu ending, CTA lấy từ level; thưởng theo difficulty (Let it go / Expose qua Rewarded).
    /// Motion đúng timeline 4 s của Figma (get_motion_context): phần vào chỉ chạy một lần; 6 tim bay liên tục (Liked đỏ giữ nguyên), x2 + nút thưởng lặp mỗi 4 s.
    /// </summary>
    public sealed class DramaExposedPopup : PopupBase
    {
        [SerializeField, HideInInspector] TextMeshProUGUI epTag, quote, cta, rewardBig, rewardSmall;
        [SerializeField, HideInInspector] RoundedBox photo;
        [SerializeField, HideInInspector] RectTransform bigAmountGroup, smallAmountGroup;
        [SerializeField, HideInInspector] RectTransform bigCoin, smallCoin;
        [SerializeField, HideInInspector] RectTransform liked, omg, x2, rewardButton, photoReveal, verified;
        [SerializeField, HideInInspector] CanvasGroup photoGroup;
        [SerializeField, HideInInspector] Image likedImage;
        [SerializeField, HideInInspector] RectTransform[] hearts;
        [SerializeField, HideInInspector] Image[] heartImages;
        [SerializeField, HideInInspector] CoinClaimHud hud;
        [SerializeField, HideInInspector] RectTransform letItGoButton;
        [SerializeField, HideInInspector] ButtonPressJuice letItGoJuice;
        Action onExpose, onLetItGo, onMessages;
        Func<(int gold, int tickets, string timer)> hudInfo;
        float nextHudRefresh;

        /// <summary>Đang chạy xu bay: khoá mọi nút của popup.</summary>
        public bool IsClaiming { get; private set; }

        const float Loop = 4f;
        const float RewardCtaSize = 50f, ReplayCtaSize = 58f, CtaSingleLineMin = 40f;
        const float BigAmountLeft = 230f, BigDigitsWidth = 52f, BigCoinGap = 8f;
        const float SmallAmountLeft = 378.032f, SmallDigitsWidth = 46f, SmallCoinGap = 10f;
        static readonly Func<float, float> EO = Tween.CssEaseOut, EIO = Tween.CssEaseInOut;

        // Hộp node FX - Heart (left, top, w, h) trong khung 860×1333; ảnh SVG lớn hơn hộp 10% (viền ngoài).
        static readonly float[][] HeartBox =
        {
            new[] { 104f, 731f, 27f, 24.3f }, new[] { 118f, 731f, 34.2f, 30.8f }, new[] { 104f, 731f, 41.4f, 37.2f },
            new[] { 118f, 731f, 26.9f, 24.3f }, new[] { 104f, 731f, 34.1f, 30.8f }, new[] { 118f, 731f, 41.4f, 37.2f },
        };
        static readonly float[] HeartDx = { -20f, 26f, -32f, 38f, -44f, 50f };

        public static DramaExposedPopup Build(Transform parent, GameplayArt art)
        {
            var go = new GameObject("Popup - Drama Exposed", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<DramaExposedPopup>();
            p.Create(art);
            go.SetActive(false);
            return p;
        }

        void Create(GameplayArt art)
        {
            BuildFrame(110, 619, 860, 1333);
            hud = CoinClaimHud.Build(Root, 1, art, () => { if (!IsClaiming) onMessages?.Invoke(); });
            var c = Content;
            Ui.Box("Art - Panel", c, 0, 0, 860, 1170, Palette.Cream, 60f, 6f);
            Ui.Img("Avatar", c, 42, 39, art.avatarGirl, 96, 96);
            Ui.Text("Title", c, "DRAMA EXPOSED!", 335.5f, 64, 420, TextStyles.Bold, 44, Palette.Ink, 0f, 1.05f, center: true);
            verified = Tween.CenterPivot(Ui.Img("Verified", c, 525, 68, art.iconVerified).rectTransform);
            epTag = Ui.Text("Tag - Episode", c, "EP.01", 731.5f, 53, 220, TextStyles.Bold, 64, Palette.White, 3.5f, 1.05f, center: true);

            // Photo - Reveal (469:10): khung + ảnh cùng mờ/zoom khi lộ
            photoReveal = Tween.CenterPivot(Ui.Rect("Photo - Reveal", c, 90, 151, 680, 540));
            photoGroup = photoReveal.gameObject.AddComponent<CanvasGroup>();
            Ui.Box("Background", photoReveal, 0, 0, 680, 540, Palette.White, 48f, 5f);
            photo = Ui.Box("Slot - Reveal 4x3", photoReveal, 24, 24, 632, 492, Palette.White, 30f);

            // Like (viền) + Liked (đỏ, hiện bằng pop) cùng toạ độ 66×60
            Ui.Img("Icon - Like", c, 87, 716, art.iconLike, 66, 60);
            likedImage = Ui.Img("Icon - Liked", c, 87, 716, art.iconLiked, 66, 60);
            liked = Tween.CenterPivot(likedImage.rectTransform);
            Ui.Img("Icon - Comment", c, 187, 716, art.iconComment);
            Ui.Img("Icon - Share", c, 287, 716, art.iconShare);
            omg = Tween.CenterPivot(Ui.Img("Deco - Reaction", c, 586, 689, art.decoOmg).rectTransform);

            quote = Ui.Text("Text - Ending", c, "", 90, 797, 680, TextStyles.SemiBold, 42, Palette.Ink, 0f, 1.25f, h: 110);

            // Nút thưởng lớn (Expose Drama qua Rewarded)
            var btn = Ui.Box("Button - Reward", c, 120, 951, 620, 160, Palette.Lime, 80f, 5f, 10f, 0.16f);
            rewardButton = Tween.CenterPivot((RectTransform)btn.transform);
            Ui.MakeButton(btn.gameObject, () => { if (!IsClaiming) onExpose?.Invoke(); });
            IdlePulse.Attach(btn.gameObject, IdlePulse.Strong); // thay nhịp riêng 1.04 bằng IdlePulse chung (GDD §8.4)
            var ctaRect = Ui.CenterRect("Label", btn.transform, 310f, 54f, 420f, 74f);
            cta = TextStyles.Apply(ctaRect.gameObject.AddComponent<TextMeshProUGUI>(), TextStyles.Bold, RewardCtaSize, Palette.White, 4.5f);
            cta.alignment = TextAlignmentOptions.MidlineGeoAligned;
            cta.overflowMode = TextOverflowModes.Truncate;
            bigAmountGroup = Ui.Rect("Reward Amount", btn.transform, BigAmountLeft, 81f, 143.54f, 82.613f);
            rewardBig = Ui.Text("Amount", bigAmountGroup, "40", 0f, 17.307f, BigDigitsWidth, TextStyles.Bold, 46f, Palette.White, 4f, 1.05f);
            rewardBig.textWrappingMode = TextWrappingModes.NoWrap;
            bigCoin = Ui.Img("Icon / Coin Face", bigAmountGroup, BigDigitsWidth + BigCoinGap, 0f, art.coinFace, 83.54f, 82.613f).rectTransform;

            Ui.Img("Icon / Video Ad", c, 88, 899, art.videoAdTilted);
            x2 = Tween.CenterPivot(Ui.Img("Badge - Double Reward", c, 649, 892, art.badgeX2).rectTransform);

            // Let it go (469:53): cả cụm co giãn quanh tâm lúc bấm nhận (695:64); toạ độ con = toạ độ cũ − (260, 1189)
            letItGoButton = Tween.CenterPivot(Ui.Rect("Button - Let It Go", c, 260, 1189, 340, 144));
            var letItGoHit = Hit(letItGoButton, 0, 0, 340, 144, () => { if (!IsClaiming) onLetItGo?.Invoke(); }, tapSound: false);
            var letItGoText = Ui.Text("Let it go", letItGoButton, "Let it go....", 170, 22, 340, TextStyles.Bold, 40, Palette.Cream, 3f, 1.1f, center: true);
            smallAmountGroup = Ui.Rect("Let it go Amount", letItGoButton, SmallAmountLeft - 260f, 66f, 112.629f, 56f);
            letItGoJuice = ButtonPressJuice.Attach(letItGoHit.gameObject, new[] { letItGoText.rectTransform, smallAmountGroup }, false);
            rewardSmall = Ui.Text("Amount", smallAmountGroup, "20", SmallDigitsWidth * 0.5f, 6f, SmallDigitsWidth,
                TextStyles.Bold, 40f, Palette.Cream, 3f, 1.1f, center: true);
            rewardSmall.textWrappingMode = TextWrappingModes.NoWrap;
            smallCoin = Ui.Img("Icon - Coin", smallAmountGroup, SmallDigitsWidth + SmallCoinGap, 0f, art.coinFace, 56.629f, 56f).rectTransform;

            // FX - Floating Hearts: 6 tim (470:21…470:126) xuất phát sau icon Liked, trên cùng mọi thứ
            hearts = new RectTransform[6]; heartImages = new Image[6];
            for (int i = 0; i < 6; i++)
            {
                var b = HeartBox[i];
                var im = Ui.ImgCentered("FX - Heart " + (i + 1), c, b[0] + b[2] / 2f, b[1] + b[3] / 2f, art.fxHearts != null && art.fxHearts.Length > i ? art.fxHearts[i] : null, b[2] * 1.1f, b[3] * 1.1f);
                im.color = new Color(1, 1, 1, 0);
                heartImages[i] = im; hearts[i] = im.rectTransform;
            }
            hud.BuildFxLayer(Root);
        }

        public void Show(int episode, Sprite ending, string endingText, string ctaText, int letItGoGold, int exposeGold, Action expose, Action letItGo,
            Func<(int gold, int tickets, string timer)> info, Action messages)
        {
            onExpose = expose; onLetItGo = letItGo; onMessages = messages; hudInfo = info;
            IsClaiming = false;
            hud.ResetState();
            RefreshHud();
            rewardButton.localScale = letItGoButton.localScale = Vector3.one;
            if (rewardButton.TryGetComponent(out IdlePulse pulse)) pulse.enabled = true;
            // có thưởng: nút nhún theo timeline nhận xu của Figma; replay: giữ nhún bấm chung
            if (letItGoJuice != null) letItGoJuice.enabled = letItGoGold <= 0;
            epTag.text = $"EP.{episode:00}";
            photo.Image = ending != null ? ending.texture : null;
            quote.text = endingText;
            LayoutCta(ctaText, exposeGold > 0);
            LayoutAmount(bigAmountGroup, rewardBig, bigCoin, exposeGold, "40", BigAmountLeft, BigDigitsWidth, BigCoinGap);
            LayoutAmount(smallAmountGroup, rewardSmall, smallCoin, letItGoGold, "20", SmallAmountLeft - 260f, SmallDigitsWidth, SmallCoinGap);
            Open();
            StartCoroutine(Timeline());
        }

        void RefreshHud()
        {
            if (hudInfo == null) return;
            var i = hudInfo();
            hud.SetInfo(i.gold, i.tickets, i.timer);
            nextHudRefresh = Time.unscaledTime + 0.5f;
        }

        /// <summary>Chạy hiệu ứng nhận xu rồi gọi <paramref name="done"/>. <paramref name="startGold"/> = số dư trước khi cộng.</summary>
        public void PlayClaim(bool expose, int gold, int startGold, Action done)
        {
            if (IsClaiming) return;
            IsClaiming = true;
            var button = expose ? rewardButton : letItGoButton;
            if (expose && button.TryGetComponent(out IdlePulse pulse)) pulse.enabled = false;
            button.localScale = Vector3.one;
            var motion = hud.Begin(gold, startGold, expose ? CoinClaimMotion.ExposeSeed : CoinClaimMotion.LetItGoSeed,
                expose ? bigCoin : smallCoin);
            StartCoroutine(Claim(button, motion, done));
        }

        IEnumerator Claim(RectTransform button, CoinClaimMotion motion, Action done)
        {
            float duration = (float)motion.Duration;
            int shown = motion.Balance(0, out _), landed = 0;
            yield return MotionLibrary.Play(0f, duration, t =>
            {
                hud.Pose(t);
                int now = motion.Balance(t, out _);
                if (now != shown) { shown = now; DramaPuzzle.Game.Audio.GameAudio.CoinLanded(landed++); }
                button.localScale = Vector3.one * (float)motion.Button.Sample(t);
            });
            done?.Invoke();
        }

        void LayoutCta(string title, bool hasReward)
        {
            cta.text = string.IsNullOrWhiteSpace(title) ? "EXPOSE DRAMA" : title.Trim().ToUpperInvariant();
            var rect = cta.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, hasReward ? -54f : -80f);

            // Giữ một dòng khi đủ chỗ, cho câu dài hơn xuống dòng trong vùng chữ.
            cta.enableAutoSizing = false;
            cta.fontSize = CtaSingleLineMin;
            cta.textWrappingMode = TextWrappingModes.NoWrap;
            bool needsWrap = cta.GetPreferredValues(cta.text, Mathf.Infinity, Mathf.Infinity).x > rect.rect.width;
            if (needsWrap) cta.textWrappingMode = TextWrappingModes.Normal;
            cta.fontSizeMin = needsWrap ? 18f : CtaSingleLineMin;
            cta.fontSizeMax = hasReward ? RewardCtaSize : ReplayCtaSize;
            cta.enableAutoSizing = true;
        }

        // ---------------------------------------------------------------- vào popup (Popup Content 469:4)
        protected override float OpenDuration => 0.4f;
        protected override bool SilentOpen => true; // đã có fanfare chiến thắng

        protected override void OpenPose(float t)
        {
            // translateY 260 → 0 trong 0,38 s (cubic-bezier 0.45,1.45,0.8,1 — vọt nhẹ), opacity 0 → 1 trong 0,15 s ease-out
            float k = t >= 0.38f ? 1f : Tween.Overshoot(Mathf.Clamp01(t / 0.38f));
            Content.anchoredPosition = ContentBase + new Vector2(0f, -260f * (1f - k));
            ContentGroup.alpha = EO(Mathf.Clamp01(t / 0.15f));
        }

        // ---------------------------------------------------------------- timeline 4 s của Figma
        static readonly float[] PhotoAT = { 0f, 0.35f, 0.7f }, PhotoAV = { 0.2f, 0.2f, 1f };
        static readonly float[] PhotoST = { 0f, 0.35f, 0.75f }, PhotoSV = { 1.04f, 1.04f, 1f };
        static readonly float[] VerT = { 0f, 0.5f, 0.66f, 0.78f }, VerV = { 0f, 0f, 1.25f, 1f };
        static readonly float[] LikeAT = { 0f, 0.95f, 1.0f }, LikeAV = { 0f, 0f, 1f };
        static readonly float[] LikeST = { 0.95f, 1.12f, 1.28f }, LikeSV = { 0.6f, 1.3f, 1f };
        static readonly float[] OmgT = { 0f, 1.3f, 1.48f, 1.6f }, OmgV = { 0f, 0f, 1.12f, 1f };
        // x2 lắc (độ CSS, dương = cùng chiều kim đồng hồ): 1,5 s và 3,0 s
        static readonly float[] BadgeT = { 0f, 1.5f, 1.57f, 1.64f, 1.71f, 1.8f, 3.0f, 3.07f, 3.14f, 3.21f, 3.3f, 4f };
        static readonly float[] BadgeV = { 0f, 0f, -9f, 8f, -5f, 0f, 0f, -9f, 8f, -5f, 0f, 0f };
        static readonly float[] HeartAT = { 0f, 0.08f, 0.7f, 1.1f }, HeartAV = { 0f, 1f, 1f, 0f };
        static readonly float[] HeartST = { 0f, 0.25f, 0.4f }, HeartSV = { 0.4f, 1.1f, 1f };
        static readonly float[] HeartXT = { 0f, 0.55f, 1.1f };

        IEnumerator Timeline()
        {
            float t = 0f;
            Pose(0f);
            while (true)
            {
                t += Time.unscaledDeltaTime;
                Pose(t);
                if (Time.unscaledTime >= nextHudRefresh) RefreshHud();
                yield return null;
            }
        }

        /// <summary>Đặt toàn bộ tư thế tại t giây kể từ lúc mở (public để test/chụp ảnh theo thời gian).</summary>
        public void Pose(float t)
        {
            float p = Mathf.Repeat(t, Loop);
            hud.PoseEntrance(t);
            // một lần
            photoGroup.alpha = Tween.Keys(t, PhotoAT, PhotoAV, new[] { null, EIO });
            photoReveal.localScale = Vector3.one * Tween.Keys(t, PhotoST, PhotoSV, new[] { null, EIO });
            verified.localScale = Vector3.one * Tween.Keys(t, VerT, VerV, new[] { null, EO, EIO });
            omg.localScale = Vector3.one * Tween.Keys(t, OmgT, OmgV, new[] { null, EO, EIO });
            // lặp mỗi 4 s
            // Liked chỉ pop MỘT lần rồi đỏ mãi (không reset về viền trắng); tim thì bay liên tục
            float la = Tween.Keys(t, LikeAT, LikeAV, new[] { null, EIO });
            likedImage.color = new Color(1, 1, 1, la);
            liked.localScale = Vector3.one * (t < 0.95f ? 1f : Tween.Keys(t, LikeST, LikeSV, new[] { EO, EIO }));
            x2.localRotation = Quaternion.Euler(0, 0, -Tween.Keys(p, BadgeT, BadgeV, new[] { null, EIO, EIO, EIO, EIO, null, EIO, EIO, EIO, EIO, null }));
            for (int i = 0; i < 6; i++) PoseHeart(i, t);
        }

        /// <summary>Mỗi tim lặp lại sau 1,92 s (= 6 tim × 0,32 s) nên luôn có tim đang bay, không dừng/không quay về chỗ cũ.</summary>
        void PoseHeart(int i, float t)
        {
            float start = 1.1f + 0.32f * i;
            float u = t < start ? -1f : Mathf.Repeat(t - start, 1.92f);
            var img = heartImages[i];
            if (u < 0f || u > 1.1f) { img.color = new Color(1, 1, 1, 0); return; }
            float x1 = HeartDx[i], rise = 260f + 20f * i;
            float a = Tween.Keys(u, HeartAT, HeartAV, new[] { EIO, null, EIO });
            float s = Tween.Keys(u, HeartST, HeartSV, new[] { EO, EIO });
            float x = Tween.Keys(u, HeartXT, new[] { 0f, x1, -x1 / 2f }, new[] { EIO, EIO });
            float y = rise * EO(u / 1.1f);
            var b = HeartBox[i];
            var rt = hearts[i];
            rt.anchoredPosition = new Vector2(b[0] + b[2] / 2f + x, -(b[1] + b[3] / 2f) + y);
            rt.localScale = Vector3.one * s;
            img.color = new Color(1, 1, 1, a);
        }

        /// <summary>Giữ tâm hàng thưởng theo Figma khi bề rộng số thay đổi.</summary>
        static void LayoutAmount(RectTransform group, TextMeshProUGUI amount, RectTransform coin, int gold,
            string reference, float referenceLeft, float referenceWidth, float gap)
        {
            group.gameObject.SetActive(gold > 0);
            if (gold <= 0) return;
            amount.text = gold.ToString();
            float extraWidth = amount.GetPreferredValues(amount.text).x - amount.GetPreferredValues(reference).x;
            float textWidth = referenceWidth + extraWidth;
            group.anchoredPosition = new Vector2(referenceLeft - extraWidth * 0.5f, group.anchoredPosition.y);
            group.sizeDelta = new Vector2(textWidth + gap + coin.sizeDelta.x, group.sizeDelta.y);
            amount.rectTransform.sizeDelta = new Vector2(textWidth, amount.rectTransform.sizeDelta.y);
            coin.anchoredPosition = new Vector2(textWidth + gap, coin.anchoredPosition.y);
        }
    }
}
