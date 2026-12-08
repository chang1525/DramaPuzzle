using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.Audio;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Core.Session;
using DramaPuzzle.Game.Board;
using DramaPuzzle.Game.Content;
using DramaPuzzle.Game.Flow;
using DramaPuzzle.Game.Popups;
using DramaPuzzle.Game.Save;
using DramaPuzzle.Game.Services;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// Màn Gameplay (Figma 238:616) dựng theo toạ độ khung 1080×2340, nối LevelSession (luật) + Wallet (economy).
    /// Domain là nguồn thật: UI chỉ phản hồi theo SessionEvent (GDD §9).
    /// </summary>
    public sealed partial class GameplayScreen : MonoBehaviour
    {
        [Header("Nội dung")]
        public LevelPackage package;
        public GameplayArt art;
        public ActorVisualSettings actorSettings;
        public AdSimulator ads;
        public Camera uiCamera;

        [Header("Thời gian (Claude chọn, chỉnh khi test)")]
        public float snapSeconds = 0.14f;
        public float returnSeconds = 0.25f;
        public float revealLeadIn = 0.9f;
        public float revealMinHold = 2.6f;

        /// <summary>false khi chạy profile thử (dev) — không ghi file.</summary>
        public bool persist = true;

        // Luồng (AppFlow gắn): Home → popup Quit; xong level (đã nhận thưởng) → level kế; No Thanks khi hết vé → Out of Tickets
        public Action HomePressed, LevelFinished, OutOfTicketsRequested, AdsPressed;
        /// <summary>HUD trên Drama Exposed: nút + của ô Message và đồng hồ hồi vé.</summary>
        public Action MessagesPressed;
        public Func<string> TicketTimer;
        /// <summary>Thắng (trước khi lưu): levelId + nameMap của lượt — Hall of Shame lưu tên lượt thắng đầu (GDD §2.6).</summary>
        public Action<string, IReadOnlyDictionary<string, string>> Won;
        /// <summary>Bấm nút Note/Character Help: AppFlow quyết định vào chế độ chọn hay mở popup mua.</summary>
        public Action<HintType> HelpPressed;

        // dựng bởi Build()
        [SerializeField, HideInInspector] BoardView board;
        [SerializeField, HideInInspector] TrayView tray;
        [SerializeField, HideInInspector] NotesPanel notes;
        [SerializeField, HideInInspector] MainRevealView mainReveal;
        [SerializeField, HideInInspector] DragController drag;
        [SerializeField, HideInInspector] Image[] hearts;
        [SerializeField, HideInInspector] TextMeshProUGUI epTag, notesTag, noteBadge, revealBadge;
        [SerializeField, HideInInspector] RoundedBox noteBadgeBox, revealBadgeBox;
        [SerializeField, HideInInspector] RectTransform dragLayer, popupLayer, overlayLayer;
        [SerializeField, HideInInspector] DramaExposedPopup dramaExposed;
        [SerializeField, HideInInspector] OutOfLivesPopup outOfLives;

        GameObject adsButton;
        RectTransform enterTray, enterNoteButton, enterRevealButton, enterAdsButton, enterNotesTag;
        RectTransform idleAds, idleSign, idleAdsLabel;
        Vector2 signRest, adsLabelRest;
        GameplayEnterMotion enterMotion;
        EnterBanner enterBanner;
        LevelDefinition level;
        LevelLayout layout;
        LevelSession session;
        Wallet wallet;
        ProfileStore store;
        InterstitialPolicy interstitial;
        bool inputLocked;
        bool winFlowStarted;
        /// <summary>Khoá kéo thả trong lúc hiệu ứng đặt nhân vật chạy (§8.5: ≤ ~1 s ở lượt thường).</summary>
        float feelLockUntil;
        /// <summary>Feel 03 đang chạy → Main Reveal đợi (§8.5.3: sau đó mới tới Main Reveal).</summary>
        bool finalFeelRunning;
        readonly System.Random feelRng = new System.Random();
        /// <summary>§8.5.1a combo đặt đúng liên tiếp (cửa sổ 7 s, đồng hồ dừng khi khoá/pause/popup).</summary>
        readonly ComboCounter combo = new ComboCounter();
        int lastCombo = 1;
        float gameplayClock;
        float idleTime, notesIdleTime, notesIdleBlend, adsIdleBlend;
        readonly Dictionary<string, Coroutine> reactions = new Dictionary<string, Coroutine>();
        readonly Dictionary<string, (GameplayIdleMotion.ActorTrack track, float offset)> idleTracks =
            new Dictionary<string, (GameplayIdleMotion.ActorTrack track, float offset)>();

        public LevelSession Session => session;
        public Wallet Wallet => wallet;
        /// <summary>Số tập hiển thị = vị trí trong catalog (L005 là EP.04), không phải level.number của dữ liệu.</summary>
        int Episode => episodeNumber > 0 ? episodeNumber : level?.Number ?? 1;
        int episodeNumber;

        // ------------------------------------------------------------------ Dựng UI
        public bool IsBuilt => board != null && tray != null && notes != null && mainReveal != null;

        [ContextMenu("Build UI")]
        public void Build()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var ch = transform.GetChild(i).gameObject;
                DestroyImmediate(ch);
            }
            var root = (RectTransform)transform;

            var bg = Ui.Stretch("Background", root).gameObject.AddComponent<Image>();
            bg.color = Palette.Cream; bg.raycastTarget = false;

            // Board 1080×1610 (Scene - Gameplay)
            var boardRt = Ui.Rect("Board", root, 0, 0, 1080, 1610);
            board = boardRt.gameObject.AddComponent<BoardView>();

            // Nút Help (L1–L2 chưa mở: số lượt 0 → badge "+") và ADS — Figma 284:183/184/185
            var noteBtn = Ui.Box("Button - Note Hint", root, 30, 1415, 128, 128, Palette.White, 36f, 5f, 8f, 0.14f);
            enterNoteButton = noteBtn.rectTransform;
            var ni = Ui.Img("Icon", noteBtn.transform, 0, 0, art.iconNoteHint);
            CenterIn(ni.rectTransform, 101.6f - 30f, 1478.5f - 1415f);
            noteBadgeBox = Ui.Box("Badge", noteBtn.transform, 88, 86, 54, 54, Palette.Hot, 27f, 4f);
            noteBadge = Ui.Text("Count", noteBadgeBox.transform, "3", 27, 11, 54, TextStyles.Bold, 32, Palette.White, 2.5f, 1f, center: true);
            Ui.MakeButton(noteBtn.gameObject, () => { if (CanUseUi) HelpPressed?.Invoke(HintType.Note); },
                tapWhen: () => CanUseUi && HasHint(HintType.Note));

            var revBtn = Ui.Box("Button - Reveal Hint", root, 178, 1415, 128, 128, Palette.White, 36f, 5f, 8f, 0.14f);
            enterRevealButton = revBtn.rectTransform;
            var ri = Ui.Img("Icon", revBtn.transform, 0, 0, art.iconRevealHint);
            CenterIn(ri.rectTransform, 242f - 178f, 1479f - 1415f);
            revealBadgeBox = Ui.Box("Badge", revBtn.transform, 88, 86, 54, 54, Palette.Lime, 27f, 4f);
            revealBadge = Ui.Text("Count", revealBadgeBox.transform, "+", 27, 11, 54, TextStyles.Bold, 32, Palette.White, 2.5f, 1f, center: true);
            Ui.MakeButton(revBtn.gameObject, () => { if (CanUseUi) HelpPressed?.Invoke(HintType.Character); },
                tapWhen: () => CanUseUi && HasHint(HintType.Character));

            BuildAdsButton(root);

            // Khay
            enterTray = Ui.Box("Art - Tray Background", root, -10, 1590, 1100, 760, Palette.Tray, 0f, 6f).rectTransform;
            var vp = Ui.Rect("Tray Viewport", root, 0, 1500, 1080, 300);
            vp.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect("Tray Content", vp, 0, 0, 4000, 300);
            tray = vp.gameObject.AddComponent<TrayView>();
            tray.Bind(vp, content, art.cardBackground, actorSettings);

            // Notes
            var panelRt = Ui.Rect("Panel - Notes", root, 24, 1850, 1032, 462);
            Ui.Box("Background", panelRt, 0, 0, 1032, 462, Palette.White, 44f, 5f);
            var nvp = Ui.Rect("Viewport", panelRt, 0, 5, 1032, 452);
            nvp.gameObject.AddComponent<RectMask2D>();
            var hitbg = nvp.gameObject.AddComponent<Image>(); hitbg.color = new Color(1, 1, 1, 0);
            var ncontent = Ui.Rect("Content", nvp, 0, 0, 1032, 452);
            var sr = panelRt.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.viewport = nvp; sr.content = ncontent;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f;
            var track = Ui.Box("Shape - Scroll Track", panelRt, 1000, 36, 14, 200, Palette.Lilac, 7f);
            var thumb = Ui.Box("Part - Scroll Thumb", track.transform, 0, 0, 14, 76, Palette.Lavender, 7f, 3f);
            notes = panelRt.gameObject.AddComponent<NotesPanel>();
            notes.Bind(sr, ncontent, (RectTransform)thumb.transform);
            notes.sprites = new NoteRow.Sprites { tailPink = art.tailPink, tailWhite = art.tailWhite, tailLilac = art.tailLilac,
                check = art.iconCheck, lockIcon = art.iconLock, thread = art.noteThread };

            var tag = Ui.Box("Tag - Notes", root, 44, 1800, 415, 92, Palette.Lavender, 200f, 5f, 9f, 0.16f);
            enterNotesTag = tag.rectTransform;
            notesTag = Ui.Text("Title", tag.transform, "EP.01 NOTES", 207.5f, 15, 415, TextStyles.Bold, 55, Palette.White, 3.5f, 1.05f, center: true);
            notesTag.textWrappingMode = TextWrappingModes.NoWrap;

            // Main Reveal (§2.3, Figma 564:487): dựng sẵn, ẩn tới khi thắng
            mainReveal = MainRevealView.Build(root, panelRt, tag.rectTransform, noteBtn.rectTransform, revBtn.rectTransform, enterAdsButton);

            // HUD
            Ui.Box("HUD - Lives", root, 44, 76, 214, 92, Palette.White, 46f, 5f);
            hearts = new[]
            {
                Ui.Img("Heart 1", root, 88.5f, 97.4f, art.heartFull),
                Ui.Img("Heart 2", root, 159.5f, 97.4f, art.heartFull),
            };
            var ep = Ui.Box("Tag - Episode", root, 654, 74.5f, 246, 95, Palette.Pink, 200f, 5f, 9f, 0.16f);
            epTag = Ui.Text("Title", ep.transform, "EP.01", 123, 15, 246, TextStyles.Bold, 58, Palette.White, 5.5f, 1.05f, center: true);
            var home = Ui.Box("Button - Home", root, 930, 64, 116, 116, Palette.White, 38f, 5f, 9f, 0.14f);
            Ui.Img("Icon", home.transform, 18, 19, art.iconHome);
            Ui.MakeButton(home.gameObject, () => { if (session != null && session.State == SessionState.Active && !inputLocked) { drag.Cancel(); HomePressed?.Invoke(); } }, tapSound: false);

            dragLayer = Ui.Stretch("Drag Layer", root);
            BuildTutorial(root);
            BuildHintTutorial();
            popupLayer = Ui.Stretch("Popup Layer", root);
            overlayLayer = Ui.Stretch("Overlay Layer", root);
            dramaExposed = DramaExposedPopup.Build(popupLayer, art);
            outOfLives = OutOfLivesPopup.Build(popupLayer, art);

            drag = gameObject.GetComponent<DragController>() ?? gameObject.AddComponent<DragController>();
            drag.tray = tray; drag.dragLayer = dragLayer; drag.uiCamera = uiCamera; drag.actorSettings = actorSettings;
            if (ads != null) ads.overlayParent = overlayLayer;

            // Chế độ chọn Help: banner + vùng bắt chạm (board cho Character Help, khung Notes cho Note Help)
            hintBanner = Ui.Rect("Hint Banner", root, 240, 215, 600, 96);
            Ui.Box("Background", hintBanner, 0, 0, 600, 96, Palette.Pink, 48f, 5f, 9f, 0.16f);
            hintBannerText = Ui.Text("Label", hintBanner, "TAP AN EMPTY SPOT", 300, 26, 580, TextStyles.Bold, 40, Palette.White, 3.2f, 1.05f, center: true);
            hintBannerText.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.MakeButton(hintBanner.gameObject, CancelHint, true, null, false);
            hintBoardCatcher = Ui.Rect("Hint Catcher - Board", root, 0, 0, 1080, 1400).gameObject;   // phủ tới sát hàng nút Help (1405): ô thấp nhất của scene vẫn chạm được
            Ui.MakeButton(hintBoardCatcher, OnHintBoardTapped, true, null, false).targetGraphic.raycastTarget = true;
            hintNotesCatcher = Ui.Rect("Hint Catcher - Notes", root, 24, 1850, 1032, 462).gameObject;
            Ui.MakeButton(hintNotesCatcher, OnHintNotesTapped, true, null, false).targetGraphic.raycastTarget = true;
            hintBanner.SetParent(overlayLayer.parent, false);
            hintBanner.SetSiblingIndex(overlayLayer.GetSiblingIndex());
            hintBanner.gameObject.SetActive(false); hintBoardCatcher.SetActive(false); hintNotesCatcher.SetActive(false);
            hintBoardCatcher.transform.SetSiblingIndex(dragLayer.GetSiblingIndex());
            hintNotesCatcher.transform.SetSiblingIndex(dragLayer.GetSiblingIndex());
        }

        void BuildAdsButton(RectTransform root)
        {
            enterAdsButton = Ui.Rect("Button - Reward Ad", root, 927.3f, 1407f, 121f, 129f);
            adsButton = enterAdsButton.gameObject;
            idleAds = Ui.CenterRect("Ads Visual", enterAdsButton, 60.5f, 64.5f, 121f, 129f);
            idleSign = idleAdsLabel = null;
            if (art.adsTile != null && art.adsSign != null && art.adsLabel != null)
            {
                Ui.Img("Tile", idleAds, -10.9f, -4.9f, art.adsTile);
                idleSign = Ui.ImgCentered("Art - No Ads Sign", idleAds, 59.8f, 52.8f, art.adsSign).rectTransform;
                idleAdsLabel = Ui.CenterRect("ADS", idleAds, 60f, 99f, 92f, 50f);
                Ui.Img("Lettering", idleAdsLabel, -4.5f, 4.1f, art.adsLabel);
                signRest = idleSign.anchoredPosition;
                adsLabelRest = idleAdsLabel.anchoredPosition;
            }
            else
            {
                Ui.ImgCentered("ADS", idleAds, 60.5f, 64.5f, art.buttonAds);
            }
            Ui.MakeButton(adsButton, () => { if (CanUseUi) AdsPressed?.Invoke(); }, tapSound: false);
        }

        // ------------------------------------------------------------------ Help (chọn mục tiêu)
        RectTransform hintBanner;
        TextMeshProUGUI hintBannerText;
        GameObject hintBoardCatcher, hintNotesCatcher;
        HintType? hintMode;

        bool CanUseUi => session != null && session.State == SessionState.Active && !inputLocked;

        public bool HasHint(HintType t) => wallet != null && (t == HintType.Character ? wallet.Profile.CharacterHints > 0 : wallet.Profile.NoteHints > 0);
        public void RefreshBadges() { if (wallet != null) UpdateHelpBadges(); }
        public void SetAdsButtonVisible(bool on) { if (adsButton != null) adsButton.SetActive(on); }

        /// <summary>Vào chế độ chọn: Character Help = chạm ô trống trên board; Note Help = chạm một clue đang mở. Chạm banner để huỷ.</summary>
        public void BeginHint(HintType t)
        {
            if (!CanUseUi || !HasHint(t)) return;
            CancelHint();
            hintMode = t;
            hintBannerText.text = t == HintType.Character ? "TAP AN EMPTY SPOT" : "TAP A CLUE";
            hintBanner.gameObject.SetActive(true);
            if (t == HintType.Character) { hintBoardCatcher.SetActive(true); board.ShowSlotMarkers(true); }
            else hintNotesCatcher.SetActive(true);
            OnHintModeBegan(t);
        }

        public void CancelHint()
        {
            if (hintMode == null && !hintBanner.gameObject.activeSelf) return;
            if (hintMode == HintType.Character) board.ShowSlotMarkers(false);
            hintMode = null;
            hintBanner.gameObject.SetActive(false); hintBoardCatcher.SetActive(false); hintNotesCatcher.SetActive(false);
            OnHintModeCancelled();
        }

        static Vector2 PointerPos() => UnityEngine.InputSystem.Pointer.current != null ? UnityEngine.InputSystem.Pointer.current.position.ReadValue() : Vector2.zero;

        void OnHintBoardTapped()
        {
            if (hintMode != HintType.Character || !CanUseUi) return;
            var pt = board.ScreenToBoard(PointerPos(), uiCamera);
            string best = null; float bestD = 150f;
            foreach (var id in session.TrayActorIds)
            {
                var sl = session.SlotOf(id);
                float d = Mathf.Sqrt((sl.X - pt.X) * (sl.X - pt.X) + (sl.Y - pt.Y) * (sl.Y - pt.Y));
                if (d < bestD) { bestD = d; best = id; }
            }
            if (best == null) { Track("help_blocked", ("help_type", HintType.Character), ("reason", "no_valid_slot")); CancelHint(); return; }
            if (!wallet.TryUseHint(HintType.Character)) { CancelHint(); return; }
            CancelHint();
            ApplyHelp(session.UseCharacterHelp(best), HintType.Character, best);
            OnHintUsed(HintType.Character);
        }

        void OnHintNotesTapped()
        {
            if (hintMode != HintType.Note || !CanUseUi) return;
            var clue = notes.ClueAt(PointerPos(), uiCamera);
            if (clue == null) return; // chạm ngoài dòng clue: giữ chế độ chọn
            if (session.GetClueState(clue) != ClueState.Active) { Track("help_blocked", ("help_type", HintType.Note), ("reason", "clue_inactive"), ("clue_id", clue)); return; }
            if (!wallet.TryUseHint(HintType.Note)) { CancelHint(); return; }
            var outcome = session.UseNoteHelp(clue);
            if (!outcome.Success) { wallet.RefundHint(HintType.Note); Track("help_blocked", ("help_type", HintType.Note), ("reason", "clue_has_no_target"), ("clue_id", clue)); return; } // hoàn lại lượt nếu clue không còn gì để điền
            CancelHint();
            ApplyHelp(outcome, HintType.Note, clue);
            OnHintUsed(HintType.Note);
        }

        void ApplyHelp(HelpOutcome outcome, HintType type, string target)
        {
            if (!outcome.Success) return;
            if (metrics != null) metrics.Helps++;
            Track("help_used", ("help_type", type), ("target_id", target),
                ("placed_by_help", outcome.Events.Count(e => e is PlacementCorrect)), ("placed_count", PlacedCount()));
            TrackDomainEvents(outcome.Events);
            AudioManager.Play(Sfx.HintUse);
            UpdateHelpBadges();
            Process(outcome.Events);
            PersistAttempt();
        }

        void PlaceByHelp(string actorId)
        {
            var actor = level.FindActor(actorId);
            if (actor == null) return;
            var slot = session.SlotOf(actorId);
            tray.Remove(actorId);
            board.RemoveSlotMarker(actorId);
            var sprite = package.GetSprite(actorId, session.CurrentAssetOf(actorId));
            var card = tray.Find(actorId);
            var from = card != null ? card.Actor.Rect.TransformPoint(card.Actor.Rect.rect.center) : board.BoardToWorld(slot);
            var view = board.Place(actor, slot, LayoutApplier.ScaleOf(actor, layout), sprite, session.Names[actorId]);
            PlayPlacedFeel(view, from, 0.75f, 1); // đặt bằng Hint: không cộng combo → pháo thường như combo 1
        }

        static void CenterIn(RectTransform r, float cx, float cy) =>
            r.anchoredPosition = new Vector2(cx - r.sizeDelta.x / 2f, -(cy - r.sizeDelta.y / 2f));

        // ------------------------------------------------------------------ Vòng đời
        /// <summary>AppFlow gắn dịch vụ dùng chung (profile/ví/quảng cáo xen) trước khi Begin.</summary>
        public void Bind(Wallet w, ProfileStore s, InterstitialPolicy ip)
        {
            wallet = w; store = s; interstitial = ip;
            if (art != null) MotionLibrary.Init(art.motionSpec);
            BurstFx.Prewarm();
            drag.CanInteract = () => !inputLocked && Time.unscaledTime >= feelLockUntil && session != null && session.State == SessionState.Active;
            drag.Dropped = OnDropped;
            drag.CardPressed = () => AudioManager.Play(Sfx.DragPick);
            drag.DragBegan = () => { TrackFirstDrag(); CancelHint(); board.ShowSlotMarkers(true); };
            drag.DragEnded = () => board.ShowSlotMarkers(false);
            notes.NameTapped -= OnNameTapped;
            notes.NameTapped += OnNameTapped;
            notes.NameTapped -= TutorialNameTapped;
            notes.NameTapped += TutorialNameTapped;
        }

        void Update()
        {
            if (session != null && session.State == SessionState.Active && !inputLocked)
            {
                gameplayClock += Time.unscaledDeltaTime;
                if (metrics != null && !Tracking.Backgrounded && TrackingModalOpen?.Invoke() != true && ads?.Busy != true)
                    metrics.ActiveSeconds += Time.unscaledDeltaTime;
            }
            // §8.5.1a: đồng hồ combo dừng khi khoá animation, popup, app xuống nền (dt kẹp 0.1 s)
            if (CanUseUi && Time.unscaledTime >= feelLockUntil && !AudioManager.AnyPopup) combo.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        void LateUpdate()
        {
            if (session == null) return;
            float dt = Time.unscaledDeltaTime;
            if (CanUseUi && enterMotion == null)
            {
                idleTime = Mathf.Repeat(idleTime + dt, GameplayIdleMotion.IdleDuration);
                if (notes.HasOpenChildClue)
                    notesIdleTime = Mathf.Repeat(notesIdleTime + dt, GameplayIdleMotion.NotesDuration);
            }
            ApplyIdle(dt);
        }

        /// <summary>Samples Gameplay Idle and, if open, Notes Open at a known time for frame capture.</summary>
        public void IdlePose(float seconds)
        {
            if (session == null) return;
            idleTime = Mathf.Repeat(seconds, GameplayIdleMotion.IdleDuration);
            notesIdleTime = Mathf.Repeat(seconds, GameplayIdleMotion.NotesDuration);
            ApplyIdle(GameplayIdleMotion.BlendSeconds);
        }

        void ApplyIdle(float dt)
        {
            bool playing = CanUseUi && enterMotion == null;
            bool notesOpen = notes.HasOpenChildClue;
            float step = dt / GameplayIdleMotion.BlendSeconds;
            notesIdleBlend = Mathf.MoveTowards(notesIdleBlend, notesOpen ? 1f : 0f, step);
            adsIdleBlend = Mathf.MoveTowards(adsIdleBlend, playing && !notesOpen ? 1f : 0f, step);
            bool actorsCanMove = playing && !drag.IsDragging;
            foreach (var view in board.Actors)
            {
                var id = view.ActorId;
                var track = idleTracks[id];
                bool actorPlays = actorsCanMove && view.ActiveEffects == 0 && !view.IsBouncing && !reactions.ContainsKey(id);
                var pose = actorPlays
                    ? GameplayIdleMotion.SampleActor(track.track, idleTime + track.offset, notesIdleTime,
                        track.offset == 0f ? notesIdleBlend : 0f)
                    : Vector2.zero;
                view.ApplyIdle(pose, actorPlays, step);
            }

            idleAds.localScale = Vector3.one * Mathf.Lerp(1f, GameplayIdleMotion.SampleAdsScale(idleTime), adsIdleBlend);
            if (idleSign == null) return;
            var sign = GameplayIdleMotion.SampleSign(idleTime) * adsIdleBlend;
            idleSign.anchoredPosition = signRest + Vector2.up * sign.x;
            idleSign.localRotation = Quaternion.AngleAxis(sign.y, Vector3.forward);
            var label = GameplayIdleMotion.SampleAdsLabel(idleTime);
            idleAdsLabel.anchoredPosition = adsLabelRest + Vector2.up * (label.z * adsIdleBlend);
            idleAdsLabel.localScale = Vector3.Lerp(Vector3.one, new Vector3(label.x, label.y, 1f), adsIdleBlend);
        }

        /// <summary>
        /// Vào level: bắt đầu lượt (vé / 100 Gold) hoặc nối lại lượt dở (khôi phục snapshot, không thu phí).
        /// Trả NeedTicketChoice / NotEnoughGold khi chưa vào được (AppFlow hiện Out of Tickets); khi đó UI không đổi.
        /// </summary>
        public StartResult Begin(LevelPackage pkg, bool payGold = false, bool lockInput = false, int episode = 0, string entrySource = null, string seriesId = null)
        {
            var loadClock = System.Diagnostics.Stopwatch.StartNew();
            var parsed = LevelParser.Parse(pkg.levelJson != null ? pkg.levelJson.text : string.Empty);
            ParsedLevelForTracking = parsed.Level != null;
            Tracking?.Record("level_load_result", ("level_id", pkg.levelId), ("level_number", episode),
                ("level_version", parsed.Level?.Version), ("series_id", seriesId), ("phase", "parse"), ("elapsed_ms", loadClock.ElapsedMilliseconds),
                ("result", parsed.Level != null ? "success" : "error"));
            if (parsed.Level == null)
            {
                Debug.LogError($"[Gameplay] {pkg.levelId} lỗi dữ liệu: {string.Join("; ", parsed.Issues)}");
                return StartResult.NotEnoughGold;
            }
            var lv = parsed.Level;
            var r = wallet.StartAttempt(lv.Id, payGold);
            if (r == StartResult.OtherAttemptInProgress)
            {
                var old = wallet.Profile.Attempt;
                wallet.EndAttemptAsLoss("switch_level");
                if (metrics != null) TrackEnd("quit", "switch_level");
                else Tracking?.Record("level_end", ("attempt_id", old.AttemptId), ("level_id", old.LevelId),
                    ("result", "quit"), ("reason", "switch_level"), ("partial_metrics", true));
                r = wallet.StartAttempt(lv.Id, payGold);
            }
            Debug.Log($"[Gameplay] StartAttempt {lv.Id}: {r} · Gold {wallet.Profile.Gold} · Ticket {wallet.Profile.Tickets}");
            if (r == StartResult.NeedTicketChoice || r == StartResult.NotEnoughGold || r == StartResult.OtherAttemptInProgress) return r;

            package = pkg;
            level = lv;
            episodeNumber = episode;
            layout = pkg.layoutJson != null ? LayoutSerializer.FromJson(pkg.layoutJson.text) : null;
            gameplayClock = 0f;
            winFlowStarted = false;
            ResetFeel();
            bool hadHints = wallet.Profile.HintsGranted;
            wallet.EnsureHintsUnlocked(Episode); // tập 3+: tặng 3 lượt mỗi loại, một lần (GDD §5.3)
            hintsJustGranted = !hadHints && wallet.Profile.HintsGranted;

            LevelSession restored = r == StartResult.Resumed ? AttemptSession.TryRestore(wallet.Profile, level, layout) : null;
            session = restored ?? new LevelSession(level, layout, NameAssigner.Assign(level, new System.Random()));
            if (restored != null) Debug.Log($"[Gameplay] Nối lại {level.Id}: {session.Lives} tim, đã đặt {level.Movables.Count(m => session.IsPlaced(m.Id))}/{level.Movables.Count()}");
            TrackAttempt(r, entrySource, seriesId, restored != null);
            PersistAttempt();

            inputLocked = lockInput;
            CancelEntrance();
            SetupView(animateNotes: false);
            outOfLives.Close(); dramaExposed.Close();
            if (session.IsWon) StartCoroutine(MainReveal());          // tắt game ngay lúc thắng
            else if (session.State == SessionState.OutOfLives) ShowOutOfLives();
            return r;
        }

        /// <summary>Rời Gameplay (về Main): dừng mọi coroutine/popup của màn, khoá input.</summary>
        public void Teardown()
        {
            StopAllCoroutines();
            tutorialRun = null;
            StopTutorial();
            ResetHintTutorial();
            ResetFeel();
            CancelEntrance();
            reactions.Clear();
            if (hintBanner != null) CancelHint();
            if (drag != null) drag.Cancel();
            if (outOfLives != null) outOfLives.Close();
            if (dramaExposed != null) dramaExposed.Close();
            if (mainReveal != null) mainReveal.HideImmediate();
            inputLocked = true;
            if (session != null) ApplyIdle(GameplayIdleMotion.BlendSeconds);
            session = null;
            metrics = null;
            TrackingContext = null;
            TrackingAttemptId = null;
        }

        /// <summary>Mở khoá kéo thả khi motion vào level kết thúc.</summary>
        public void Unlock()
        {
            if (session == null || session.State != SessionState.Active) return;
            inputLocked = false;
            TrackReady();
            StartTutorialIfNeeded();
            StartHintTutorialIfNeeded();
        }

        internal bool PrepareEntrance(EnterBanner banner, int episode)
        {
            enterMotion = GameplayEnterMotion.Create();
            if (enterMotion == null) return false;
            enterBanner = banner;
            banner.Prepare(episode);

            int i = 0;
            foreach (var actor in board.Actors) enterMotion.BindActor(actor.Rect, i++);
            for (i = 0; i < tray.Cards.Count; i++) enterMotion.BindCard(tray.Cards[i].Root, i);
            enterMotion.Bind("434:191", enterTray);
            enterMotion.Bind("434:650", (RectTransform)notes.transform);
            enterMotion.BindNotes(notes.Rows);
            enterMotion.Bind("434:691", enterNotesTag);
            enterMotion.Bind("434:708", enterNoteButton);
            enterMotion.Bind("434:726", enterRevealButton);
            enterMotion.Bind("434:742", enterAdsButton);
            enterMotion.Bind("434:752", banner.Dim);
            enterMotion.Bind("434:1017", banner.Banner);
            PoseEntrance(0f);
            return true;
        }

        internal void PlayEntrance(Action onFinished) => StartCoroutine(RunEntrance(onFinished));

        IEnumerator RunEntrance(Action onFinished)
        {
            if (enterMotion != null)
            {
                yield return Tween.Run(enterMotion.Duration, progress =>
                {
                    float time = progress * enterMotion.Duration;
                    PoseEntrance(time);
                    enterBanner.Notify(time);
                }, Tween.Linear);
            }
            CancelEntrance();
            Unlock();
            onFinished?.Invoke();
        }

        /// <summary>Applies a pose while the entry is prepared, for frame capture.</summary>
        public void PoseEntrance(float time) => enterMotion?.Pose(time);

        void CancelEntrance()
        {
            enterMotion?.Restore();
            enterMotion = null;
            if (enterBanner != null) enterBanner.Hide();
            enterBanner = null;
        }

        /// <summary>Dựng lại board / khay / Notes / tim theo session hiện tại (lượt mới hoặc khôi phục giữa chừng).</summary>
        void SetupView(bool animateNotes = true)
        {
            foreach (var c in reactions.Values) if (c != null) StopCoroutine(c);
            reactions.Clear();
            idleTracks.Clear();
            if (mainReveal != null) mainReveal.HideImmediate();
            int fixedIndex = 0, movableIndex = 0;
            int fixedCount = level.Actors.Count(a => a.Type == ActorType.Fixed);
            foreach (var actor in level.Actors)
            {
                bool fixedActor = actor.Type == ActorType.Fixed;
                idleTracks.Add(actor.Id, GameplayIdleMotion.AssignTrack(fixedActor, fixedActor ? fixedIndex++ : movableIndex++, fixedCount));
            }
            idleTime = notesIdleTime = notesIdleBlend = adsIdleBlend = 0f;
            var names = session.Names;

            board.Show(level, layout, package, names, showMovablesAtSlots: false);
            foreach (var v in board.Actors.ToList()) // pose cuối của reaction đã chạy (khôi phục)
            {
                var sp = package.GetSprite(v.ActorId, session.CurrentAssetOf(v.ActorId));
                if (sp != null) v.SetSprite(sp);
            }
            foreach (var a in level.Actors.Where(a => a.Type == ActorType.Movable && session.IsPlaced(a.Id)))
                board.Place(a, session.SlotOf(a.Id), LayoutApplier.ScaleOf(a, layout), package.GetSprite(a.Id, session.CurrentAssetOf(a.Id)), names[a.Id]);
            SetupSlotMarkers();
            tray.Clear();
            foreach (var id in session.TrayActorIds)
                tray.Add(id, package.GetSprite(id, session.CurrentAssetOf(id)), names[id], 1f, package);
            notes.ResetShown();
            notes.Refresh(session, animate: animateNotes);
            epTag.text = $"EP.{Episode:00}";
            notesTag.text = $"EP.{Episode:00} NOTES";
            UpdateHearts(false);
            UpdateHelpBadges();
            AudioManager.Intensity(Progress01());
            AudioManager.LowLives(session.Lives <= 1);
        }

        float Progress01()
        {
            int total = level.Movables.Count();
            return total == 0 ? 0f : level.Movables.Count(m => session.IsPlaced(m.Id)) / (float)total;
        }

        /// <summary>Hình "?" (Figma Prop - Mystery) ở mọi slot Movable còn trống; chỉ hiện khi đang kéo, đặt đúng thì biến mất.</summary>
        void SetupSlotMarkers() =>
            board.SetSlotMarkers(session.TrayActorIds.Select(id => (id, session.SlotOf(id), LayoutApplier.ScaleOf(level.FindActor(id), layout))), art.slotMystery);

        void Save() { if (persist && store != null) store.Save(wallet.Profile); }

        /// <summary>Ghi snapshot lượt dở vào profile + file (tim, nhân vật đã đặt, reaction, tên) — dùng khi tắt/mở lại giữa chừng.</summary>
        void PersistAttempt()
        {
            AttemptSession.Store(wallet.Profile, session);
            Save();
        }

        void UpdateHelpBadges()
        {
            SetBadge(noteBadgeBox, noteBadge, wallet.Profile.NoteHints);
            SetBadge(revealBadgeBox, revealBadge, wallet.Profile.CharacterHints);
        }

        static void SetBadge(RoundedBox box, TextMeshProUGUI t, int count)
        {
            box.Fill = count > 0 ? Palette.Hot : Palette.Lime;
            t.text = count > 0 ? count.ToString() : "+";
        }

        void UpdateHearts(bool animate)
        {
            for (int i = 0; i < hearts.Length; i++)
            {
                bool full = i < session.Lives;
                var target = full ? art.heartFull : art.heartEmpty;
                if (hearts[i].sprite != target && animate) StartCoroutine(HeartPop(hearts[i], target));
                else hearts[i].sprite = target;
            }
        }

        IEnumerator HeartPop(Image heart, Sprite to)
        {
            yield return Tween.Shake(heart.transform, 6f, 0.25f);
            heart.sprite = to;
            heart.transform.localScale = Vector3.one * 1.25f;
            yield return Tween.Scale(heart.transform, 1f, 0.2f, Tween.OutBack);
        }

        // ------------------------------------------------------------------ Kéo thả
        void OnDropped(string actorId, ActorView ghost, Vector2 screen)
        {
            var point = board.ScreenToBoard(screen, uiCamera);
            var outcome = session.Drop(actorId, point);
            Debug.Log($"[Gameplay] Drop {actorId} @ {point} → {outcome.Result} (slot {outcome.TargetSlot})");
            switch (outcome.Result)
            {
                case DropResult.Correct: lastCombo = combo.RegisterCorrect(); GameAudio.Correct(Progress01(), lastCombo, session.IsWon); break;
                case DropResult.Wrong: combo.Break(); GameAudio.Wrong(); break;
                default: AudioManager.Play(Sfx.DragCancel); break;
            }
            TrackDrop(actorId, outcome);
            PersistAttempt(); // lưu ngay để tắt game giữa chừng vẫn đúng
            switch (outcome.Result)
            {
                case DropResult.Correct: StartCoroutine(PlaceCorrect(actorId, ghost, outcome.Events)); break;
                case DropResult.Wrong: StartCoroutine(ReturnToTray(actorId, ghost, true, outcome.Events)); break;
                default: StartCoroutine(ReturnToTray(actorId, ghost, false, outcome.Events)); break;
            }
        }

        IEnumerator PlaceCorrect(string actorId, ActorView ghost, IReadOnlyList<SessionEvent> events)
        {
            var slot = session.SlotOf(actorId);
            var actor = level.FindActor(actorId);
            var sprite = ghost.Sprite;
            var name = ghost.DisplayName;
            var dropWorld = ghost.transform.position;
            float ghostWidth = ghost.Rect.rect.width * ghost.transform.lossyScale.x;
            Destroy(ghost.gameObject);
            tray.Remove(actorId);
            board.RemoveSlotMarker(actorId);
            var view = board.Place(actor, slot, LayoutApplier.ScaleOf(actor, layout), sprite, name);
            float restWidth = view.Rect.rect.width * view.transform.lossyScale.x;
            PlayPlacedFeel(view, dropWorld, restWidth > 0f ? ghostWidth / restWidth : 1f, lastCombo);
            Process(events);
            yield break;
        }

        /// <summary>§8.5.1 đặt đúng, hoặc §8.5.3 khi là nhân vật cuối (thắng).</summary>
        void PlayPlacedFeel(ActorView view, Vector3 fromWorld, float fromScale, int comboCount)
        {
            if (session.IsWon)
            {
                finalFeelRunning = true;
                if (!boardRest.HasValue) boardRest = board.Rect.localPosition;
                StartCoroutine(RunFinalFeel(view, fromWorld, fromScale));
            }
            else
            {
                feelLockUntil = Time.unscaledTime + PlacementFeel.GameTime(PlacementFeel.CorrectSnapLand, PlacementFeel.CorrectSnapEnd);
                if (comboCount >= 3 && !boardRest.HasValue) boardRest = board.Rect.localPosition; // combo 3+ rung scene
                StartCoroutine(PlacementFeel.Correct(view, fromWorld, fromScale, board, dragLayer, comboCount));
            }
        }

        Vector3? boardRest;
        /// <summary>Huỷ giữa chừng (về Main / vào level khác): trả scene về tư thế nghỉ.</summary>
        void ResetFeel()
        {
            finalFeelRunning = false; feelLockUntil = 0f;
            combo.Break();
            PlacementFeel.StopShake();
            PlacementFeel.ClearFx(dragLayer, board != null ? board.ActorLayer : null);
            if (boardRest.HasValue && board != null) { board.Rect.localPosition = boardRest.Value; board.Rect.localScale = Vector3.one; }
        }

        IEnumerator RunFinalFeel(ActorView view, Vector3 fromWorld, float fromScale)
        {
            yield return PlacementFeel.Final(view, fromWorld, fromScale, board, dragLayer, art);
            finalFeelRunning = false;
        }

        IEnumerator ReturnToTray(string actorId, ActorView ghost, bool wrong, IReadOnlyList<SessionEvent> events)
        {
            var card = tray.Find(actorId);
            if (wrong)
            {
                Process(events.Where(e => !(e is OutOfLives)).ToList());
                var slotWorld = ghost.transform.position;
                var target = WrongSlotOf(actorId, ghost);
                if (target.HasValue) slotWorld = board.BoardToWorld(target.Value);
                var trayWorld = card != null ? card.Actor.Rect.TransformPoint(card.Actor.Rect.rect.center) : ghost.transform.position;
                float trayScale = card != null ? card.Actor.Rect.lossyScale.x / Mathf.Max(1e-5f, ghost.transform.parent.lossyScale.x) : 1f;
                feelLockUntil = Time.unscaledTime + PlacementFeel.GameTime(PlacementFeel.WrongShakeEnd, PlacementFeel.WrongSnapEnd);
                yield return PlacementFeel.Wrong(ghost, slotWorld, trayWorld, trayScale, board, art, feelRng);
                if (card != null) { card.Actor.gameObject.SetActive(true); card.Actor.SetSprite(ghost.Sprite); }
                Destroy(ghost.gameObject);
                if (events.Any(e => e is OutOfLives)) ShowOutOfLives();
                yield break;
            }
            if (card != null)
            {
                var to = card.Actor.Rect.TransformPoint(card.Actor.Rect.rect.center);
                var from = ghost.transform.position;
                var s0 = ghost.transform.localScale.x;
                yield return Tween.Run(returnSeconds, k =>
                {
                    ghost.transform.position = Vector3.LerpUnclamped(from, to, k);
                    ghost.transform.localScale = Vector3.one * Mathf.Lerp(s0, 1f, k);
                });
                card.Actor.gameObject.SetActive(true);
                card.Actor.SetSprite(ghost.Sprite); // giữ biểu cảm nếu đổi khi đang kéo
            }
            Destroy(ghost.gameObject);
            if (!wrong) Process(events);
            else if (events.Any(e => e is OutOfLives)) ShowOutOfLives();
        }

        /// <summary>Slot (sai) mà actor vừa rơi vào: slot Movable chưa đặt gần chỗ thả nhất.</summary>
        BoardPoint? WrongSlotOf(string actorId, ActorView ghost)
        {
            var at = board.ScreenToBoard(RectTransformUtility.WorldToScreenPoint(uiCamera, ghost.transform.position), uiCamera);
            BoardPoint? best = null; float bestD = float.MaxValue;
            foreach (var m in level.Movables)
            {
                if (m.Id == actorId || session.IsPlaced(m.Id)) continue;
                var p = session.SlotOf(m.Id);
                float dx = p.X - at.X, dy = p.Y - at.Y, d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        // ------------------------------------------------------------------ Sự kiện domain → UI
        void Process(IReadOnlyList<SessionEvent> events)
        {
            bool notesDirty = false;
            foreach (var e in events)
            {
                switch (e)
                {
                    case LivesChanged lc: UpdateHearts(true); AudioManager.LowLives(session.Lives <= 1); break;
                    case ClueCompleted _: notesDirty = true; GameAudio.ClueDone(); break;
                    case ClueActivated _: notesDirty = true; GameAudio.NewClue(); break;
                    case ReactionStarted r:
                        bool justPlaced = events.Any(entry => entry is PlacementCorrect placement && placement.ActorId == r.ActorId);
                        PlayReaction(r.ActorId, r.EventIndex, justPlaced);
                        if (!justPlaced) GameAudio.Reaction();
                        break;
                    case PlacementCorrect pc when pc.ByHelp: combo.Break(); PlaceByHelp(pc.ActorId); GameAudio.Correct(Progress01(), 1, session.IsWon); break;
                    case MainRevealStarted _: StartCoroutine(MainReveal()); break;
                    case OutOfLives _: ShowOutOfLives(); break;
                }
            }
            if (notesDirty) notes.Refresh(session);
        }

        ActorView ViewOf(string actorId) => board.Find(actorId) ?? tray.Find(actorId)?.Actor;

        void PlayReaction(string actorId, int index, bool skipFirstBounce)
        {
            var actor = level.FindActor(actorId);
            if (actor == null || index < 0 || index >= actor.Reactions.Count) return;
            if (reactions.TryGetValue(actorId, out var running) && running != null) StopCoroutine(running); // event mới thay event cũ
            reactions[actorId] = StartCoroutine(RunReaction(actorId, actor.Reactions[index], skipFirstBounce));
        }

        IEnumerator RunReaction(string actorId, ReactionEvent ev, bool skipFirstBounce)
        {
            foreach (var step in ev.Steps)
            {
                var view = ViewOf(actorId);
                var sprite = package.GetSprite(actorId, step.AssetId);
                if (view != null && sprite != null && view.Sprite != sprite)
                {
                    view.SetSprite(sprite);
                    if (!skipFirstBounce) view.PlayBounce();
                }
                skipFirstBounce = false;
                yield return new WaitForSeconds(step.Duration);
            }
            reactions.Remove(actorId); // giữ sprite step cuối
        }

        void OnNameTapped(string actorId, string clueId)
        {
            if (session == null) return;
            Track("clue_name_tap", ("character_id", actorId), ("clue_id", clueId));
            GameAudio.NameTapped();
            StartCoroutine(Bounce(actorId));
        }

        /// <summary>Chạm tên trong clue → nhân vật nảy ~22 px (Figma Tutorial `530:557` / `530:1116`), không nháy, không viền.
        /// L001 (tutorial) nảy 2 lần như Figma; các level khác chỉ nảy 1 lần (nửa đầu track, 0.1–0.62 s).</summary>
        IEnumerator Bounce(string actorId)
        {
            if (tray.Find(actorId) != null) yield return tray.ScrollToShow(actorId);
            var view = ViewOf(actorId);
            float end = level != null && level.Id == TutorialLevel ? 1.6f : 0.62f;
            if (view != null) view.PlayBounce(end);
        }

        // ------------------------------------------------------------------ Thắng / thua
        IEnumerator MainReveal()
        {
            if (winFlowStarted) yield break;
            winFlowStarted = true;
            inputLocked = true;
            drag.Cancel();
            bool first = wallet.RecordWin(level.Id); // lưu Win trước Main Reveal (GDD §2.3)
            Won?.Invoke(level.Id, session.Names);
            interstitial.OnWin();
            interstitial.AddGameplayTime(gameplayClock); gameplayClock = 0f;
            Save();
            TrackEnd("win", "all_placed");
            Debug.Log($"[Gameplay] WIN {level.Id} (lần đầu: {first}) → Main Reveal");
            while (finalFeelRunning) yield return null; // §8.5.3 chạy xong mới Main Reveal

            AudioManager.Duck(true);
            yield return new WaitForSeconds(revealLeadIn);
            AudioManager.Play(Sfx.MainReveal);
            // §2.3: khung Notes giãn thành khung reveal, PLOT TWIST!, chờ người chơi bấm TAP TO CONTINUE
            bool continued = false;
            mainReveal.Show(level.RevealText, session.Names, () => continued = true);
            Track("reveal_shown");
            while (!continued) yield return null;

            Track("reveal_continue");
            var decision = interstitial.Decision(Episode, wallet.Profile.RemoveAds);
            if (ads != null && ads.demoAlwaysInterstitial && !wallet.Profile.RemoveAds) decision = "eligible";
            bool eligible = decision == "eligible" && ads != null;
            Track("interstitial_decision", ("eligible", eligible), ("reason", ads == null ? "provider_missing" : decision), ("simulated", true));
            if (eligible)
            {
                bool done = false;
                ads.ShowInterstitial(TrackingContext, (r, _) => { if (r == SimResult.Success) interstitial.OnShown(); done = true; });
                while (!done) yield return null;
                Save();
            }
            ShowDramaExposed();
        }

        void ShowDramaExposed()
        {
            GameAudio.Victory();
            bool canReward = wallet.Profile.Completed.Contains(level.Id) && !wallet.Profile.Rewarded.Contains(level.Id);
            var diff = package.difficulty;
            int small = canReward ? EconomyConfig.Reward(diff, RewardChoice.LetItGo) : 0;
            int big = canReward ? EconomyConfig.Reward(diff, RewardChoice.ExposeDrama) : 0;
            dramaExposed.Show(Episode, package.ending, session.Resolve(level.EndingText), level.EndingCta, small, big,
                expose: () =>
                {
                    if (ads == null || ads.Busy || dramaExposed.IsClaiming) return;
                    Track("ending_action", ("action", "expose_drama"));
                    ads.ShowRewarded("expose_drama", TrackingContext, (r, request) =>
                    {
                        if (r != SimResult.Success) { Debug.Log($"[Gameplay] Rewarded {r}: không cấp thưởng"); return; }
                        interstitial.OnRewardedCompleted();
                        FinishLevel(RewardChoice.ExposeDrama, request);
                    });
                },
                letItGo: () =>
                {
                    Track("ending_action", ("action", "let_it_go"));
                    FinishLevel(RewardChoice.LetItGo);
                },
                info: () => (wallet.Profile.Gold, wallet.Profile.Tickets, TicketTimer != null ? TicketTimer() : "FULL"),
                messages: () => MessagesPressed?.Invoke());
            Track("ending_shown", ("can_reward", canReward), ("gold_normal", small), ("gold_expose", big));
            if (ads != null) ads.RewardOffer("expose_drama", TrackingContext);
        }

        void FinishLevel(RewardChoice choice, string request = null)
        {
            if (!dramaExposed.IsOpen || dramaExposed.IsClaiming) return;
            int before = wallet.Profile.Gold;
            int gold = wallet.ClaimReward(level.Id, package.difficulty, choice);
            Save();
            Track("ending_reward_result", ("choice", choice), ("gold_granted", gold), ("request_id", request));
            if (request != null) ads.RewardResult("expose_drama", request, "gold", gold, TrackingContext);
            Debug.Log($"[Gameplay] Thưởng {choice}: +{gold} Gold → tổng {wallet.Profile.Gold}");
            if (gold <= 0) { LeaveEnding(); return; }
            AudioManager.Play(Sfx.Coin);
            dramaExposed.PlayClaim(choice == RewardChoice.ExposeDrama, gold, before, LeaveEnding);
        }

        void LeaveEnding()
        {
            AudioManager.Duck(false);
            dramaExposed.Close();
            Track("ending_exit", ("destination", "home"));
            LevelFinished?.Invoke(); // AppFlow về Home và lướt tới tập kế nếu có.
        }

        void ShowOutOfLives()
        {
            GameAudio.OutOfLives();
            inputLocked = true;
            drag.Cancel();
            Track("continue_offer", ("gold_available", wallet.Profile.Gold >= EconomyConfig.ContinueGold));
            if (ads != null) ads.RewardOffer("continue", TrackingContext);
            outOfLives.Show(wallet.Profile.Gold >= EconomyConfig.ContinueGold,
                watchAd: () =>
                {
                    if (ads == null || ads.Busy) return;
                    Track("continue_action", ("source", "rewarded"));
                    ads.ShowRewarded("continue", TrackingContext, (r, request) =>
                    {
                        if (r != SimResult.Success) { Debug.Log($"[Gameplay] Rewarded {r}: chưa hồi tim"); return; }
                        interstitial.OnRewardedCompleted();
                        Continue("rewarded", request);
                    });
                },
                payGold: () =>
                {
                    Track("continue_action", ("source", "gold"));
                    if (!wallet.TryContinueWithGold()) { Track("continue_blocked", ("reason", "not_enough_gold")); return; }
                    Continue("gold");
                },
                noThanksAction: () =>
                {
                    Track("continue_action", ("source", "no_thanks"));
                    var r = wallet.NoThanks();
                    Save();
                    TrackEnd("fail", "no_thanks");
                    outOfLives.Close();
                    Debug.Log($"[Gameplay] No Thanks → {r} · Ticket {wallet.Profile.Tickets}");
                    if (r == NoThanksResult.AutoRestart) BeginAttemptAfterRestart();
                    else OutOfTicketsRequested?.Invoke(); // hết vé: Out of Tickets, không tự chơi lại
                });
        }

        void BeginAttemptAfterRestart()
        {
            // NoThanks đã mở lượt mới trong Wallet → chỉ dựng lại lượt chơi
            var seriesId = trackedSeriesId;
            Track("level_retry", ("next_attempt_id", wallet.Profile.Attempt?.AttemptId));
            session = new LevelSession(level, layout, NameAssigner.Assign(level, new System.Random()));
            TrackAttempt(StartResult.Started, "no_thanks_retry", seriesId, false);
            winFlowStarted = false; inputLocked = false;
            PersistAttempt();
            SetupView();
            TrackReady();
        }

        void Continue(string source, string request = null)
        {
            outOfLives.Close();
            Process(session.Continue());
            if (metrics != null) metrics.Continues++;
            Track("level_revive", ("source", source), ("lives_left", session.Lives), ("request_id", request));
            if (request != null) ads.RewardResult("continue", request, "life", session.Lives, TrackingContext);
            GameAudio.HeartRestored();
            PersistAttempt();
            inputLocked = false;
            Debug.Log($"[Gameplay] Continue → {session.Lives} tim · Gold {wallet.Profile.Gold}");
        }

#if UNITY_EDITOR
        [ContextMenu("Dev/+500 Gold")]
        void DevGold() { if (wallet != null) { wallet.Profile.Gold += 500; Save(); Debug.Log($"Gold {wallet.Profile.Gold}"); } }

        [ContextMenu("Dev/Reset Profile")]
        void DevReset() { if (store != null) { wallet = new Wallet(Wallet.NewProfile(), new SystemClock()); store.Save(wallet.Profile); Debug.Log("Profile mới"); } }
#endif
    }
}
