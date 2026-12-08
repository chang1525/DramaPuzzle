using System;
using System.Collections.Generic;
using System.Globalization;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.Services;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>Shop layout and five-second idle timeline from Figma 238:2426.</summary>
    public sealed class ShopScreen : ScreenBase
    {
        static readonly float[] PackArtX = { 180.82f, 706.83f, 185f, 706.83f, 180.82f, 706.83f };
        static readonly float[] PackCoinX = { 182.03f, 690.53f, 161.53f, 689.53f, 148.53f, 670.53f };
        static readonly Vector2[] Chips =
        {
            new Vector2(830f, 1017f), new Vector2(301f, 1368f), new Vector2(831f, 1369f),
            new Vector2(305f, 1713f), new Vector2(831f, 1713f)
        };

        FlowArt art;
        TextMeshProUGUI coins, tickets, timer;
        RectTransform welcome, rays, box, buy, shine, discount, popular, best;
        Vector2 boxRest, shineRest;
        float idleTime;
        readonly List<(TextMeshProUGUI currency, TextMeshProUGUI amount, float left)> splitPrices =
            new List<(TextMeshProUGUI currency, TextMeshProUGUI amount, float left)>();

        public event Action<int> GoldPackPressed;
        public event Action WelcomePressed;
        public event Action MessagesPressed;

        public static ShopScreen Build(Transform parent, FlowArt art, AdSimulator checkout)
        {
            var s = Create<ShopScreen>("Screen - Shop", parent);
            s.art = art;
            s.CreateUi(checkout);
            return s;
        }

        void CreateUi(AdSimulator checkout)
        {
            var root = (RectTransform)transform;
            root.gameObject.AddComponent<RectMask2D>();
            var bg = Ui.Stretch("Background", root).gameObject.AddComponent<Image>();
            bg.color = Palette.Cream;
            bg.raycastTarget = true;

            BuildWelcome(root, checkout);
            Ui.Box("Divider - Left", root, 50f, 992f, 360f, 8f, Palette.Gold, 4f);
            Ui.Box("Divider - Right", root, 672f, 992f, 360f, 8f, Palette.Gold, 4f);
            Text("Heading - Gold", root, "Gold", 540.5f, 954f, 300f, 64f, Palette.Ink);
            for (int i = 0; i < EconomyConfig.GoldPacks.Length; i++)
                BuildProduct(root, i, checkout == null ? null : checkout.GoldPackPrice(i));

            Ui.Img("Awning", root, 0f, 0f, art.shopAwning);
            Ui.Box("Pill - Coins", root, 81.467f, 142.848f, 240.08f, 93.778f, Palette.White, 46.889f, 5f);
            Ui.Img("Icon - Coin", root, 34f, 114f, art.hudCoin);
            coins = Ui.CoinBalance(root, "150", leading: 1.05f);
            Ui.Box("Pill - Lives", root, 403.49f, 147.83f, 258.51f, 84.16f, Palette.White, 42f, 5f);
            Ui.Img("Bubble - Lives", root, 378f, 148f, art.hudBubble);
            Ui.Img("Icon - Heart", root, 404f, 169f, art.hudHeart);
            Ui.Box("Shape - Circle", root, 441f, 205f, 41.3f, 41f, Palette.White, 20.5f, 4f);
            tickets = Text("Tickets", root, "5", 461.65f, 210.5f, 40f, 32f, Palette.Ink);
            timer = Text("Timer", root, "FULL", 558f, 164.9f, 150f, 48f, Palette.Ink);
            var add = Ui.Img("Button - Add Messages", root, 631f, 155.42f, art.hudAdd);
            Ui.MakeButton(add.gameObject, () => MessagesPressed?.Invoke(), tapSound: false);
        }

        void BuildWelcome(RectTransform root, AdSimulator checkout)
        {
            welcome = Ui.Stretch("Offer - Welcome Pack", root);
            Ui.Box("Card", welcome, 35f, 360f, 1011f, 570f, Palette.Pink, 44f, 6f);
            var cardClip = Clip("FX - Rays (masked)", welcome, 41f, 366f, 999, 558, 38f);
            rays = Ui.ImgCentered("FX - Rays", cardClip, 232f, 268f, art.shopRays, 1800f, 1800f).rectTransform;
            box = Ui.ImgCentered("Art - Welcome Box", welcome, 273f, 587.528f, art.shopWelcomeBox, 470f, 427.056f).rectTransform;
            boxRest = box.anchoredPosition;

            Ui.Img("Welcome Pack", welcome, 487.021f, 394.069f, art.shopOfferTitle, 522.388f, 76.482f);
            Ui.Img("Chip - One-Time Offer", welcome, 582f, 488f, art.shopOfferChip, 332f, 56f);
            Ui.Box("Contents - Background", welcome, 478f, 576f, 540f, 192f, Palette.Cream, 34f, 5f);
            Ui.Img("Offer Coins", welcome, 512.33f, 584.461f, art.shopOfferCoin, 131.34f, 131.34f);
            Ui.Img("Offer Note Help", welcome, 691.229f, 587.674f, art.shopOfferNote, 113.206f, 114.652f);
            Ui.Img("Offer Character Help", welcome, 859.667f, 587.577f, art.shopOfferCharacter, 116.667f, 114.847f);

            Text("Gold quantity", welcome, "×" + EconomyConfig.WelcomePackGold, 578f, 712f, 160f, 40f, Palette.Ink);
            string hintQuantity = "×" + EconomyConfig.WelcomePackHints;
            Text("Note Hint quantity", welcome, hintQuantity, 748f, 712f, 140f, 40f, Palette.Ink);
            Text("Character Hint quantity", welcome, hintQuantity, 918f, 712f, 140f, 40f, Palette.Ink);
            Text("Plus", welcome, "+", 663f, 622f, 50f, 46f, Palette.Ink);
            Text("Plus", welcome, "+", 833f, 622f, 50f, 46f, Palette.Ink);

            var listPrice = checkout == null ? null : checkout.WelcomeListPrice;
            if (!string.IsNullOrWhiteSpace(listPrice))
            {
                PriceText("List Price", welcome, listPrice, 245f, 817f, 210f, 54f, 4.5f, TextStyles.NunitoBold);
                Ui.Box("Strike", welcome, 172f, 842f, 146f, 6f, Palette.Hex(0xe5403a), 3f);
            }

            buy = Ui.CenterRect("Button - Buy Welcome Pack", welcome, 742f, 848f, 520f, 124f);
            var shape = Ui.Box("Shape", buy, 0f, 0f, 520f, 124f, Palette.Gold, 62f, 6f);
            var gloss = Clip("FX - Gloss (masked)", buy, 6f, 6f, 508, 112, 56f);
            Ui.Box("Highlight - Top", gloss, 18f, 8f, 472f, 42.56f, Palette.Hex(0xffe27a), 21.28f);
            Ui.Img("Highlight - Corner", gloss, 18.069f, 7.141f, art.shopGlossLeft, 49.861f, 31.217f);
            Ui.Img("Highlight - Dot", gloss, 78f, 8f, art.shopGlossDot, 14f, 14f);
            shine = Ui.Img("Shine", gloss, -140f, -72.116f, art.shopShine, 147.775f, 256.232f).rectTransform;
            shineRest = shine.anchoredPosition;

            string price = checkout == null ? null : checkout.WelcomePrice;
            Price("Price", buy, price, 260f, 25f, 420f, 74f, 5.55f);
            Ui.MakeButton(shape.gameObject, () => WelcomePressed?.Invoke(), true, new[] { buy }).interactable = !string.IsNullOrWhiteSpace(price);

            discount = Ui.CenterRect("Badge - Discount", welcome, 125.769f, 383.145f, 287.539f, 241.232f);
            // The Figma frame clips 18 px of empty space on the left at rest.
            Ui.Img("Badge Art", discount, 18f, 0f, art.shopDiscount, 269.539f, 241.232f);
        }

        void BuildProduct(RectTransform root, int index, string price)
        {
            float x = index % 2 == 0 ? 50f : 576f;
            float y = 1041f + 344f * (index / 2);
            var item = Ui.Box("Product " + (index + 1), root, x, y, 456f, 324f, Palette.White, 31f, 5f);
            Ui.MakeButton(item.gameObject, () => GoldPackPressed?.Invoke(index), true, null, false).interactable = !string.IsNullOrWhiteSpace(price);

            Ui.Box("Image Box", item.transform, 34f, 25f, 388f, 148f, Palette.Cream, 28f);
            Ui.Img("FX - Glow", item.transform, 78f, 24f, art.shopPackGlow, 300f, 150f);
            float imageY = index == 2 ? -3f : 5.82f;
            var packArt = art.shopPackArt;
            var sprite = packArt != null && index < packArt.Length ? packArt[index] : null;
            Ui.Img("Art - Gold Pack", item.transform, PackArtX[index] - x, imageY, sprite, 194.35f, 194.35f);
            Ui.Img("Icon - Coin", item.transform, PackCoinX[index] - x, 160f, art.hudCoin, 84.943f, 84f);
            string amount = EconomyConfig.GoldPacks[index].ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
            Text("Gold amount", item.transform, amount, 262.03f, 173f, 245f, 56f, Palette.Ink);

            var priceBox = Ui.Box("Button - Price", item.transform, 76f, 232f, 304f, 74f, Palette.Hex(0xa1c452), 37f, 5f);
            ButtonPressJuice.Attach(item.gameObject, new RectTransform[] { priceBox.rectTransform });   // nút trong thẻ là "Button - Price" (Figma)
            Price("Price", priceBox.transform, price, 152.25f, 17f, 280f, 40f, 2.5f);

            var chips = art.shopValueChips;
            int chipIndex = index - 1;
            if (chipIndex >= 0 && chips != null && chipIndex < chips.Length)
            {
                Vector2 at = Chips[chipIndex];
                Ui.Img("Chip - Value", item.transform, at.x - x, at.y - y, chips[chipIndex]);
            }
            if (index == 2)
                popular = Ui.ImgCentered("Tag - POPULAR", item.transform, 107.815f - x, 1406.188f - y, art.shopPopular, 199.63f, 94.376f).rectTransform;
            if (index == 4)
                best = Ui.ImgCentered("Tag - BEST VALUE", item.transform, 117.321f - x, 1749.822f - y, art.shopBestValue, 234.643f, 87.645f).rectTransform;
        }

        static RectTransform Clip(string name, Transform parent, float x, float y, int w, int h, float radius)
        {
            var image = Ui.Img(name, parent, x, y, Ui.RoundedMask(w, h, radius));
            image.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            return image.rectTransform;
        }

        static TextMeshProUGUI Text(string name, Transform parent, string value, float x, float y, float width, float size, Color color)
        {
            var text = Ui.Text(name, parent, value, x, y, width, TextStyles.Bold, size, color, 0f, 1.05f, center: true);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        void Price(string name, Transform parent, string value, float x, float y, float width, float size, float stroke)
        {
            if (value != null && value.Length > 1 && value[0] == '₱')
            {
                var currency = PriceText("Currency", parent, value.Substring(0, 1), x, y, width, size, stroke, TextStyles.NunitoBold);
                var amount = PriceText(name, parent, value.Substring(1), x, y, width, size, stroke, TextStyles.Bold);
                splitPrices.Add((currency, amount, x - width * 0.5f));
                return;
            }
            PriceText(name, parent, string.IsNullOrWhiteSpace(value) ? "—" : value, x, y, width, size, stroke, TextStyles.NunitoBold);
        }

        static TextMeshProUGUI PriceText(string name, Transform parent, string value, float x, float y, float width,
            float size, float stroke, TMP_FontAsset font)
        {
            var label = Ui.Text(name, parent, value, x, y, width, font, size, Palette.White, stroke, 1f, center: true);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.richText = false;
            return label;
        }

        protected override void OnShown()
        {
            foreach (var (currency, amount, left) in splitPrices)
            {
                // TMP can return unscaled glyph metrics while the screen is inactive.
                var currencyRect = currency.rectTransform;
                var amountRect = amount.rectTransform;
                currencyRect.anchoredPosition = new Vector2(left - amount.GetPreferredValues(amount.text).x * 0.5f, currencyRect.anchoredPosition.y);
                amountRect.anchoredPosition = new Vector2(left + currency.GetPreferredValues(currency.text).x * 0.5f, amountRect.anchoredPosition.y);
            }
            idleTime = 0f;
            IdlePose(0f);
        }

        void Update()
        {
            idleTime = Mathf.Repeat(idleTime + Time.unscaledDeltaTime, ShopMotion.Duration);
            IdlePose(idleTime);
        }

        public void IdlePose(float seconds)
        {
            if (welcome.gameObject.activeSelf)
            {
                rays.localRotation = Quaternion.AngleAxis(ShopMotion.RaysAngle(seconds), Vector3.forward);
                var package = ShopMotion.WelcomeBox(seconds);
                box.anchoredPosition = boxRest + Vector2.up * package.x;
                box.localScale = new Vector3(package.y, package.z, 1f);
                buy.localScale = Vector3.one * ShopMotion.BuyButtonScale(seconds);
                shine.anchoredPosition = shineRest + Vector2.right * ShopMotion.ShineOffset(seconds);
                PoseTag(discount, ShopMotion.Discount(seconds));
            }
            PoseTag(popular, ShopMotion.Popular(seconds));
            PoseTag(best, ShopMotion.BestValue(seconds));
        }

        static void PoseTag(RectTransform layer, Vector2 pose)
        {
            layer.localRotation = Quaternion.AngleAxis(pose.x, Vector3.forward);
            layer.localScale = Vector3.one * pose.y;
        }

        public void SetHud(int gold, int ticketCount, string ticketTimer)
        {
            coins.text = gold.ToString();
            tickets.text = ticketCount.ToString();
            timer.text = ticketTimer;
        }

        public void SetWelcomeVisible(bool on) => welcome.gameObject.SetActive(on);
    }
}
