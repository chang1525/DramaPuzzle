using System;
using System.Collections.Generic;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>
    /// Drama Series (GDD §5.4): danh sách series (Figma 536:5) và bên trong một series (536:579).
    /// Nội dung dựng lại mỗi lần Refresh theo profile; nav bar dùng chung nằm ngoài màn này.
    /// </summary>
    public sealed class SeriesScreen : ScreenBase
    {
        static readonly Color Green = Palette.Hex(0xA1C452);
        static readonly Color GreenText = Palette.Hex(0x669E29);
        static readonly Color GreenFill = Palette.Hex(0x8CC245);
        static readonly Color BackFill = Palette.Hex(0xB49ACF);
        static readonly Color LockedRow = Palette.Hex(0xF3EADF);
        static readonly Color LockedTitle = Palette.Hex(0x9C8A86);
        static readonly Color RewardFill = Palette.Hex(0xFFF1C9);
        static readonly Color PeekBg = Palette.Hex(0xFADBE6);
        static readonly Color[] GenreFill = { Palette.Pink, Palette.Hex(0xD8C5EF), Palette.Hex(0xFFEBB2) };
        static readonly float[] GenreWidth = { 286f, 316f, 271f };
        const float CardTop = 490f, CardStep = 530f, Loop = 2.6f;
        const float PeekDelay = 0.2f, PeekTransition = 0.09f, PeekGrinHold = 1f;

        FlowArt art;
        Func<string, Sprite> posterOf;
        RectTransform listRoot, insideRoot, listContent;
        ScrollRect scroll;
        TextMeshProUGUI coins, tickets, timer, insideCoins;
        PlayerProfile profile;
        float t;

        // motion đang chạy (Figma 536:5): chấm tập kế nhún 1,18 (536:43), khoá lắc (536:57 / 536:85)
        readonly List<RectTransform> bounceDots = new List<RectTransform>();
        readonly List<(RectTransform rt, string layer)> shakeLocks = new List<(RectTransform, string)>();
        Image peekGirl;
        RectTransform peekAvatar;
        float peekTime;

        public SeriesDef Inside { get; private set; }

        public event Action<SeriesDef> CardPressed, UnlockPressed, RewardPressed;
        public event Action<SeriesDef, int> EpisodePressed;
        public event Action BackPressed, ShopPressed, MessagesPressed, SettingsPressed;

        public static SeriesScreen Build(Transform parent, FlowArt art, Func<string, Sprite> posterOf)
        {
            var s = Create<SeriesScreen>("Screen - Series", parent);
            s.art = art;
            s.posterOf = posterOf;
            var root = (RectTransform)s.transform;
            var bg = Ui.Stretch("Background", root).gameObject.AddComponent<Image>();
            bg.color = Palette.Cream;
            s.listRoot = Ui.Stretch("View - List", root);
            s.insideRoot = Ui.Stretch("View - Inside", root);
            return s;
        }

        public void Refresh(PlayerProfile p, SeriesDef inside)
        {
            profile = p;
            Inside = inside;
            float keepScroll = scroll != null ? scroll.verticalNormalizedPosition : 1f;
            Clear(listRoot); Clear(insideRoot);
            bounceDots.Clear(); shakeLocks.Clear(); peekGirl = null; scroll = null;
            peekTime = 0f;
            listRoot.gameObject.SetActive(inside == null);
            insideRoot.gameObject.SetActive(inside != null);
            if (inside == null) { BuildList(); scroll.verticalNormalizedPosition = keepScroll; }
            else BuildInside(inside);
        }

        static void Clear(RectTransform r)
        {
            for (int i = r.childCount - 1; i >= 0; i--) Destroy(r.GetChild(i).gameObject);
        }

        public void SetHud(int gold, int ticketCount, string ticketTimer)
        {
            if (coins != null) coins.text = gold.ToString();
            if (tickets != null) tickets.text = ticketCount.ToString();
            if (timer != null) timer.text = ticketTimer;
            if (insideCoins != null) insideCoins.text = gold.ToString();
        }

        // ------------------------------------------------------------------ List (536:5)
        void BuildList()
        {
            var view = Ui.Rect("Scroll View", listRoot, 0f, 0f, 1080f, 2130f);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var all = DramaSeriesConfig.All;
            float contentH = Mathf.Max(2130f, CardTop + all.Count * CardStep + 40f + 400f);
            listContent = Ui.Rect("Content", view, 0f, 0f, 1080f, contentH);
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = listContent;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;

            BuildHud(listContent);
            Ui.Text("Title", listContent, "DRAMA SERIES", 540f, 200f, 1040f, TextStyles.Bold, 124f, Palette.White, 8f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Text("Subtitle", listContent, "Unlock once. Binge every episode!", 540f, 356f, 1000f, TextStyles.SemiBold, 44f, Palette.Ink, 0f, 1.2f, center: true);

            for (int i = 0; i < all.Count; i++) BuildCard(listContent, all[i], i, CardTop + i * CardStep);
            BuildPeek(listContent, CardTop + all.Count * CardStep - 30f);
        }

        void BuildHud(RectTransform content)
        {
            // HUD List (536:6) cao hơn HUD Main 80 px
            var root = Ui.Rect("HUD", content, 0f, -80f, 1080f, 400f);
            var coinPill = Ui.Box("Pill - Coins", root, 83.97f, 145.35f, 235.08f, 88.78f, Palette.White, 44.4f, 5f);
            var coinIcon = Ui.Img("Icon - Coin", root, 34, 114, art.hudCoin);
            coins = Ui.CoinBalance(root, "0");
            Ui.MakeButton(Ui.Rect("Hit - Coins", root, 34f, 114f, 286f, 152f).gameObject, () => ShopPressed?.Invoke(), true,
                new[] { coinPill.rectTransform, coinIcon.rectTransform, coins.rectTransform });
            Ui.Box("Pill - Lives", root, 390.49f, 139.41f, 258.51f, 84.16f, Palette.White, 42f, 5f);
            Ui.Img("Bubble - Lives", root, 365, 139.6f, art.hudBubble);
            Ui.Img("Icon / Heart", root, 391, 160.6f, art.hudHeart);
            Ui.Box("Shape - Circle", root, 428, 196.59f, 41.3f, 41f, Palette.White, 20.5f, 4f);
            tickets = Ui.Text("Tickets", root, "5", 448.65f, 202f, 40, TextStyles.Bold, 32, Palette.Ink, 0f, 1f, center: true);
            timer = Ui.Text("Timer", root, "FULL", 545f, 157.5f, 150, TextStyles.Bold, 48, Palette.Ink, 0f, 1f, center: true);
            var add = Ui.Img("Button - Add Messages", root, 618, 147, art.hudAdd);
            Ui.MakeButton(add.gameObject, () => MessagesPressed?.Invoke(), tapSound: false);
            var gear = Ui.Img("Button - Settings", root, 929, 143.7f, art.hudGear);
            Ui.MakeButton(gear.gameObject, () => SettingsPressed?.Invoke(), tapSound: false);
        }

        void BuildCard(RectTransform root, SeriesDef s, int index, float y)
        {
            bool owned = SeriesProgress.IsUnlocked(s, profile);
            int done = SeriesProgress.DoneCount(s, profile), n = s.LevelIds.Count, next = SeriesProgress.NextIndex(s, profile);
            var card = Ui.Box("Series Card / " + s.Title, root, 40f, y, 1000f, 440f, Palette.White, 40f, 6f);
            var c = card.rectTransform;
            var poster = Poster(c, 24f, 24f, 330f, 392f, 24f, 5f, s, 176.4f, 40f);
            if (!owned)
            {
                Ui.Box("Lock Dim", poster, 0f, 0f, 330f, 392f, Palette.WithAlpha(Palette.Ink, 0.35f), 0f);
                var lockIcon = Ui.ImgCentered("Icon - Lock", poster, 165f, 153f, art.seriesLock, 110f, 110f);
                shakeLocks.Add((lockIcon.rectTransform, index % 2 == 1 ? "536:57" : "536:85"));
            }
            Ui.MakeButton(poster.gameObject, () => CardPressed?.Invoke(s), true, null, juice: false);

            Ui.Text("Title", c, s.Title, 384f, 24f, 600f, TextStyles.Bold, 60f, Palette.Ink, 0f, 1.2f).characterSpacing = -1f;
            int g = Mathf.Clamp(index, 0, GenreFill.Length - 1);
            var tag = Ui.Box("Tag - Genre", c, 384f, 102f, GenreWidth[g], 66f, GenreFill[g], 25.5f, 3f);
            Ui.Text("Genre", tag.transform, s.Genre, GenreWidth[g] / 2f, 7f, GenreWidth[g], TextStyles.SemiBold, 42f, Palette.Ink, 0f, 1.2f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;

            for (int i = 0; i < n; i++)
            {
                bool isDone = profile.Completed.Contains(s.LevelIds[i]);
                var dot = Ui.Box("Ep Dot " + (i + 1), c, 384f + i * 76f, 200f, 62f, 62f, isDone && owned ? Green : Palette.White, 31f, 4f);
                Ui.Text("Number", dot.transform, (i + 1).ToString(), 31f, 4f, 62f, TextStyles.Bold, 44f, isDone && owned ? Palette.White : Palette.Ink,
                    isDone && owned ? 3f : 0f, 1.2f, center: true);
                if (owned && i == next) bounceDots.Add(Tween.CenterPivot(dot.rectTransform));
            }
            string progress = owned ? $"{done}/{n} done" : $"{n} episodes";
            Ui.Text("Progress", c, progress, 384f + n * 76f + 8f, 203f, 400f, TextStyles.Bold, 46f, owned ? GreenText : Palette.Ink, 0f, 1.2f)
                .textWrappingMode = TextWrappingModes.NoWrap;

            if (owned)
            {
                string label = SeriesProgress.IsComplete(s, profile) ? "REWATCH" : done > 0 ? "CONTINUE" : "START";
                var btn = Button(c, "Button - Continue", 384f, 318f, 590f, 96f, Green, label, 48f);
                Ui.MakeButton(btn.gameObject, () => CardPressed?.Invoke(s));
                IdlePulse.Attach(Tween.CenterPivot(btn.rectTransform).gameObject, IdlePulse.Primary);
            }
            else
            {
                var price = Ui.Box("Pill - Price", c, 384f, 320f, 250f, 96f, Palette.Cream, 48f, 5f);
                Coin(price.transform, art.hudCoin, 12f, 16f, 64f);
                Ui.Text("Price", price.transform, s.Price.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), 160f, 18f, 170f,
                    TextStyles.Bold, 48f, Palette.Ink, 0f, 1.2f, center: true).textWrappingMode = TextWrappingModes.NoWrap;
                var btn = Button(c, "Button - Unlock", 654f, 320f, 320f, 96f, Palette.Hot, "UNLOCK", 46f);
                Ui.MakeButton(btn.gameObject, () => UnlockPressed?.Invoke(s));
                IdlePulse.Attach(Tween.CenterPivot(btn.rectTransform).gameObject, IdlePulse.Strong, index * 0.35f);
            }
        }

        void BuildPeek(RectTransform root, float y)
        {
            // Figma 575:11: avatar tròn 360 + vòng ink 7 + bong bóng thoại 630×250
            var avatar = Ui.Img("Peek Avatar", root, 50f, y, Ui.RoundedMask(360, 360, 180f));
            peekAvatar = avatar.rectTransform;
            avatar.color = PeekBg;
            avatar.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            peekGirl = Ui.Img("Art - Girl", avatar.transform, 20f, -50f, art.peekGirl, 320f, 480f);
            peekGirl.preserveAspect = true;
            Ui.Box("Ring", root, 50f, y, 360f, 360f, new Color(1f, 1f, 1f, 0f), 180f, 7f);
            Ui.Img("Bubble", root, 407f, y + 52f, art.peekBubble, 636f, 256f);
            Ui.Text("Line 1", root, "That’s all the drama…", 500f, y + 119.5f, 520f, TextStyles.Bold, 50f, Palette.Ink, 0f, 1.2f)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Text("Line 2", root, "for now. New series soon!", 500f, y + 192.5f, 520f, TextStyles.SemiBold, 40f, Palette.Hot, 0f, 1.2f)
                .textWrappingMode = TextWrappingModes.NoWrap;
        }

        // ------------------------------------------------------------------ Inside (536:579)
        void BuildInside(SeriesDef s)
        {
            var root = insideRoot;
            var back = Ui.Box("Button - Back", root, 40f, 70f, 116f, 116f, BackFill, 58f, 5f);
            Ui.ImgCentered("Icon", back.transform, 58f, 58f, art.seriesBack, 80f, 80f);
            Ui.MakeButton(back.gameObject, () => BackPressed?.Invoke());

            // HUD Inside (536:584): đồng xu + pill lệch (+116, −78) so với HUD Main
            var hud = Ui.Rect("HUD", root, 116f, -78f, 400f, 300f);
            var coinPill = Ui.Box("Pill - Coins", hud, 83.97f, 145.35f, 235.08f, 88.78f, Palette.White, 44.4f, 5f);
            var coinIcon = Ui.Img("Icon - Coin", hud, 34, 114, art.hudCoin);
            insideCoins = Ui.CoinBalance(hud, profile.Gold.ToString());
            Ui.MakeButton(Ui.Rect("Hit - Coins", hud, 34f, 114f, 286f, 152f).gameObject, () => ShopPressed?.Invoke(), true,
                new[] { coinPill.rectTransform, coinIcon.rectTransform, insideCoins.rectTransform });

            Poster(root, 40f, 230f, 1000f, 520f, 40f, 6f, s, 234f, 40f);

            int n = s.LevelIds.Count, done = SeriesProgress.DoneCount(s, profile);
            Ui.Box("Progress Bg", root, 40f, 800f, 921f, 40f, Palette.White, 20f, 5f);
            if (done > 0) Ui.Box("Progress Fill", root, 40f, 800f, Mathf.Max(40f, 921f * done / n), 40f, GreenFill, 20f, 5f);
            Ui.Text("Progress", root, $"{done}/{n}", 985f, 796f, 100f, TextStyles.Bold, 40f, GreenText, 0f, 1.2f)
                .textWrappingMode = TextWrappingModes.NoWrap;

            for (int i = 0; i < n; i++) BuildRow(root, s, i, 880f + 250f * i);

            var reward = Ui.Box("Series Reward", root, 40f, 1650f, 1000f, 190f, RewardFill, 36f, 5f);
            bool claimed = profile.SeriesRewarded.Contains(s.Id);
            Ui.Text("Caption", reward.transform, claimed ? "SERIES REWARD CLAIMED" : "FINISH THE SERIES", 500f, 20f, 960f, TextStyles.Bold, 40f, Palette.Ink, 0f, 1.2f, center: true);
            var bonus = Ui.Rect("Bonus", reward.transform, 382f, 81f, 236f, 90f);
            Coin(bonus, art.hudCoin, 0f, 5f, 80f);
            Ui.Text("Amount", bonus, "+" + DramaSeriesConfig.CompleteReward, 96f, 11f, 200f, TextStyles.Bold, 56f, Palette.Ink, 0f, 1.2f)
                .textWrappingMode = TextWrappingModes.NoWrap;
            if (claimed) bonus.GetComponentInChildren<Image>().color = Palette.WithAlpha(Palette.White, 0.5f);
            else IdlePulse.Attach(Tween.CenterPivot(bonus).gameObject, IdlePulse.Reward);
            if (SeriesProgress.CanClaim(s, profile)) Ui.MakeButton(reward.gameObject, () => RewardPressed?.Invoke(s));
        }

        void BuildRow(RectTransform root, SeriesDef s, int i, float y)
        {
            string id = s.LevelIds[i];
            bool isDone = profile.Completed.Contains(id);
            bool open = SeriesProgress.IsEpisodeOpen(s, i, profile);
            var row = Ui.Box("Episode Row " + (i + 1), root, 40f, y, 1000f, 220f, open ? Palette.White : LockedRow, 36f, 5f);
            var r = row.rectTransform;
            var thumb = Ui.Img("Thumb", r, 24f, 20f, Ui.RoundedMask(180, 180, 20f));
            thumb.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Cover(thumb.rectTransform, posterOf?.Invoke(id), 180f, 180f);
            if (!open)
            {
                Ui.Box("Dim", thumb.transform, 0f, 0f, 180f, 180f, Palette.WithAlpha(Palette.Ink, 0.45f), 0f);
                var lockIcon = Ui.ImgCentered("Icon - Lock", thumb.transform, 90f, 90f, art.seriesLock, 80f, 80f);
                shakeLocks.Add((lockIcon.rectTransform, "536:57"));
            }
            Ui.Box("Thumb Frame", r, 24f, 20f, 180f, 180f, new Color(1f, 1f, 1f, 0f), 20f, 4f);
            Ui.Text("Episode", r, $"EP.{i + 1}", 232f, 32.5f, 300f, TextStyles.Bold, 40f, Palette.Hot, 0f, 1.2f);
            string title = i < s.EpisodeTitles.Count ? s.EpisodeTitles[i] : id;
            Ui.Text("Title", r, title, 232f, 80f, 520f, TextStyles.Bold, 48f, open ? Palette.Ink : LockedTitle, 0f, 1.2f)
                .textWrappingMode = TextWrappingModes.NoWrap;
            if (!open)
            {
                Ui.Text("Hint", r, $"Finish EP.{i} first", 232f, 145f, 520f, TextStyles.SemiBold, 36f, LockedTitle, 0f, 1.2f);
                return;
            }
            if (isDone)
            {
                Ui.Img("Icon - Done", r, 855f, 64f, art.seriesDone, 90f, 90f);
                Ui.MakeButton(row.gameObject, () => EpisodePressed?.Invoke(s, i));   // chơi lại tập đã xong
                return;
            }
            var play = Button(r, "Button - Play", 740f, 60f, 230f, 100f, Green, "PLAY", 48f);
            Ui.MakeButton(play.gameObject, () => EpisodePressed?.Invoke(s, i));
            IdlePulse.Attach(Tween.CenterPivot(play.rectTransform).gameObject, IdlePulse.Strong);
        }

        // ------------------------------------------------------------------ Dùng chung
        RectTransform Poster(RectTransform parent, float x, float y, float w, float h, float radius, float border, SeriesDef s, float shadeH, float titleSize)
        {
            var clip = Ui.Img("Poster / " + s.Title, parent, x, y, Ui.RoundedMask((int)w, (int)h, radius));
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var rt = clip.rectTransform;
            Cover(rt, posterOf?.Invoke(s.LevelIds[0]), w, h);
            Ui.Box("Shade", rt, 0f, h - shadeH, w, shadeH, Palette.WithAlpha(Palette.Ink, 0.55f), 0f);
            var title = Ui.Text("Title", rt, s.Title, w / 2f, h - shadeH + (shadeH - titleSize * 2.1f) / 2f, w - 20f, TextStyles.Bold, titleSize, Palette.White,
                titleSize >= 56f ? 4.3f : 0f, 1.05f, center: true);
            title.alignment = TextAlignmentOptions.Top;
            Ui.Box("Frame", parent, x, y, w, h, new Color(1f, 1f, 1f, 0f), radius, border);
            return rt;
        }

        /// <summary>Đồng xu Figma (x, y, cạnh v) — ảnh hud_coin có viền bóng trong suốt (đồng xu chiếm 107×103 / 154×152).</summary>
        public static Image Coin(Transform parent, Sprite coin, float x, float y, float v)
        {
            float k = v / 105f;
            return Ui.Img("Icon - Coin", parent, x - 25f * k, y - 22f * k, coin, 154f * k, 152f * k);
        }

        public static void Cover(RectTransform clip, Sprite sprite, float w, float h)
        {
            if (sprite == null) return;
            var size = sprite.rect.size;
            float k = Mathf.Max(w / size.x, h / size.y);
            Ui.ImgCentered("Art", clip, w / 2f, h / 2f, sprite, size.x * k, size.y * k).transform.SetAsFirstSibling();
        }

        static RoundedBox Button(RectTransform parent, string name, float x, float y, float w, float h, Color fill, string label, float size)
        {
            var b = Ui.Box(name, parent, x, y, w, h, fill, h / 2f, 6f);
            Ui.Text("Label", b.transform, label, w / 2f, (h - size * 1.05f) / 2f, w, TextStyles.Bold, size, Palette.White, size >= 56f ? 4.3f : 3.5f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            return b;
        }

        void Update()
        {
            t = Mathf.Repeat(t + Time.unscaledDeltaTime, Loop);
            float dot = MotionLibrary.Track("536:5", "536:43", "SCALE_XY").S(t, 1f);
            foreach (var d in bounceDots) if (d != null) d.localScale = new Vector3(dot, dot, 1f);
            foreach (var (rt, layer) in shakeLocks)
                if (rt != null) rt.localRotation = Quaternion.Euler(0f, 0f, -MotionLibrary.Track("536:5", layer, "ROTATION").S(t, 0f));
            UpdatePeek();
        }

        void UpdatePeek()
        {
            if (peekGirl == null || art.peekGirlWinkGrin == null) return;
            var viewport = scroll.viewport;
            var center = viewport.InverseTransformPoint(peekAvatar.TransformPoint(peekAvatar.rect.center));
            bool visible = center.y >= viewport.rect.yMin && center.y <= viewport.rect.yMax;
            peekTime = visible ? Mathf.Repeat(peekTime + Time.unscaledDeltaTime, Loop) : 0f;
            float phase = peekTime - PeekDelay;
            if (phase < 0f || phase >= 2f * PeekTransition + PeekGrinHold)
                peekGirl.sprite = art.peekGirl;
            else if (phase < PeekTransition || phase >= PeekTransition + PeekGrinHold)
                peekGirl.sprite = art.peekGirlWinkMid;
            else
                peekGirl.sprite = art.peekGirlWinkGrin;
        }
    }
}
