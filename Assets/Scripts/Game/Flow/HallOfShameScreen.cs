using System;
using System.Collections;
using System.Collections.Generic;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.Audio;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>Một ô trên board Hall of Shame (1 level = 1 ảnh).</summary>
    public sealed class ShameItem
    {
        public string LevelId, Label, Name, Line;
        public bool Unlocked, Innocent, IsNew;
        public Sprite Portrait;
        /// <summary>Số px (theo sprite) cắt ở đáy để bỏ khung bảng tên trong art (Figma: "chỉ thân nhân vật").</summary>
        public float CutBottom;
        public ShameRecord Record;
    }

    /// <summary>
    /// Hall of Shame (GDD §4.2 bảng Hall of Shame, Figma section 05 `533:2`): board polaroid cuộn dọc (`533:5`/`608:6`) và
    /// màn xem kẻ hãm (`533:464` / `533:688` / `533:955`) với 3 nút thả tim / ném trứng / ném cà chua, combo x20!/x50!!
    /// (`555:2`, `558:2`, `558:2224`). Toạ độ theo khung 1080×2340.
    /// </summary>
    public sealed class HallOfShameScreen : ScreenBase
    {
        public static readonly Color FrameWood = Palette.Hex(0xB97A4E), Cork = Palette.Hex(0xD9A974), CorkDot = Palette.Hex(0xB98250, 0.55f);
        public static readonly Color GuiltyPhoto = Palette.Hex(0xD8C5EF), InnocentPhoto = Palette.Hex(0xFFD6E8), LockedPhoto = Palette.Hex(0x8C7F7D);
        public static readonly Color StampRed = Palette.Hex(0xD6292E), StampGreen = Palette.Hex(0x7DBA2F), NoteRed = Palette.Hex(0xDB3333);
        static readonly Color BackFill = Palette.Hex(0xB49ACF), NotePaper = Palette.Hex(0xFFFCF5);
        static readonly Color[] CountColor = { Palette.Hex(0xE23070), Palette.Hex(0xD98C0D), Palette.Hex(0xDB3333) };
        static readonly float[] ThumbTilt = { -2.4f, 1.6f, 3f, 1.8f, -1.2f, -2.8f, -2.2f, 1.4f, 2.6f };
        const float GridTop = 34f, RowStep = 390f, ViewH = 1594f;
        static readonly float[] ColX = { 27f, 342f, 657f };

        FlowArt art;
        RectTransform boardRoot, culpritRoot, gridContent;
        ScrollRect scroll;
        RectTransform scrollThumb;
        TextMeshProUGUI coins, tickets, timer;
        List<ShameItem> items = new List<ShameItem>();
        Func<string, ShameThrow, int> onThrow;
        Action<string> onSeen;

        // màn xem kẻ hãm
        ShameItem current;
        RectTransform mugshot, photoArea, culpritBoard, fxLayer;
        readonly RectTransform[] throwIcons = new RectTransform[3], throwButtons = new RectTransform[3], tickets3 = new RectTransform[3];
        readonly TextMeshProUGUI[] counts = new TextMeshProUGUI[3];
        readonly RoundedBox[] ticketBoxes = new RoundedBox[3];
        readonly ShameCombo[] combos = { new ShameCombo(), new ShameCombo(), new ShameCombo() };
        readonly Image[] rings = new Image[3], ringTracks = new Image[3], halos = new Image[3];
        readonly float[] ringFill = new float[3], ringDrain = new float[3];
        float idleT;
        Vector3 boardRestPos;

        public event Action ShopPressed, MessagesPressed, SettingsPressed;
        internal event Action<string, ShameThrow, int> ComboReached;
        public bool InCulprit => current != null;

        public static HallOfShameScreen Build(Transform parent, FlowArt art, Func<string, ShameThrow, int> onThrow, Action<string> onSeen)
        {
            var s = Create<HallOfShameScreen>("Screen - Hall of Shame", parent);
            s.art = art; s.onThrow = onThrow; s.onSeen = onSeen;
            var root = (RectTransform)s.transform;
            Ui.Stretch("Background", root).gameObject.AddComponent<Image>().color = Palette.Cream;
            s.boardRoot = Ui.Stretch("View - Board", root);
            s.culpritRoot = Ui.Stretch("View - Culprit", root);
            return s;
        }

        public void SetHud(int gold, int ticketCount, string ticketTimer)
        {
            if (coins != null) coins.text = gold.ToString();
            if (tickets != null) tickets.text = ticketCount.ToString();
            if (timer != null) timer.text = ticketTimer;
        }

        /// <summary>Dựng lại board; mở board thì cuộn tới ảnh mới nhất (GDD).</summary>
        public void ShowBoard(List<ShameItem> list)
        {
            items = list ?? new List<ShameItem>();
            current = null;
            Clear(boardRoot); Clear(culpritRoot);
            boardRoot.gameObject.SetActive(true);
            culpritRoot.gameObject.SetActive(false);
            BuildBoard();
            int newest = -1;
            for (int i = 0; i < items.Count; i++) if (items[i].Unlocked) newest = i;
            Canvas.ForceUpdateCanvases();
            ScrollToRow(newest < 0 ? 0 : newest / 3);
        }

        static void Clear(RectTransform r)
        {
            for (int i = r.childCount - 1; i >= 0; i--) Destroy(r.GetChild(i).gameObject);
        }

        // ------------------------------------------------------------------ Board (533:5)
        void BuildBoard()
        {
            BuildHud(boardRoot);
            Ui.Text("Title", boardRoot, "HALL OF SHAME", 540f, 196f, 1060f, TextStyles.Bold, 118f, Palette.White, 8f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Box("Board - Frame", boardRoot, 30f, 410f, 1020f, 1650f, FrameWood, 44f, 6f);
            Ui.Box("Board - Cork", boardRoot, 58f, 438f, 964f, 1594f, Cork, 26f, 4f);
            var dots = Ui.Rect("Board - Cork Texture", boardRoot, 0f, 0f, 1080f, 2340f);
            for (int k = 0; k < 60; k++)
            {
                float x = 70f + (137f * k) % 930f, y = 450f + (263f * k) % 1560f;
                if (y > 1990f) continue;
                Ui.Box("Dot", dots, x, y, 10f, 8f, CorkDot, 4f);
            }

            var view = Ui.Rect("Scroll Viewport", boardRoot, 58f, 438f, 964f, ViewH);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            int rows = Mathf.Max(1, (items.Count + 2) / 3);
            float contentH = Mathf.Max(ViewH, GridTop + rows * RowStep + 10f);
            gridContent = Ui.Rect("Scroll Grid", view, 0f, 0f, 964f, contentH);
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = gridContent; scroll.viewport = view; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 40f;
            for (int i = 0; i < items.Count; i++) BuildPolaroid(gridContent, items[i], i);

            Ui.Box("Scroll Track", boardRoot, 1004f, 458f, 10f, 1554f, Palette.WithAlpha(Palette.Ink, 0.15f), 5f);
            float thumbH = Mathf.Clamp(1554f * ViewH / contentH, 120f, 1554f);
            scrollThumb = Ui.Box("Scroll Thumb", boardRoot, 1004f, 458f, 10f, thumbH, Palette.WithAlpha(Palette.Ink, 0.55f), 5f).rectTransform;
            scroll.onValueChanged.AddListener(_ => UpdateThumb());
            UpdateThumb();
        }

        void UpdateThumb()
        {
            if (scroll == null || scrollThumb == null) return;
            float h = scrollThumb.sizeDelta.y, k = 1f - Mathf.Clamp01(scroll.verticalNormalizedPosition);
            scrollThumb.anchoredPosition = new Vector2(1004f, -(458f + (1554f - h) * k));
        }

        void ScrollToRow(int row)
        {
            if (scroll == null || gridContent == null) return;
            float contentH = gridContent.sizeDelta.y, max = contentH - ViewH;
            if (max <= 0f) { scroll.verticalNormalizedPosition = 1f; return; }
            float y = Mathf.Clamp(GridTop + row * RowStep - (ViewH - RowStep) * 0.5f, 0f, max);
            scroll.verticalNormalizedPosition = 1f - y / max;
            UpdateThumb();
        }

        void BuildPolaroid(RectTransform parent, ShameItem it, int i)
        {
            float cx = ColX[i % 3] + 145f, cy = GridTop + (i / 3) * RowStep + 175f;
            var card = Ui.CenterRect("Polaroid / " + it.Label, parent, cx, cy, 290f, 342f, -ThumbTilt[i % ThumbTilt.Length]);
            Ui.Box("Card", card, 0f, 0f, 290f, 342f, Palette.White, 14f, 5f, 8f, 0.18f);
            var photo = Ui.Rect("Photo", card, 16f, 16f, 258f, 258f);
            Ui.Box("Fill", photo, 0f, 0f, 258f, 258f, !it.Unlocked ? LockedPhoto : it.Innocent ? InnocentPhoto : GuiltyPhoto, 8f);
            if (it.Unlocked)
            {
                Portrait(photo, it, 258f, 258f);
                if (it.Record != null && it.Record.Egg > 0) Ui.ImgCentered("Splat - Egg", photo, 204f, 203f, art.shameSplatEgg, 109f, 109f);
                if (it.Record != null && it.Record.Tomato > 0) Ui.ImgCentered("Splat - Tomato", photo, 60f, 62f, art.shameSplatTomato, 85f, 85f);
            }
            else Ui.ImgCentered("Icon - Lock", photo, 129f, 129f, art.shameLock, 92f, 92f);
            Ui.Box("Photo Border", photo, 0f, 0f, 258f, 258f, new Color(1f, 1f, 1f, 0f), 8f, 4f);
            Ui.Text("Title", card, it.Label, 145f, 278f, 280f, TextStyles.Bold, 40f, Palette.Ink, 0f, 1.2f, center: true).textWrappingMode = TextWrappingModes.NoWrap;
            Ui.ImgCentered("Pin", card, 145f, 6f, art.shamePin, 38f, 38f);
            if (it.Unlocked && it.IsNew)
            {
                var badge = Ui.CenterRect("Badge NEW", card, 252f, 6f, 101f, 50f, -4f);
                Ui.Box("Bg", badge, 0f, 0f, 101f, 50f, Palette.Hot, 25f, 4f);
                Ui.Text("NEW", badge, "NEW", 50.5f, 4f, 101f, TextStyles.Bold, 34f, Palette.White, 0f, 1.2f, center: true).textWrappingMode = TextWrappingModes.NoWrap;
            }
            if (it.Unlocked) Ui.MakeButton(card.gameObject, () => OpenCulprit(it), true, null, juice: true, dim: false);
        }

        /// <summary>Nhân vật trong ảnh: cao 88% khung, đáy chạm đáy ảnh, căn giữa; cắt bỏ bảng tên ở đáy sprite (mask = khung ảnh).</summary>
        public static Image Portrait(RectTransform photo, ShameItem it, float w, float h)
        {
            if (it.Portrait == null) return null;
            var mask = Ui.Img("Photo Art", photo, 0f, 0f, Ui.RoundedMask((int)w, (int)h, 8f), w, h);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var size = it.Portrait.rect.size;
            float body = Mathf.Max(1f, size.y - it.CutBottom);
            float k = h * 0.88f / body;
            float sw = size.x * k, sh = size.y * k;
            // đáy phần thân (sau khi cắt bảng tên) trùng đáy ảnh
            var img = Ui.Img("Art", mask.transform, (w - sw) * 0.5f, h - body * k, it.Portrait, sw, sh);
            img.preserveAspect = true;
            return img;
        }

        void BuildHud(RectTransform root)
        {
            var hud = Ui.Rect("HUD", root, 0f, -80f, 1080f, 400f);
            var coinPill = Ui.Box("Pill - Coins", hud, 83.97f, 145.35f, 235.08f, 88.78f, Palette.White, 44.4f, 5f);
            var coinIcon = Ui.Img("Icon - Coin", hud, 34, 114, art.hudCoin);
            coins = Ui.CoinBalance(hud, "0");
            Ui.MakeButton(Ui.Rect("Hit - Coins", hud, 34f, 114f, 286f, 152f).gameObject, () => ShopPressed?.Invoke(), true,
                new[] { coinPill.rectTransform, coinIcon.rectTransform, coins.rectTransform });
            Ui.Box("Pill - Lives", hud, 390.49f, 139.41f, 258.51f, 84.16f, Palette.White, 42f, 5f);
            Ui.Img("Bubble - Lives", hud, 365, 139.6f, art.hudBubble);
            Ui.Img("Icon / Heart", hud, 391, 160.6f, art.hudHeart);
            Ui.Box("Shape - Circle", hud, 428, 196.59f, 41.3f, 41f, Palette.White, 20.5f, 4f);
            tickets = Ui.Text("Tickets", hud, "5", 448.65f, 202f, 40, TextStyles.Bold, 32, Palette.Ink, 0f, 1f, center: true);
            timer = Ui.Text("Timer", hud, "FULL", 545f, 157.5f, 150, TextStyles.Bold, 48, Palette.Ink, 0f, 1f, center: true);
            var add = Ui.Img("Button - Add Messages", hud, 618, 147, art.hudAdd);
            Ui.MakeButton(add.gameObject, () => MessagesPressed?.Invoke(), tapSound: false);
            var gear = Ui.Img("Button - Settings", hud, 929, 143.7f, art.hudGear);
            Ui.MakeButton(gear.gameObject, () => SettingsPressed?.Invoke(), tapSound: false);
        }

        // ------------------------------------------------------------------ Xem kẻ hãm (533:464)
        public void OpenCulprit(ShameItem it)
        {
            if (it == null || !it.Unlocked) return;
            current = it;
            it.IsNew = false;
            onSeen?.Invoke(it.LevelId);
            Clear(culpritRoot);
            boardRoot.gameObject.SetActive(false);
            culpritRoot.gameObject.SetActive(true);
            if (!culpritRoot.TryGetComponent(out MusicQuietZone _)) culpritRoot.gameObject.AddComponent<MusicQuietZone>();
            for (int i = 0; i < 3; i++) { combos[i].Reset(); ringFill[i] = 0f; }
            BuildCulprit(it);
        }

        /// <summary>Back: rời màn xem → lau sạch vết ném (GDD), về board.</summary>
        public void BackToBoard()
        {
            if (current == null) return;
            ShowBoard(items);
        }

        void BuildCulprit(ShameItem it)
        {
            var root = culpritRoot;
            var back = Ui.Box("Button - Back", root, 40f, 70f, 116f, 116f, BackFill, 58f, 5f);
            Ui.ImgCentered("Icon", back.transform, 58f, 58f, art.seriesBack, 80f, 80f);
            Ui.MakeButton(back.gameObject, BackToBoard);
            Ui.Text("Title", root, it.Label, 180f, 89.5f, 400f, TextStyles.Bold, 64f, Palette.White, 4.3f, 1.2f).textWrappingMode = TextWrappingModes.NoWrap;

            culpritBoard = Ui.Rect("Board (shake)", root, 0f, 0f, 1080f, 1420f);
            Tween.CenterPivot(culpritBoard);
            culpritBoard.pivot = new Vector2(0.5f, 0.5f);
            boardRestPos = culpritBoard.localPosition;
            Ui.Box("Board - Frame", culpritBoard, 60f, 250f, 960f, 1150f, FrameWood, 44f, 6f);
            Ui.Box("Board - Cork", culpritBoard, 86f, 276f, 908f, 1098f, Cork, 26f, 4f);

            // Mugshot xoay 2° (CSS rotate(2deg) = cùng chiều kim đồng hồ → Unity −2)
            mugshot = Ui.CenterRect("Mugshot", culpritBoard, 524.08f, 791.94f, 700f, 900f, -2f);
            Ui.Box("Card", mugshot, 0f, 0f, 700f, 900f, Palette.White, 20f, 6f);
            // Photo 628×700, tâm (526.31, 727.98) → trong hệ card (tâm 350, 450): lệch (+2.2, −63.96) quay ngược −2°
            photoArea = Ui.Rect("Photo", mugshot, 36f, 22f, 628f, 700f);
            Ui.Box("Fill", photoArea, 0f, 0f, 628f, 700f, it.Innocent ? InnocentPhoto : GuiltyPhoto, 10f);
            if (!it.Innocent)
                for (int i = 0; i < 6; i++)
                {
                    float y = 52f + 95f * i;
                    Ui.Box("Height Line " + (180 - 10 * i), photoArea, 0f, y, 628f, 3f, Palette.WithAlpha(Palette.Ink, 0.35f), 0f);
                    Ui.Text("Height " + (180 - 10 * i), photoArea, (180 - 10 * i).ToString(), 26f, y - 34f, 80f, TextStyles.SemiBold, 26f, Palette.Ink, 0f, 1.2f)
                        .textWrappingMode = TextWrappingModes.NoWrap;
                }
            Portrait(photoArea, it, 628f, 700f);
            fxLayer = Ui.Rect("FX - Splats", photoArea, 0f, 0f, 628f, 700f);
            fxLayer.gameObject.AddComponent<RectMask2D>();
            Ui.Box("Photo Border", photoArea, 0f, 0f, 628f, 700f, new Color(1f, 1f, 1f, 0f), 10f, 4f);
            Ui.Text("Name", mugshot, string.IsNullOrEmpty(it.Name) ? "???" : it.Name, 350f, 760f, 680f, TextStyles.Bold, 86f, Palette.Ink, 0f, 1.2f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;

            // Con dấu (558:4459): xoay 18.7° CSS → Unity −18.7
            var stampColor = it.Innocent ? StampGreen : StampRed;
            var stamp = Ui.CenterRect("Stamp · " + (it.Innocent ? "INNOCENT" : "GUILTY"), culpritBoard, 683.69f, 454.88f, it.Innocent ? 420f : 353.4f, 110.2f, -18.7f);
            float sw = stamp.sizeDelta.x;
            Ui.Box("Outer", stamp, 0f, 0f, sw, 110.2f, new Color(1f, 1f, 1f, 0f), 19f).SetBorder(Palette.WithAlpha(stampColor, 0.95f), 9.5f);
            Ui.Box("Inner", stamp, 13.3f, 13.3f, sw - 26.6f, 83.6f, new Color(1f, 1f, 1f, 0f), 11.4f).SetBorder(Palette.WithAlpha(stampColor, 0.95f), 3.8f);
            var stampText = Ui.Text("Label", stamp, it.Innocent ? "INNOCENT" : "GUILTY", sw * 0.5f, 18f, sw, TextStyles.Bold, 68.4f, Palette.WithAlpha(stampColor, 0.95f), 0f, 1.1f, center: true);
            stampText.characterSpacing = 8f; stampText.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Img("Pin", culpritBoard, 514f, 300f, art.shamePin, 52f, 52f);

            // Charge note (554:10) xoay −0.63° CSS → Unity +0.63
            var note = Ui.CenterRect("Charge Note", root, 529.8f, 1529.18f, 760f, 150f, 0.63f);
            Ui.Box("Note Paper", note, 0f, 0f, 760f, 150f, NotePaper, 14f, 5f, 8f, 0.25f);
            var accent = it.Innocent ? StampGreen : NoteRed;
            Ui.Box("Accent", note, 28f, 20f, 8f, 110f, accent, 4f);
            var label = Ui.Text("Label", note, it.Innocent ? "VERDICT" : "GUILTY OF", 62f, 22f, 400f, TextStyles.Bold, 28f, accent, 0f, 1.2f);
            label.characterSpacing = 6f; label.textWrappingMode = TextWrappingModes.NoWrap;
            var line = Ui.Text("Line", note, it.Line ?? "", 62f, 58f, 680f, TextStyles.SemiBold, 50f, Palette.Ink, 0f, 1.2f);
            line.textWrappingMode = TextWrappingModes.NoWrap; line.enableAutoSizing = true; line.fontSizeMin = 32f; line.fontSizeMax = 50f;

            var btnSprites = new[] { art.shameBtnLove, art.shameBtnEgg, art.shameBtnTomato };
            var iconSprites = new[] { art.shameIconLove, art.shameIconEgg, art.shameIconTomato };
            float[] iconSize = { 130f, 136.5f, 136.5f };
            string[] names = { "LOVE", "EGG", "TOMATO" };
            for (int i = 0; i < 3; i++)
            {
                float x = 95f + 310f * i;
                halos[i] = Ui.ImgCentered("Hot Halo", root, x + 125f, 1795f, GlowSprite(), 360f, 360f);
                halos[i].color = new Color(1f, 0.83f, 0.25f, 0f);
                ringTracks[i] = Ring(root, x + 125f, 1795f, Palette.WithAlpha(Palette.Ink, 0f));
                rings[i] = Ring(root, x + 125f, 1795f, Palette.Hot);
                var btn = Ui.Img("Button - Throw " + names[i], root, x, 1670f, btnSprites[i], 250f, 250f);
                throwButtons[i] = Tween.CenterPivot(btn.rectTransform);
                var icon = Ui.ImgCentered("Icon", btn.transform, 125f, 120f, iconSprites[i], iconSize[i], iconSize[i]);
                icon.preserveAspect = true;
                throwIcons[i] = icon.rectTransform;
                int k = i;
                Ui.MakeButton(btn.gameObject, () => Throw((ShameThrow)k), false, null, juice: false);
                var ticket = Ui.Box("Ticket · " + names[i], root, x + 50f, 1894f, 150f, 62f, Palette.Cream, 31f, 5f);
                ticketBoxes[i] = ticket;
                tickets3[i] = Tween.CenterPivot(ticket.rectTransform);
                counts[i] = Ui.Text("Count", ticket.transform, (it.Record?.Count((ShameThrow)i) ?? 0).ToString(), 75f, 3f, 150f, TextStyles.Bold, 44f, CountColor[i], 0f, 1.2f, center: true);
                counts[i].textWrappingMode = TextWrappingModes.NoWrap;
                Tween.CenterPivot(counts[i].rectTransform);
            }
        }

        Image Ring(RectTransform root, float cx, float cy, Color c)
        {
            var img = Ui.ImgCentered("Combo Ring", root, cx, cy, RingSprite(), 300f, 300f);
            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Bottom; img.fillClockwise = true; img.fillAmount = 0f;
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Gap * 180f);   // hở đáy đối xứng
            img.color = c;
            return img;
        }
        const float Gap = 0.12f;

        // ------------------------------------------------------------------ Ném
        void Throw(ShameThrow kind)
        {
            if (current == null) return;
            int i = (int)kind;
            int n = onThrow != null ? onThrow(current.LevelId, kind) : 0;
            counts[i].text = n.ToString();
            int tier = combos[i].Tap(Time.unscaledTime);
            if (tier > 0) ComboReached?.Invoke(current.LevelId, kind, combos[i].Streak);
            GameAudio.Throw(kind == ShameThrow.Love);
            StartCoroutine(PressButton(i));
            StartCoroutine(PopDigit(counts[i].rectTransform));
            if (kind == ShameThrow.Love)
            {
                // 555:2: mỗi lần bấm bay lên 2 tim (vòng 2: 3 tim) từ nút, lắc trái/phải xen kẽ rồi mờ — không dán lên ảnh
                int n2 = combos[i].Streak > ShameCombo.Lap ? 3 : 2;
                for (int k = 0; k < n2; k++) StartCoroutine(FloatHeart(k, 0.07f + 0.05f * k));
                if (tier >= 1) { StartCoroutine(BurstHearts(tier)); StartCoroutine(PinkGlow(tier)); }
            }
            else StartCoroutine(ThrowProjectile(i, kind, RandomTarget(kind), tier));
            if (tier >= 1) StartCoroutine(Milestone(i, tier));
            if (tier == 2 && kind != ShameThrow.Love) StartCoroutine(Finisher(kind));
        }

        Vector2 RandomTarget(ShameThrow kind)
        {
            // vùng mặt/thân giữa ảnh (local photoArea: x trái→phải, y trên→xuống)
            return new Vector2(UnityEngine.Random.Range(110f, 520f), UnityEngine.Random.Range(140f, 600f));
        }

        Vector3 PhotoWorld(Vector2 local) => photoArea.TransformPoint(new Vector3(local.x, -local.y, 0f));

        IEnumerator PressButton(int i)
        {
            var b = throwButtons[i]; var t = tickets3[i];
            yield return MotionLibrary.Play(0.3f, 0.5f, s =>
            {
                if (b == null) return;
                float k = MotionLibrary.Track("558:2", "558:137", "SCALE_XY").S(s, 1f);
                b.localScale = new Vector3(k, k, 1f);
                if (t != null) t.localScale = new Vector3(MotionLibrary.Track("558:2", "558:176", "SCALE_X").S(s, 1f), MotionLibrary.Track("558:2", "558:176", "SCALE_Y").S(s, 1f), 1f);
            });
        }

        static IEnumerator PopDigit(RectTransform d)
        {
            yield return MotionLibrary.Play(0.3f, 0.53f, s =>
            {
                if (d == null) return;
                float k = MotionLibrary.Track("558:2", "558:333", "SCALE_XY").S(s, 1f);
                d.localScale = new Vector3(k, k, 1f);
            });
        }

        IEnumerator ThrowProjectile(int i, ShameThrow kind, Vector2 local, int tier)
        {
            var sprite = kind == ShameThrow.Egg ? art.shameIconEgg : art.shameIconTomato;
            var from = throwIcons[i].position;
            var to = PhotoWorld(local);
            var p = Spawn("Projectile", sprite, 120f, from);
            var tx = MotionLibrary.Track("558:2", "558:587", "TRANSLATION_X");
            var ty = MotionLibrary.Track("558:2", "558:587", "TRANSLATION_Y");
            float ex = tx != null ? (float)tx.LastValue : -215f, ey = ty != null ? (float)ty.LastValue : -1229f;
            yield return MotionLibrary.Play(0.33f, 0.61f, s =>
            {
                if (p == null) return;
                float fx = tx.S(s, 0f) / ex, fy = ty.S(s, 0f) / ey;
                p.rectTransform.position = new Vector3(Mathf.LerpUnclamped(from.x, to.x, fx), Mathf.LerpUnclamped(from.y, to.y, fy), 0f);
                p.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -MotionLibrary.Track("558:2", "558:587", "ROTATION").S(s, 0f));
                float k = MotionLibrary.Track("558:2", "558:587", "SCALE_XY").S(s, 1f);
                p.rectTransform.localScale = new Vector3(k, k, 1f);
            });
            if (p != null) Destroy(p.gameObject);
            if (fxLayer == null) yield break;
            GameAudio.Splat(kind == ShameThrow.Egg);
            Shake(tier >= 1 ? 1.6f : 1f);
            var splatColor = kind == ShameThrow.Egg ? new Color(1f, 0.85f, 0.3f) : NoteRed;
            StartCoroutine(Impact(local, Color.white));
            StartCoroutine(Droplets(local, splatColor, 4));
            float size = UnityEngine.Random.Range(150f, 260f) * (kind == ShameThrow.Egg ? 1f : 0.9f);
            yield return Splat(kind == ShameThrow.Egg ? art.shameSplatEgg : art.shameSplatTomato, local, size, UnityEngine.Random.Range(-25f, 25f), "558:2", "558:623", 0.61f, 2.51f);
        }

        /// <summary>Bẹp: scale nảy, giữ, chảy xuống (TRANSLATION_Y theo cỡ) rồi mờ — track Splat 558:623 / GIANT Splat 558:1822.</summary>
        IEnumerator Splat(Sprite sprite, Vector2 local, float size, float rot, string frame, string layer, float from, float to)
        {
            if (fxLayer == null) yield break;
            var img = Ui.ImgCentered("Splat", fxLayer, local.x, local.y, sprite, size, size);
            img.preserveAspect = true;
            var rt = img.rectTransform;
            rt.localRotation = Quaternion.Euler(0f, 0f, rot);
            float drip = size / 218f;
            yield return MotionLibrary.Play(from, to, s =>
            {
                if (rt == null) return;
                rt.localScale = new Vector3(MotionLibrary.Track(frame, layer, "SCALE_X").S(s, 1f), MotionLibrary.Track(frame, layer, "SCALE_Y").S(s, 1f), 1f);
                rt.anchoredPosition = new Vector2(local.x, -local.y - MotionLibrary.Track(frame, layer, "TRANSLATION_Y").S(s, 0f) * drip * 0.5f);
                img.color = new Color(1f, 1f, 1f, MotionLibrary.Track(frame, layer, "OPACITY").S(s, 1f));
            });
            if (rt != null) Destroy(rt.gameObject);
        }

        /// <summary>Tim bay (555:583 lệch trái / 555:612 lệch phải): 65 px, tâm (192.5, 1755), bay lên ~820–1140 px, lắc ±14°/±12°, mờ sau 0.9 s.</summary>
        IEnumerator FloatHeart(int k, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            string layer = k % 2 == 0 ? "555:583" : "555:612";
            var l = MotionLibrary.Layer("555:2", layer);
            float t0 = k % 2 == 0 ? 0.37f : 0.42f;
            var tx = l?.Track("TRANSLATION_X"); var ty = l?.Track("TRANSLATION_Y");
            float ex = tx != null ? (float)tx.LastValue : -80f, ey = ty != null ? (float)ty.LastValue : -820f;
            float wantX = Mathf.Sign(ex) * UnityEngine.Random.Range(80f, 100f), wantY = -UnityEngine.Random.Range(820f, 1140f);
            var img = Ui.ImgCentered("Float Heart", culpritRoot, 192.5f, 1755f, art.shameIconLove, 65f, 65f);
            img.preserveAspect = true;
            var rt = img.rectTransform;
            var basePos = rt.anchoredPosition;
            yield return MotionLibrary.Play(t0, t0 + 1.4f, s =>
            {
                if (rt == null) return;
                float x = tx.S(s, 0f) / ex * wantX, y = ty.S(s, 0f) / ey * wantY;
                rt.anchoredPosition = basePos + new Vector2(x, -y);
                rt.localRotation = Quaternion.Euler(0f, 0f, -l.Track("ROTATION").S(s, 0f));
                float sc = l.Track("SCALE_XY").S(s, 1f);
                rt.localScale = new Vector3(sc, sc, 1f);
                img.color = new Color(1f, 1f, 1f, l.Track("OPACITY").S(s, 0f));
            });
            if (rt != null) Destroy(rt.gameObject);
        }

        /// <summary>Nổ tim ở mốc (555:1403…): x20 = 8 tim bán kính 360, x50 = 12 tim bán kính 420, 44 px, toả từ tâm ảnh.</summary>
        IEnumerator BurstHearts(int tier)
        {
            int n = tier == 2 ? 12 : 8; float r = tier == 2 ? 420f : 360f;
            var l = MotionLibrary.Layer("555:2", "555:1403");
            var center = photoArea.TransformPoint(new Vector3(314f, -350f, 0f));
            var list = new List<(RectTransform rt, Image img, Vector2 dir)>();
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2f / n;
                var h = Ui.ImgCentered("Burst Heart", culpritRoot, 0f, 0f, art.shameIconLove, 44.2f, 44.2f);
                h.preserveAspect = true;
                h.rectTransform.position = center;
                list.Add((h.rectTransform, h, new Vector2(Mathf.Cos(a), Mathf.Sin(a))));
            }
            var tx = l?.Track("TRANSLATION_X");
            float ex = tx != null ? (float)tx.LastValue : 360f;
            float px = culpritRoot.lossyScale.x;
            yield return MotionLibrary.Play(1.1f, 1.85f, s =>
            {
                float d = tx.S(s, 0f) / ex * r, sc = l.Track("SCALE_XY").S(s, 1f), al = l.Track("OPACITY").S(s, 0f);
                foreach (var (rt, img, dir) in list)
                {
                    if (rt == null) continue;
                    rt.position = center + new Vector3(dir.x, -dir.y, 0f) * d * px;
                    rt.localScale = new Vector3(sc, sc, 1f);
                    img.color = new Color(1f, 1f, 1f, al);
                }
            });
            foreach (var (rt, _, _) in list) if (rt != null) Destroy(rt.gameObject);
        }

        /// <summary>Quầng hồng phủ ảnh ở mốc (555:1308: 628×700, opacity 0.35 ở x20 / 0.5 ở x50).</summary>
        IEnumerator PinkGlow(int tier)
        {
            if (photoArea == null) yield break;
            var g = Ui.Box("Pink Glow", photoArea, 0f, 0f, 628f, 700f, Palette.WithAlpha(Palette.Pink, 0f), 10f);
            g.transform.SetSiblingIndex(Mathf.Max(0, photoArea.childCount - 2));   // dưới viền ảnh
            float from = tier == 2 ? 2.1f : 1.1f, to = tier == 2 ? 2.7f : 1.7f;
            yield return MotionLibrary.Play(from, to, s => { if (g != null) g.Fill = Palette.WithAlpha(Palette.Pink, MotionLibrary.Track("555:2", "555:1308", "OPACITY").S(s, 0f)); });
            if (g != null) Destroy(g.gameObject);
        }

        Image Spawn(string name, Sprite sprite, float size, Vector3 world)
        {
            var img = Ui.ImgCentered(name, culpritRoot, 0f, 0f, sprite, size, size);
            img.preserveAspect = true;
            img.rectTransform.position = world;
            return img;
        }

        IEnumerator Impact(Vector2 local, Color c)
        {
            var ring = Ui.ImgCentered("Impact Ring", fxLayer, local.x, local.y, RingSprite(), 120f, 120f);
            ring.color = c;
            var rt = ring.rectTransform;
            yield return MotionLibrary.Play(0.61f, 0.83f, s =>
            {
                if (rt == null) return;
                float k = MotionLibrary.Track("558:2", "558:612", "SCALE_XY").S(s, 1f);
                rt.localScale = new Vector3(k, k, 1f);
                ring.color = Palette.WithAlpha(c, MotionLibrary.Track("558:2", "558:612", "OPACITY").S(s, 0f));
            });
            if (rt != null) Destroy(rt.gameObject);
        }

        IEnumerator Droplets(Vector2 local, Color c, int n)
        {
            var list = new List<(RectTransform rt, Image img, float dir)>();
            for (int k = 0; k < n; k++)
            {
                var d = Ui.ImgCentered("Droplet", fxLayer, local.x, local.y, GlowSprite(), 22f, 22f);
                d.color = c;
                float dir = (k % 2 == 0 ? 1f : -1f) * UnityEngine.Random.Range(0.5f, 1.2f);
                list.Add((d.rectTransform, d, dir));
            }
            var tx = MotionLibrary.Track("558:2", "558:646", "TRANSLATION_X");
            float ex = tx != null ? Mathf.Abs((float)tx.LastValue) : 103f;
            yield return MotionLibrary.Play(0.61f, 1.06f, s =>
            {
                foreach (var (rt, img, dir) in list)
                {
                    if (rt == null) continue;
                    float x = Mathf.Abs(tx.S(s, 0f)) / ex * 103f * dir;
                    float y = MotionLibrary.Track("558:2", "558:646", "TRANSLATION_Y").S(s, 0f) * Mathf.Abs(dir);
                    rt.anchoredPosition = new Vector2(local.x + x, -local.y - y);
                    img.color = Palette.WithAlpha(c, MotionLibrary.Track("558:2", "558:646", "OPACITY").S(s, 0f));
                }
            });
            foreach (var (rt, _, _) in list) if (rt != null) Destroy(rt.gameObject);
        }

        Coroutine shaking;
        void Shake(float strength)
        {
            if (culpritBoard == null) return;
            if (shaking != null) StopCoroutine(shaking);
            shaking = StartCoroutine(ShakeRun(strength));
        }

        IEnumerator ShakeRun(float strength)
        {
            yield return MotionLibrary.Play(0.61f, 0.81f, s =>
            {
                if (culpritBoard == null) return;
                culpritBoard.localPosition = boardRestPos + new Vector3(MotionLibrary.Track("558:2", "558:191", "TRANSLATION_X").S(s, 0f) * strength * 0.5f, 0f, 0f);
                culpritBoard.localRotation = Quaternion.Euler(0f, 0f, -MotionLibrary.Track("558:2", "558:191", "ROTATION").S(s, 0f) * strength);
            });
            if (culpritBoard != null) { culpritBoard.localPosition = boardRestPos; culpritBoard.localRotation = Quaternion.identity; }
        }

        /// <summary>Mốc x20! / x50!! (dùng motion x5!/x10!! của Figma): dấu combo nảy (558:1697 / 558:2130), bộ đếm lóe vàng rồi về màu thường, rung mạnh, scale board.</summary>
        IEnumerator Milestone(int i, int tier)
        {
            var countText = counts[i];
            countText.color = Palette.Gold;
            StartCoroutine(Bump(tier));
            GameAudio.ComboStamp(tier == 2);
            float cx = 95f + 310f * i + 125f + 43f;
            float size = tier == 2 ? 140f : 110f;
            // Figma: chữ Fredoka Bold có viền nâu ink (như tiêu đề) — viền ~6 % cỡ chữ
            var stamp = Ui.Text(tier == 2 ? "Combo Stamp x50!!" : "Combo Stamp x20!", culpritRoot, tier == 2 ? $"x{ShameCombo.Max}!!" : $"x{ShameCombo.Lap}!", cx, 1325f - size * 0.6f, 500f, TextStyles.Bold, size,
                tier == 2 ? Palette.Hex(0xFFC22E) : Palette.Hot, size * 0.06f, 1.2f, center: true);
            stamp.textWrappingMode = TextWrappingModes.NoWrap;
            var rt = Tween.CenterPivot(stamp.rectTransform);
            var basePos = rt.anchoredPosition;
            rt.localRotation = Quaternion.Euler(0f, 0f, 8f);
            // tim: 555:1309 / 555:1579 · trứng & cà chua: 558:1697 / 558:2130
            bool love = i == (int)ShameThrow.Love;
            string frame = love ? "555:2" : "558:2";
            string layer = love ? (tier == 2 ? "555:1579" : "555:1309") : (tier == 2 ? "558:2130" : "558:1697");
            float from = love ? (tier == 2 ? 2.1f : 1.1f) : (tier == 2 ? 2.56f : 1.4f);
            float to = love ? (tier == 2 ? 3.35f : 1.9f) : (tier == 2 ? 3.81f : 2.1f);
            yield return MotionLibrary.Play(from, to, s =>
            {
                if (rt == null) return;
                rt.localScale = new Vector3(MotionLibrary.Track(frame, layer, "SCALE_X").S(s, 1f), MotionLibrary.Track(frame, layer, "SCALE_Y").S(s, 1f), 1f);
                rt.anchoredPosition = basePos + new Vector2(0f, -MotionLibrary.Track(frame, layer, "TRANSLATION_Y").S(s, 0f));
                stamp.alpha = MotionLibrary.Track(frame, layer, "OPACITY").S(s, 0f);
                if (s > from + 0.35f && countText != null) countText.color = CountColor[i];
            });
            if (rt != null) Destroy(rt.gameObject);
            if (countText != null) countText.color = CountColor[i];
            if (tier == 2) combos[i].Reset();
        }

        IEnumerator Bump(int tier)
        {
            float from = tier == 2 ? 2.51f : 1.41f, to = tier == 2 ? 2.81f : 1.7f;
            yield return MotionLibrary.Play(from, to, s =>
            {
                if (culpritBoard == null) return;
                culpritBoard.localScale = new Vector3(MotionLibrary.Track("558:2", "558:191", "SCALE_X").S(s, 1f), MotionLibrary.Track("558:2", "558:191", "SCALE_Y").S(s, 1f), 1f);
            });
            if (culpritBoard != null) culpritBoard.localScale = Vector3.one;
        }

        /// <summary>Cú chốt x50 riêng từng món: trứng khổng lồ rơi (558:1791), cà chua khổng lồ ném xoáy, nổ tim.</summary>
        IEnumerator Finisher(ShameThrow kind)
        {
            var center = new Vector2(314f, 380f);
            if (kind == ShameThrow.Love)
            {
                Shake(1.8f);
                var hearts = new List<(RectTransform rt, Vector2 dir)>();
                for (int k = 0; k < 20; k++)
                {
                    float a = k * Mathf.PI * 2f / 20f + UnityEngine.Random.Range(-0.15f, 0.15f);
                    var h = Ui.ImgCentered("Burst Heart", culpritRoot, 0f, 0f, art.shameIconLove, 70f, 70f);
                    h.preserveAspect = true;
                    h.rectTransform.position = PhotoWorld(center);
                    hearts.Add((h.rectTransform, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(280f, 460f)));
                }
                var start = PhotoWorld(center);
                float px = photoArea.lossyScale.x;
                yield return Tween.Run(0.9f, k =>
                {
                    foreach (var (rt, dir) in hearts)
                    {
                        if (rt == null) continue;
                        rt.position = start + (Vector3)(dir * Tween.OutCubic(k)) * px + Vector3.down * (k * k * 160f * px);
                        float s = k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) * 0.5f;
                        rt.localScale = new Vector3(s, s, 1f);
                        var img = rt.GetComponent<Image>(); img.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((k - 0.6f) / 0.4f));
                    }
                }, t => t);
                foreach (var (rt, _) in hearts) if (rt != null) Destroy(rt.gameObject);
                yield break;
            }

            bool egg = kind == ShameThrow.Egg;
            var giant = Spawn(egg ? "GIANT egg (drop)" : "GIANT tomato", egg ? art.shameIconEgg : art.shameIconTomato, 380f, PhotoWorld(center));
            var land = PhotoWorld(center);
            var fromBtn = throwIcons[(int)kind].position;
            float pxs = photoArea.lossyScale.y;
            yield return MotionLibrary.Play(2.13f, 2.51f, s =>
            {
                if (giant == null) return;
                var rt = giant.rectTransform;
                float k = (s - 2.13f) / 0.38f;
                if (egg)
                {
                    rt.position = land + Vector3.up * (-MotionLibrary.Track("558:2", "558:1791", "TRANSLATION_Y").S(s, 0f) * pxs);
                    rt.localRotation = Quaternion.Euler(0f, 0f, -MotionLibrary.Track("558:2", "558:1791", "ROTATION").S(s, 0f));
                    rt.localScale = new Vector3(MotionLibrary.Track("558:2", "558:1791", "SCALE_X").S(s, 1f), MotionLibrary.Track("558:2", "558:1791", "SCALE_Y").S(s, 1f), 1f);
                }
                else
                {
                    // ném xoáy từ nút: cung + 2 vòng xoay, to dần
                    var pos = Vector3.LerpUnclamped(fromBtn, land, k * k);
                    pos.x += Mathf.Sin(k * Mathf.PI) * 160f * pxs;
                    rt.position = pos;
                    rt.localRotation = Quaternion.Euler(0f, 0f, 720f * k);
                    float sc = Mathf.Lerp(0.35f, 1.1f, k);
                    rt.localScale = new Vector3(sc, sc, 1f);
                }
            });
            if (giant != null) Destroy(giant.gameObject);
            GameAudio.GiantSplat(egg);
            Shake(2.4f);
            StartCoroutine(Flash(egg ? new Color(1f, 0.9f, 0.35f) : NoteRed));
            StartCoroutine(Droplets(center, egg ? new Color(1f, 0.85f, 0.3f) : NoteRed, 10));
            yield return Splat(egg ? art.shameSplatEgg : art.shameSplatTomato, center, 640f, 0f, "558:2", "558:1822", 2.51f, 5.11f);
        }

        IEnumerator Flash(Color c)
        {
            var f = Ui.Stretch("Impact Flash", culpritRoot).gameObject.AddComponent<Image>();
            f.raycastTarget = false;
            yield return MotionLibrary.Play(2.51f, 3.11f, s => { if (f != null) f.color = Palette.WithAlpha(c, MotionLibrary.Track("558:2", "558:2001", "OPACITY").S(s, 0f)); });
            if (f != null) Destroy(f.gameObject);
        }

        // ------------------------------------------------------------------ Idle + combo ring
        void Update()
        {
            if (current == null || throwIcons[0] == null) return;
            idleT = Mathf.Repeat(idleT + Time.unscaledDeltaTime, 3f);
            string[] layers = { "533:615", "533:621", "533:627" };
            float now = Time.unscaledTime;
            for (int i = 0; i < 3; i++)
            {
                // icon lơ lửng ~10 px, nghiêng ~4° lệch pha (533:464)
                var ic = throwIcons[i];
                ic.anchoredPosition = new Vector2(125f, -120f - MotionLibrary.Track("533:464", layers[i], "TRANSLATION_Y").S(idleT, 0f));
                ic.localRotation = Quaternion.Euler(0f, 0f, -MotionLibrary.Track("533:464", layers[i], "ROTATION").S(idleT, 0f));

                // vòng combo hở đáy: 5 bấm = 1 vòng; vòng 2 vàng đè lên; ngưng ~1 s thì tụt
                if (combos[i].Expired(now)) combos[i].Reset();
                // tiến độ theo mốc: 20 lần bấm đầy vòng 1, thêm 30 lần đầy vòng 2 — mỗi lần bấm nhích đều một nấc
                float target = ShameCombo.Progress(combos[i].Streak);
                // chạy mượt: tăng dần ease-out (~0.2 s mỗi nấc 1/5 vòng); khi tụt thì rút về 0 đều trong ~0.6 s (Figma 2.8 → 3.4 s)
                if (target >= ringFill[i]) ringFill[i] = Mathf.Lerp(ringFill[i], target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
                else ringFill[i] = Mathf.MoveTowards(ringFill[i], target, Time.unscaledDeltaTime * Mathf.Max(0.5f, ringDrain[i] / 0.6f));
                if (target >= ringFill[i] - 0.001f) ringDrain[i] = ringFill[i];
                float lap1 = Mathf.Clamp01(ringFill[i]), lap2 = Mathf.Clamp01(ringFill[i] - 1f);
                ringTracks[i].fillAmount = 1f - Gap;
                ringTracks[i].color = Palette.WithAlpha(Palette.Ink, ringFill[i] > 0.001f ? 0.15f : 0f);
                bool second = lap2 > 0.001f;
                rings[i].fillAmount = (second ? lap2 : lap1) * (1f - Gap);
                rings[i].color = second ? Palette.Gold : Palette.Hot;
                if (second) { ringTracks[i].color = Palette.Hot; }
                halos[i].color = new Color(1f, 0.83f, 0.25f, combos[i].Streak >= ShameCombo.Lap ? 0.45f + 0.1f * Mathf.Sin(now * 9f) : 0f);
                ticketBoxes[i].Fill = combos[i].Streak >= ShameCombo.Lap ? Palette.Pink : Palette.Cream;
            }
        }

        // ------------------------------------------------------------------ Sprite tự vẽ (vòng, glow)
        static Sprite ring, glow;
        static Sprite RingSprite() => ring != null ? ring : ring = Procedural(256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01((0.06f - Mathf.Abs(r - 0.9f)) * 40f);
        });
        static Sprite GlowSprite() => glow != null ? glow : glow = Procedural(64, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01((1f - r) * 3f);
        });

        static Sprite Procedural(int n, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) / n * 2f - 1f, y = (j + 0.5f) / n * 2f - 1f;
                    px[j * n + i] = new Color(1, 1, 1, alpha(x, y));
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
