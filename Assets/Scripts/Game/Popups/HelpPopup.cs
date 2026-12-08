using System;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>
    /// Character Help / Note Help (Figma 276:21158/21115, 276:21240/21199): hết lượt Help thì bấm nút Help ở Gameplay.
    /// GET +1 xem Rewarded, còn nút giá mua 3 lượt bằng Gold. Tọa độ và keyframe theo từng trạng thái Coins trong Figma.
    /// </summary>
    public sealed class HelpPopup : PopupBase
    {
        const float IconCycle = 4f;

        sealed class PopupMotion
        {
            public readonly string Frame, Dim, Content, Header, Close;
            public readonly string[] IconLayers;

            public PopupMotion(string frame, string dim, string content, string header, string close, params string[] iconLayers)
            {
                Frame = frame;
                Dim = dim;
                Content = content;
                Header = header;
                Close = close;
                IconLayers = iconLayers;
            }
        }

        static readonly PopupMotion CharacterEnough = new PopupMotion("276:21158", "337:62", "456:249", "284:488", "284:490",
            "425:193", "425:194", "463:280", "463:281");
        static readonly PopupMotion CharacterLow = new PopupMotion("276:21115", "337:61", "456:213", "284:476", "284:478",
            "425:183", "425:184", "463:198", "463:199");
        static readonly PopupMotion NoteEnough = new PopupMotion("276:21240", "337:64", "456:321", "284:512", "284:514",
            "425:210", "463:417", "463:419");
        static readonly PopupMotion NoteLow = new PopupMotion("276:21199", "337:63", "456:285", "284:500", "284:502",
            "425:198", "463:362", "463:364");

        static readonly Vector4[] SparkleRects =
        {
            new Vector4(464.051f, 260.093f, 52.855f, 55.666f),
            new Vector4(315.948f, 363.791f, 52.855f, 55.666f),
            new Vector4(315.502f, 271.474f, 31.713f, 33.399f),
            new Vector4(469.160f, 387.820f, 36.998f, 38.966f)
        };

        FlowArt flow;
        RectTransform panel, header, slot, closeVisual, closeHit, adButton, buyButton, priceCoin;
        RectTransform characterArt, noteArt, checkMask, pencil;
        readonly RectTransform[] sparkles = new RectTransform[SparkleRects.Length];
        TextMeshProUGUI characterTitle, noteTitle, body, price, notEnough;
        CanvasGroup priceButton;
        Action onAd, onBuy, onClose;
        Vector2 pencilRest;
        PopupMotion motion;
        bool character;
        float openedAt;

        protected override bool FitHeaderToPanel => false; // Help dùng panel 780 px và bề rộng header riêng của Figma.

        public static HelpPopup Build(Transform parent, GameplayArt art, FlowArt flow)
        {
            var go = new GameObject("Popup - Help", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<HelpPopup>();
            p.flow = flow;
            p.CreateUi(art);
            go.SetActive(false);
            return p;
        }

        void CreateUi(GameplayArt art)
        {
            BuildFrame(150, 779, 822, 783);
            var c = Content;
            panel = Ui.Box("Art - Panel", c, 0, 57, 780, 726, Palette.Cream, 56f, 6f).rectTransform;
            header = Tween.CenterPivot(Ui.Box("Popup Header", c, 76.5f, 11.5f, 627, 121, Palette.Lavender, 200f, 6f, 9f, 0.16f).rectTransform);
            characterTitle = Ui.Text("Title", header, "CHARACTER HELP", 313.5f, 31, 627, TextStyles.Bold, 56, Palette.White, 4.125f, 1.05f, center: true);
            noteTitle = Ui.Text("Title - Note", header, "NOTE HELP", 224.5f, 29, 449, TextStyles.Bold, 56, Palette.White, 5f, 1.05f, center: true);
            characterTitle.textWrappingMode = noteTitle.textWrappingMode = TextWrappingModes.NoWrap;
            closeVisual = Tween.CenterPivot(CloseButton(c, 702, 24, art, () => onClose?.Invoke()));
            closeHit = (RectTransform)c.Find("Hit Area");
            slot = Ui.Box("Shape - Item Slot", c, 250, 177, 280, 280, Palette.Lilac, 52f, 5f).rectTransform;
            BuildIcons(c);
            body = Ui.Text("Text", c, "Fill one empty spot for you!", 390, 487, 760, TextStyles.SemiBold, 46, Palette.Ink, 0f, 1.25f, center: true);
            body.textWrappingMode = TextWrappingModes.NoWrap;

            var ad = Ui.Box("Button - GET +1", c, 50, 607, 330, 112, Palette.Lime, 56f, 5f, 9f, 0.16f);
            adButton = ad.rectTransform;
            Ui.MakeButton(ad.gameObject, () => onAd?.Invoke());
            Ui.Img("Icon / Video Ad", ad.transform, 41.5f, 22.5f, art.iconVideoAd);
            Ui.Text("Label", ad.transform, "GET +1", 120.5f, 25.5f, 200, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f).textWrappingMode = TextWrappingModes.NoWrap;

            var buy = Ui.Box("Button - Price", c, 409, 607, 330, 112, Palette.Lemon, 56f, 5f, 9f, 0.16f);
            buyButton = buy.rectTransform;
            priceButton = buy.gameObject.AddComponent<CanvasGroup>();
            Ui.MakeButton(buy.gameObject, () => onBuy?.Invoke());
            priceCoin = Ui.Img("Icon", buy.transform, 7.83f, 5.91f, art.coinFace, 105.612f, 104.439f).rectTransform;
            price = Ui.Text("Label", buy.transform, "250 / +3", 104.5f, 27.5f, 215, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f);
            price.textWrappingMode = TextWrappingModes.NoWrap;
            notEnough = Ui.Text("Text - Insufficient Coins", c, "NOT ENOUGH COINS", 569, 734, 330, TextStyles.Bold, 34, Palette.NotEnough, 0f, 1f, center: true);
            notEnough.textWrappingMode = TextWrappingModes.NoWrap;
        }

        void BuildIcons(RectTransform parent)
        {
            characterArt = Ui.Rect("Character Icon", parent, 0, 0, 0, 0);
            Ui.Img("Character Card", characterArt, 307.105f, 218.088f, flow.helpReveal, 164, 198);
            for (int i = 0; i < sparkles.Length; i++)
            {
                var r = SparkleRects[i];
                sparkles[i] = Ui.ImgCentered("Sparkle " + (i + 1), characterArt, r.x, r.y, flow.helpCharacterSparkles[i], r.z, r.w).rectTransform;
            }

            noteArt = Ui.CenterRect("Note Icon", parent, 390f, 324f, 187.782f, 189.696f);
            Ui.Img("Note Sheet", noteArt, -4.076f, -4.076f, flow.helpNote, 162, 198);
            checkMask = Ui.Rect("Check Reveal", noteArt, 30.329f, 64.810f, 90.575f, 76.107f);
            checkMask.gameObject.AddComponent<RectMask2D>();
            Ui.Img("Check", checkMask, 2.713f, 2.713f, flow.helpNoteCheck, 85.148f, 70.680f);
            pencil = Ui.ImgCentered("Pencil", noteArt, 142.363f, 52.185f, flow.helpNotePencil, 97.825f, 103.342f).rectTransform;
            pencilRest = pencil.anchoredPosition;
        }

        public void Show(HintType type, bool enoughGold, Action watchAd, Action buyPack, Action close)
        {
            onAd = watchAd; onBuy = buyPack; onClose = close;
            character = type == HintType.Character;
            motion = character ? (enoughGold ? CharacterEnough : CharacterLow) : (enoughGold ? NoteEnough : NoteLow);
            Layout(enoughGold);
            characterTitle.gameObject.SetActive(character);
            noteTitle.gameObject.SetActive(!character);
            characterArt.gameObject.SetActive(character);
            noteArt.gameObject.SetActive(!character);
            body.text = character ? "Fill one empty spot for you!" : "Fill a whole clue for you!";
            price.text = (character ? EconomyConfig.CharacterHintPrice : EconomyConfig.NoteHintPrice) + " / +" + EconomyConfig.HintPackSize;
            notEnough.gameObject.SetActive(!enoughGold);
            priceButton.interactable = enoughGold;
            priceButton.alpha = enoughGold ? 1f : 0.45f;
            openedAt = Time.unscaledTime;
            PoseIcon(0f);
            Open();
        }

        void Layout(bool enoughGold)
        {
            bool standardLayout = character && enoughGold;
            float offset = standardLayout ? 0f : 7f;
            float top = character ? (enoughGold ? 779f : 753f) : (enoughGold ? 775f : 752f);
            float height = 783f + offset + (enoughGold ? 0f : character ? 44f : 46f);
            PlaceContent(150f, top, standardLayout ? 822f : 830f, height);
            panel.anchoredPosition = new Vector2(0, -(57f + offset));
            panel.sizeDelta = new Vector2(780f, height - 57f - offset);
            header.anchoredPosition = new Vector2(390f, -(72f + offset));
            header.sizeDelta = new Vector2(character ? 627f : 449f, 121f);
            closeVisual.anchoredPosition = new Vector2(standardLayout ? 750f : 758f, -72f);
            closeHit.anchoredPosition = new Vector2(standardLayout ? 678f : 686f, 0f);
            slot.anchoredPosition = new Vector2(250f, -(177f + offset));
            characterArt.anchoredPosition = new Vector2(0f, -offset);
            body.rectTransform.anchoredPosition = new Vector2(10f, -(487f + offset + TextStyles.TopOffset(TextStyles.SemiBold, 46f, 1.25f)));
            adButton.anchoredPosition = new Vector2(50f, -(607f + offset));
            float buyX = character ? (enoughGold ? 409f : 404f) : (enoughGold ? 402f : 407f);
            buyButton.anchoredPosition = new Vector2(buyX, -(607f + offset));
            priceCoin.anchoredPosition = new Vector2(character ? 7.83f : 6.33f, -5.91f);
            var pricePosition = price.rectTransform.anchoredPosition;
            price.rectTransform.anchoredPosition = new Vector2(character ? 104.5f : 103f, pricePosition.y);
            float notEnoughTop = character ? 734f : 736f;
            notEnough.rectTransform.anchoredPosition = new Vector2(buyX, -(notEnoughTop + TextStyles.TopOffset(TextStyles.Bold, 34f, 1f)));
        }

        protected override float OpeningDimAlpha(float t) =>
            (float)(MotionLibrary.Track(motion.Frame, motion.Dim, "OPACITY")?.Sample(t) ?? base.OpeningDimAlpha(t));

        protected override float OpeningHeaderScale(float t) =>
            (float)(MotionLibrary.Track(motion.Frame, motion.Header, "SCALE_XY")?.Sample(t) ?? base.OpeningHeaderScale(t));

        protected override void OpenPose(float t)
        {
            Content.localScale = Vector3.one * Sample(motion.Content, "SCALE_XY", t, 1f);
            ContentGroup.alpha = Sample(motion.Content, "OPACITY", t, 1f);
            closeVisual.localScale = Vector3.one * Sample(motion.Close, "SCALE_XY", t, 1f);
        }

        void Update()
        {
            if (IsOpen) PoseIcon(Mathf.Repeat(Time.unscaledTime - openedAt, IconCycle));
        }

        void PoseIcon(float t)
        {
            var layers = motion.IconLayers;
            if (character)
            {
                for (int i = 0; i < sparkles.Length; i++)
                {
                    sparkles[i].localScale = Vector3.one * Sample(layers[i], "SCALE_XY", t, 0f);
                    // ROTATION trong spec là góc Figma gốc, cùng dấu với góc Z của Unity.
                    sparkles[i].localRotation = Quaternion.Euler(0, 0, Sample(layers[i], "ROTATION", t, 0f));
                }
                return;
            }

            noteArt.localScale = new Vector3(Sample(layers[0], "SCALE_X", t, 1f), Sample(layers[0], "SCALE_Y", t, 1f), 1f);
            checkMask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Sample(layers[1], "WIDTH", t, 90.575f));
            // Figma dương Y xuống, RectTransform dương Y lên.
            pencil.anchoredPosition = pencilRest + new Vector2(
                Sample(layers[2], "TRANSLATION_X", t, 0f), -Sample(layers[2], "TRANSLATION_Y", t, 0f));
        }

        float Sample(string layer, string field, float t, float fallback) => MotionLibrary.Track(motion.Frame, layer, field).S(t, fallback);
    }
}
