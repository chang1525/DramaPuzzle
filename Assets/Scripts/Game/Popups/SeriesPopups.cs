using System;
using System.Globalization;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.Flow;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>Phần dựng chung cho 3 popup Drama Series (Figma 536:167 / 536:372 / 536:709).</summary>
    public abstract class SeriesPopupBase : PopupBase
    {
        protected static readonly Color Green = Palette.Hex(0xA1C452);
        protected FlowArt flow;
        protected GameplayArt gameplayArt;
        protected Func<string, Sprite> posterOf;
        protected Action onClose;
        RectTransform dynamicRoot;

        protected static T Create<T>(string name, Transform parent, GameplayArt art, FlowArt flow, Func<string, Sprite> posterOf) where T : SeriesPopupBase
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<T>();
            p.flow = flow; p.gameplayArt = art; p.posterOf = posterOf;
            p.CreateFrame();
            go.SetActive(false);
            return p;
        }

        protected abstract void CreateFrame();

        /// <summary>Phần đổi theo series (poster, chữ, số) dựng lại mỗi lần mở.</summary>
        protected RectTransform Fresh()
        {
            if (dynamicRoot != null) Destroy(dynamicRoot.gameObject);
            dynamicRoot = Ui.Stretch("Series Content", Content);
            dynamicRoot.SetSiblingIndex(1); // trên panel, dưới header + nút đóng
            return dynamicRoot;
        }

        protected RectTransform Poster(RectTransform c, float x, float y, float w, float h, SeriesDef s, float shadeH, bool locked)
        {
            var clip = Ui.Img("Poster / " + s.Title, c, x, y, Ui.RoundedMask((int)w, (int)h, 28f));
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var rt = clip.rectTransform;
            SeriesScreen.Cover(rt, posterOf?.Invoke(s.LevelIds[0]), w, h);
            Ui.Box("Shade", rt, 0f, h - shadeH, w, shadeH, Palette.WithAlpha(Palette.Ink, 0.55f), 0f);
            var title = Ui.Text("Title", rt, s.Title, w / 2f, h - shadeH + (shadeH - 48f * 1.05f) / 2f, w - 32f, TextStyles.Bold, 48f, Palette.White, 3.5f, 1.05f, center: true);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.enableAutoSizing = true; title.fontSizeMin = 28f; title.fontSizeMax = 48f;
            if (locked) Ui.Box("Lock Dim", rt, 0f, 0f, w, h, Palette.WithAlpha(Palette.Ink, 0.35f), 0f);
            Ui.Box("Frame", c, x, y, w, h, new Color(1f, 1f, 1f, 0f), 28f, 5f);
            return rt;
        }

        protected static string Episodes(SeriesDef s) => string.Join(" · ", s.EpisodeTitles);
        protected static string Num(int v) => v.ToString("N0", CultureInfo.InvariantCulture);

        protected static RoundedBox BigButton(RectTransform c, string name, float y, Color fill, string label, float size, Action press, bool pulse = true)
        {
            var b = Ui.Box(name, c, 100f, y, 520f, 112f, fill, 56f, 6f, 9f, 0.16f);
            Ui.Text("Label", b.transform, label, 260f, (112f - size * 1.05f) / 2f, 500f, TextStyles.Bold, size, Palette.White, size >= 56f ? 4.3f : 3.5f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.MakeButton(b.gameObject, press);
            if (pulse) IdlePulse.Attach(Tween.CenterPivot(b.rectTransform).gameObject, IdlePulse.Strong);
            return b;
        }
    }

    /// <summary>Unlock Series (536:167): xem poster, số Gold đang có, nút mua bằng Gold.</summary>
    public sealed class SeriesUnlockPopup : SeriesPopupBase
    {
        Action onBuy;
        TextMeshProUGUI price;

        public static SeriesUnlockPopup Build(Transform parent, GameplayArt art, FlowArt flow, Func<string, Sprite> posterOf) =>
            Create<SeriesUnlockPopup>("Popup - Series Unlock", parent, art, flow, posterOf);

        protected override void CreateFrame()
        {
            BuildFrame(180f, 737.75f, 770f, 964f);
            var c = Content;
            Ui.Box("Art - Panel", c, 0f, 64f, 720f, 900f, Palette.Cream, 56f, 6f);
            Header(c, 79.5f, 561f, Palette.Pink, "UNLOCK SERIES", 56f);
            CloseButton(c, 626f, 0f, gameplayArt, () => onClose?.Invoke());
            var buy = Ui.Box("Button - Buy", c, 100f, 746.25f, 520f, 112f, Green, 60f, 6f, 9f, 0.16f);
            SeriesScreen.Coin(buy.transform, flow.hudCoin, 100f, 16f, 80f);
            price = Ui.Text("Price", buy.transform, "0", 300f, (112f - 56f * 1.05f) / 2f, 260f, TextStyles.Bold, 56f, Palette.White, 4.3f, 1.05f, center: true);
            price.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.MakeButton(buy.gameObject, () => onBuy?.Invoke());
            IdlePulse.Attach(Tween.CenterPivot(buy.rectTransform).gameObject, IdlePulse.Strong);
        }

        public void Show(SeriesDef s, int gold, Action buy, Action close)
        {
            onBuy = buy; onClose = close;
            var c = Fresh();
            Poster(c, 40f, 182.25f, 640f, 300f, s, 135f, false);
            Ui.Text("Episodes", c, Episodes(s), 360f, 495.25f, 640f, TextStyles.SemiBold, 38f, Palette.Ink, 0f, 1.25f, center: true);
            Ui.Text("You have", c, "You have", 201.5f, 639.25f, 170f, TextStyles.SemiBold, 38f, Palette.Ink, 0f, 1.2f).textWrappingMode = TextWrappingModes.NoWrap;
            SeriesScreen.Coin(c, flow.hudCoin, 367.5f, 634.25f, 52f);
            Ui.Text("Gold", c, Num(gold), 429.5f, 636.25f, 200f, TextStyles.Bold, 40f, Palette.Ink, 0f, 1.2f).textWrappingMode = TextWrappingModes.NoWrap;
            price.text = Num(s.Price);
            Open();
        }
    }

    /// <summary>Not Enough Coins (536:372): thiếu bao nhiêu Gold + thanh tiến độ + Go to Shop.</summary>
    public sealed class SeriesNotEnoughPopup : SeriesPopupBase
    {
        static readonly Color Track = Palette.Hex(0xEDE3D6), Fill = Palette.Hex(0x8CC245);
        Action onShop;

        public static SeriesNotEnoughPopup Build(Transform parent, GameplayArt art, FlowArt flow, Func<string, Sprite> posterOf) =>
            Create<SeriesNotEnoughPopup>("Popup - Series Not Enough", parent, art, flow, posterOf);

        protected override void CreateFrame()
        {
            BuildFrame(180f, 668.4f, 770f, 1003.25f);
            var c = Content;
            Ui.Box("Art - Panel", c, 0f, 64f, 720f, 939.25f, Palette.Cream, 56f, 6f);
            Header(c, 60.5f, 600f, Palette.Pink, "NOT ENOUGH COINS", 50f);
            CloseButton(c, 626f, 0f, gameplayArt, () => onClose?.Invoke());
            BigButton(c, "Button - Go to Shop", 827.25f, Palette.Hot, "GO TO SHOP", 52f, () => onShop?.Invoke());
        }

        public void Show(SeriesDef s, int gold, Action goToShop, Action close)
        {
            onShop = goToShop; onClose = close;
            var c = Fresh();
            var poster = Poster(c, 40f, 182.25f, 640f, 300f, s, 135f, true);
            var lockIcon = Ui.Img("Icon - Lock", poster, 265f, 75f, flow.seriesLock, 110f, 110f);
            lockIcon.transform.SetSiblingIndex(lockIcon.transform.parent.childCount - 1);
            Ui.Text("Episodes", c, Episodes(s), 360f, 504.25f, 640f, TextStyles.SemiBold, 38f, Palette.Ink, 0f, 1.25f, center: true);
            int need = Mathf.Max(0, s.Price - gold);
            Ui.Text("Need", c, $"You need {Num(need)} more coins", 360f, 626.25f, 680f, TextStyles.Bold, 40f, Palette.Hot, 0f, 1.2f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Box("Coin Bar Track", c, 100f, 700.25f, 520f, 40f, Track, 20f, 4f);
            float k = s.Price > 0 ? Mathf.Clamp01((float)gold / s.Price) : 1f;
            if (k > 0f) Ui.Box("Coin Bar Fill", c, 100f, 700.25f, Mathf.Max(40f, 520f * k), 40f, Fill, 20f, 4f);
            SeriesScreen.Coin(c, flow.hudCoin, 60f, 688.25f, 64f);
            Ui.Text("Amount", c, $"{Num(gold)} / {Num(s.Price)}", 360f, 748.25f, 400f, TextStyles.Bold, 34f, Palette.Ink, 0f, 1.2f, center: true);
            Open();
        }
    }

    /// <summary>Series Complete (536:709): con dấu BINGED!, +300 Gold, CLAIM.</summary>
    public sealed class SeriesCompletePopup : SeriesPopupBase
    {
        Action onClaim;

        public static SeriesCompletePopup Build(Transform parent, GameplayArt art, FlowArt flow, Func<string, Sprite> posterOf) =>
            Create<SeriesCompletePopup>("Popup - Series Complete", parent, art, flow, posterOf);

        protected override void CreateFrame()
        {
            BuildFrame(180f, 737.75f, 770f, 964f);
            var c = Content;
            Ui.Box("Art - Panel", c, 0f, 64f, 720f, 900f, Palette.Cream, 56f, 6f);
            Header(c, 60f, 600f, Palette.Pink, "SERIES COMPLETE!", 53f);
            CloseButton(c, 626f, 0f, gameplayArt, () => onClose?.Invoke());
            BigButton(c, "Button - Claim", 746.25f, Green, "CLAIM", 56f, () => onClaim?.Invoke(), pulse: false); // GDD §8.4: Claim không phồng
        }

        public void Show(SeriesDef s, Action claim, Action close)
        {
            onClaim = claim; onClose = close;
            var c = Fresh();
            Poster(c, 150f, 182.25f, 420f, 300f, s, 135f, false);
            var stamp = Ui.CenterRect("Stamp - Binged", c, 500f, 447f, 230f, 80f, 6.41f);
            Ui.Box("Background", stamp, 0f, 0f, 230f, 80f, Palette.Hot, 16f, 5f);
            Ui.Text("Text", stamp, "BINGED!", 115f, (80f - 46f * 1.05f) / 2f, 230f, TextStyles.Bold, 46f, Palette.White, 3.5f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Text("Done", c, $"All {s.LevelIds.Count} episodes done!", 360f, 510.75f, 680f, TextStyles.SemiBold, 42f, Palette.Ink, 0f, 1.2f, center: true);
            var bonus = Ui.Rect("Reward", c, 230f, 592.25f, 260f, 90f);
            SeriesScreen.Coin(bonus, flow.hudCoin, 0f, 0f, 90f);
            Ui.Text("Amount", bonus, "+" + DramaSeriesConfig.CompleteReward, 100f, 10f, 200f, TextStyles.Bold, 60f, Palette.Ink, 0f, 1.2f)
                .textWrappingMode = TextWrappingModes.NoWrap;
            IdlePulse.Attach(Tween.CenterPivot(bonus).gameObject, IdlePulse.Reward);
            Open();
        }
    }
}
