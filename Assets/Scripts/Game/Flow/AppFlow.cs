using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Core.Session;
using DramaPuzzle.Game.Content;
using DramaPuzzle.Game.Audio;
using DramaPuzzle.Game.Gameplay;
using DramaPuzzle.Game.Board;
using DramaPuzzle.Game.Popups;
using DramaPuzzle.Game.Save;
using DramaPuzzle.Game.Services;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>
    /// Vòng chơi liền: Loading → Main → Level Intro → Gameplay → Drama Exposed → Main.
    /// Sở hữu profile/ví/ProfileStore, dựng mọi màn bằng code lúc Play (listener/field private không lưu theo scene),
    /// điều phối popup Quit / Out of Tickets và nối lại lượt dở khi mở game.
    /// </summary>
    public sealed partial class AppFlow : MonoBehaviour
    {
        [Header("Nội dung")]
        public LevelCatalog catalog;
        [Tooltip("Catalog riêng của Drama Series (không trộn vào 4 tập chính).")]
        public LevelCatalog seriesCatalog;
        public GameplayArt art;
        public FlowArt flowArt;
        public ActorVisualSettings actorSettings;
        public AdSimulator ads;
        public Camera uiCamera;

        [Header("Thời gian")]
        public float loadingSeconds = 2.4f;

        [Header("Dev")]
        [Tooltip("Mỗi lần Play bắt đầu bằng profile mới (150 Gold, 5 vé), không ghi file.")]
        public bool freshProfileOnPlay;
        [Tooltip("Bỏ qua màn Loading (test nhanh).")]
        public bool skipLoading;

        LoadingScreen loading;
        MainScreen main;
        LevelIntroScreen intro;
        EnterBanner banner;
        GameplayScreen gameplay;
        CanvasGroup gameplayGroup;
        ShopScreen shop;
        NavBar nav;
        QuitPopup quit;
        OutOfTicketsPopup outOfTickets;
        SettingsPopup settings;
        RemoveAdsPopup removeAds;
        ComingSoonPopup comingSoon;
        EpisodeLockedPopup episodeLocked;
        HelpPopup help;
        SeriesScreen series;
        HallOfShameScreen shame;
        ShamePasteOverlay paste;
        SeriesUnlockPopup seriesUnlock;
        SeriesNotEnoughPopup seriesNotEnough;
        SeriesCompletePopup seriesComplete;
        RectTransform popupLayer, overlayLayer;

        Wallet wallet;
        ProfileStore store;
        InterstitialPolicy interstitial;
        readonly Dictionary<string, LevelDefinition> parsed = new Dictionary<string, LevelDefinition>();
        List<string> ids;
        List<bool> playable;
        int selected;       // tập đang chọn ở Main
        LevelRef? playing;       // level đang chơi (tập chính hoặc tập series)
        LevelRef? pending;       // level chờ vào sau Out of Tickets (null = chỉ xem Messages)
        float nextHud;

        public Wallet Wallet => wallet;
        public GameplayScreen Gameplay => gameplay;
        public MainScreen Main => main;
        public int PlayingIndex => playing.HasValue && !playing.Value.IsSeries ? playing.Value.Index : -1;
        public SeriesScreen Series => series;
        public HallOfShameScreen Shame => shame;
        public ShamePasteOverlay Paste => paste;

        /// <summary>Một level chơi được: tập chính (Index trong catalog) hoặc tập của series (Index trong series).</summary>
        public struct LevelRef
        {
            public SeriesDef Series;
            public int Index;
            public bool IsSeries => Series != null;
            public static LevelRef Main(int i) => new LevelRef { Index = i };
            public static LevelRef Episode(SeriesDef s, int i) => new LevelRef { Series = s, Index = i };
            public override string ToString() => IsSeries ? $"{Series.Id}#{Index + 1}" : $"main#{Index + 1}";
        }

        bool InLevel => playing.HasValue;
        bool MenuShown => main.IsShown || shop.IsShown || series.IsShown || shame.IsShown;

        CatalogEntry Entry(LevelRef r)
        {
            if (!r.IsSeries) return r.Index >= 0 && r.Index < catalog.entries.Count ? catalog.entries[r.Index] : null;
            if (seriesCatalog == null || r.Index < 0 || r.Index >= r.Series.LevelIds.Count) return null;
            string id = r.Series.LevelIds[r.Index];
            return seriesCatalog.entries.Find(e => e.levelId == id);
        }

        Sprite PosterOf(string levelId)
        {
            var e = seriesCatalog != null ? seriesCatalog.entries.Find(x => x.levelId == levelId) : null;
            if (e == null) e = catalog.entries.Find(x => x.levelId == levelId);
            return e != null && e.package != null ? e.package.background : null;
        }

        [SerializeField, HideInInspector] bool started;

        void Start() => Init(skipLoading);

        /// <summary>Unity biên dịch lại / reload domain GIỮA lúc Play làm mất field private (ví, store…): dựng lại và nối lại lượt dở từ file save.</summary>
        void OnEnable()
        {
            if (!started || wallet != null || !Application.isPlaying) return;
            Debug.LogWarning("[Flow] Domain reload khi đang Play → khởi động lại từ file save");
#if UNITY_EDITOR
            DramaPuzzle.Game.Dev.EditorInputFocusFix.Apply();
#endif
            Init(true);
        }

        void Init(bool skipLoadingScreen)
        {
            started = true;
            startupClock = System.Diagnostics.Stopwatch.StartNew();
            BuildAll();
            store = new ProfileStore(Application.persistentDataPath);
            var profile = freshProfileOnPlay ? Wallet.NewProfile() : store.Load();
            wallet = new Wallet(profile, new SystemClock());
            interstitial = new InterstitialPolicy(profile.Ads, new SystemClock());
            gameplay.persist = !freshProfileOnPlay;
            gameplay.Bind(wallet, store, interstitial);
            InitTracking();

            ids = catalog.entries.Select(e => e.levelId).ToList();
            playable = catalog.entries.Select(e => e.playable && e.package != null).ToList();
            MigrateShame();

            AudioManager.ApplySettings(profile.Music, profile.Sound);
            Haptics.Enabled = profile.Vibration;
            AudioManager.Music(MusicTrack.Menu);
            loading.Show(0f);
            if (skipLoadingScreen) { loading.Hide(0f); Route(); }
            else loading.Run(loadingSeconds, () => { loading.Hide(0.3f); Route(); });
        }

        // ------------------------------------------------------------------ Dựng màn
        [ContextMenu("Build UI")]
        public void BuildAll()
        {
            AudioManager.ResetPopups();
            var root = (RectTransform)transform;
            for (int i = root.childCount - 1; i >= 0; i--) DestroyImmediate(root.GetChild(i).gameObject);

            main = MainScreen.Build(root, flowArt, art);
            main.PlayPressed += () => PlayFromMain(selected);
            main.PillPressed += OnMainPillPressed;
            main.MessagesPressed += OnMessagesPressed;
            main.SettingsPressed += ShowSettings;
            main.ShopPressed += () => ShowShop("home_hud");
            main.Swiped += OnMainSwiped;

            shop = ShopScreen.Build(root, flowArt, ads);
            shop.GoldPackPressed += BuyGoldPack;
            shop.WelcomePressed += BuyWelcomePack;
            shop.MessagesPressed += OnMessagesPressed;
            series = SeriesScreen.Build(root, flowArt, PosterOf);
            series.CardPressed += OnSeriesCard;
            series.UnlockPressed += ShowSeriesUnlock;
            series.EpisodePressed += OnSeriesEpisode;
            series.RewardPressed += ShowSeriesComplete;
            series.BackPressed += () => { if (series.IsShown && !InLevel) series.Refresh(wallet.Profile, null); };
            series.ShopPressed += () => ShowShop("series_hud");
            series.MessagesPressed += OnMessagesPressed;
            series.SettingsPressed += ShowSettings;
            shame = HallOfShameScreen.Build(root, flowArt, OnShameThrow, OnShameSeen);
            shame.ShopPressed += () => ShowShop("shame_hud");
            shame.ComboReached += (id, kind, count) => tracking.Record("shame_combo", ("level_id", id), ("reaction", kind), ("combo_count", count));
            shame.MessagesPressed += OnMessagesPressed;
            shame.SettingsPressed += ShowSettings;
            nav = NavBar.Build(root, flowArt, ShowShameTab, ShowSeriesTab, ShowHomeTab, ShowComingSoon, () => ShowShop("nav"));
            nav.gameObject.SetActive(false);

            var gpRt = Ui.Stretch("Screen - Gameplay", root);
            gameplayGroup = gpRt.gameObject.AddComponent<CanvasGroup>();
            gameplay = gpRt.gameObject.AddComponent<GameplayScreen>();
            gameplay.art = art; gameplay.actorSettings = actorSettings; gameplay.ads = ads; gameplay.uiCamera = uiCamera;
            gameplay.Build();
            gameplay.HomePressed = OnHomePressed;
            gameplay.AdsPressed = ShowRemoveAds;
            gameplay.HelpPressed = OnHelpPressed;
            gameplay.LevelFinished = OnLevelFinished;
            gameplay.TicketTimer = TimerText;
            gameplay.MessagesPressed = OnMessagesPressed;
            gameplay.Won = OnLevelWon;
            gameplay.OutOfTicketsRequested = () => ShowOutOfTickets(playing);
            gpRt.gameObject.SetActive(false);

            banner = EnterBanner.Build(root);
            intro = LevelIntroScreen.Build(root, flowArt);
            popupLayer = Ui.Stretch("Popup Layer", root);
            quit = QuitPopup.Build(popupLayer, art, flowArt);
            outOfTickets = OutOfTicketsPopup.Build(popupLayer, art, flowArt);
            settings = SettingsPopup.Build(popupLayer, art, flowArt);
            removeAds = RemoveAdsPopup.Build(popupLayer, art, flowArt);
            comingSoon = ComingSoonPopup.Build(popupLayer, art, flowArt);
            episodeLocked = EpisodeLockedPopup.Build(popupLayer, art, flowArt);
            help = HelpPopup.Build(popupLayer, art, flowArt);
            seriesUnlock = SeriesUnlockPopup.Build(popupLayer, art, flowArt, PosterOf);
            seriesNotEnough = SeriesNotEnoughPopup.Build(popupLayer, art, flowArt, PosterOf);
            seriesComplete = SeriesCompletePopup.Build(popupLayer, art, flowArt, PosterOf);
            paste = ShamePasteOverlay.Build(root, flowArt, nav);
            paste.Tapped += count => tracking.Record("shame_paste_tap", ("card_count", count));
            loading = LoadingScreen.Build(root, flowArt);
            overlayLayer = Ui.Stretch("Overlay Layer", root);
            if (ads != null) ads.overlayParent = overlayLayer;
        }

        // ------------------------------------------------------------------ Định tuyến
        void Route()
        {
            var a = wallet.Profile.Attempt;
            if (a != null)
            {
                int idx = ids.IndexOf(a.LevelId);
                if (idx >= 0 && playable[idx]) { StartupLoaded("resume"); EnterLevel(LevelRef.Main(idx), false, false, source: "app_resume"); return; }
                var s = DramaSeriesConfig.OfLevel(a.LevelId);
                if (s != null && SeriesProgress.IsUnlocked(s, wallet.Profile))
                {
                    var r = LevelRef.Episode(s, s.LevelIds.ToList().IndexOf(a.LevelId));
                    if (Entry(r)?.package != null) { StartupLoaded("resume_series"); EnterLevel(r, false, false, source: "app_resume"); return; }
                }
                tracking.Record("level_restore_failed", ("attempt_id", a.AttemptId), ("level_id", a.LevelId), ("reason", "content_unavailable"));
                wallet.Profile.Attempt = null; // level không còn trong catalog
                Save();
            }
            StartupLoaded("home");
            ShowMain(0f);
        }

        void Save() { if (!freshProfileOnPlay) store.Save(wallet.Profile); }

        int CurrentIndex() => Mathf.Max(0, EpisodeFlow.CurrentIndex(ids, playable, wallet.Profile));

        LevelDefinition Parsed(CatalogEntry e)
        {
            if (e?.package == null) return null;
            if (!parsed.TryGetValue(e.levelId, out var lv))
            {
                var r = LevelParser.Parse(e.package.levelJson.text);
                parsed[e.levelId] = lv = r.Level;
            }
            return lv;
        }

        // ------------------------------------------------------------------ Main
        void ShowMain(float fade)
        {
            PresentMain(CurrentIndex(), fade);
            nav.SetInput(true);
            StartCoroutine(HideGameplayAfter(fade));
            StartCoroutine(PasteAfter(fade));
        }

        void PresentMain(int episode, float fade)
        {
            wallet.Tick();
            selected = episode;
            playing = null;
            if (!wallet.Profile.FirstOpenDone) { wallet.Profile.FirstOpenDone = true; Save(); }
            shop.Hide(fade);
            series.Hide(0f);
            shame.Hide(0f);
            if (fade > 0f) AudioManager.Play(Sfx.Whoosh);
            AudioManager.Music(MusicTrack.Menu);
            nav.SetSelection(NavTab.Home);
            nav.gameObject.SetActive(true);
            main.Show(fade);      // bật trước: TMP chỉ đo số dòng câu giới thiệu khi đang active
            TrackScreen("home");
            RefreshMain();
        }

        IEnumerator HideGameplayAfter(float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            gameplay.Teardown();
            gameplay.gameObject.SetActive(false);
            intro.Hide(0f);
            banner.Hide();
        }

        void RefreshMain() => main.Refresh(BuildMainModel());

        MainModel BuildMainModel()
        {
            var e = catalog.entries[selected];
            var lv = Parsed(e);
            bool done = wallet.Profile.Completed.Contains(e.levelId);
            var m = new MainModel
            {
                Gold = wallet.Profile.Gold,
                Tickets = wallet.Profile.Tickets,
                TicketTimer = TimerText(),
                EpisodeNumber = selected + 1,
                Teaser = string.IsNullOrEmpty(e.teaser) ? (lv != null ? lv.DramaHook : "") : e.teaser,
                Package = e.package,
                Level = lv,
                Unlocked = EpisodeFlow.CanPlay(ids, playable, selected, wallet.Profile),
                Difficulty = e.package != null ? e.package.difficulty : Difficulty.Normal,
                Completed = done,
                ExposeReward = !wallet.Profile.Rewarded.Contains(e.levelId) && e.package != null
                    ? EconomyConfig.Reward(e.package.difficulty, RewardChoice.ExposeDrama) : 0,
            };
            for (int k = 1; k <= 3; k++)
            {
                int idx = selected + k;
                bool ok = idx < catalog.entries.Count && EpisodeFlow.CanPlay(ids, playable, idx, wallet.Profile);
                m.Pills.Add(new PillModel { Index = idx, EpisodeNumber = idx + 1, Unlocked = ok });
            }
            return m;
        }

        string TimerText()
        {
            var t = wallet.NextTicketIn();
            if (t == null) return "FULL";
            if (t.Value < TimeSpan.Zero) t = TimeSpan.Zero;
            return $"{(int)t.Value.TotalMinutes:00}:{t.Value.Seconds:00}";
        }

        void Update()
        {
            if (wallet == null || Time.unscaledTime < nextHud) return;
            nextHud = Time.unscaledTime + 0.5f;
            if (main != null && main.IsShown && !intro.IsShown) RefreshHudOnly();
            if (shop != null && shop.IsShown) shop.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
            if (series != null && series.IsShown) series.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
            if (shame != null && shame.IsShown) shame.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
            if (outOfTickets != null && outOfTickets.IsOpen)
            {
                wallet.Tick();
                if (wallet.Profile.Tickets > 0 && pending.HasValue) { Debug.Log("[Flow] Vé đã hồi → vào lượt"); outOfTickets.Close(); EnterLevel(pending.Value, false, true, source: "ticket_regenerated"); }
            }
        }

        void RefreshHudOnly() => main.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());

        // ------------------------------------------------------------------ Vào level
        void PlayFromMain(int idx)
        {
            if (!EpisodeFlow.CanPlay(ids, playable, idx, wallet.Profile))
            {
                main.ShakeCard();
                ShowEpisodeLocked(idx);
                return;
            }
            EnterLevel(LevelRef.Main(idx), payGold: false, withIntro: true, playTap: true, source: "home_play");
        }

        void EnterLevel(LevelRef lr, bool payGold, bool withIntro, bool playTap = false, string source = null)
        {
            var entry = Entry(lr);
            if (entry?.package == null)
            {
                tracking.Record("level_load_result", ("level_id", entry?.levelId), ("level_number", lr.Index + 1),
                    ("series_id", lr.Series?.Id), ("result", "error"), ("reason", "package_missing"));
                Debug.LogError($"[Flow] Không có package cho {lr}");
                return;
            }
            int episode = lr.Index + 1;
            // dựng sẵn gameplay (ẩn) để biết có vào được không (vé / 100 Gold) trước khi đổi màn
            bool wasShown = gameplay.gameObject.activeSelf && gameplayGroup.alpha > 0.5f; // L001 → L002: không nháy nền
            if (!wasShown) gameplayGroup.alpha = 0f;
            gameplay.gameObject.SetActive(true);
            var r = gameplay.Begin(entry.package, payGold, lockInput: withIntro, episode: episode, entrySource: source, seriesId: lr.Series?.Id);
            if (r == StartResult.NeedTicketChoice || r == StartResult.NotEnoughGold)
            {
                if (gameplay.ParsedLevelForTracking) tracking.Record("ticket_entry_blocked", ("level_id", entry.levelId), ("series_id", lr.Series?.Id),
                    ("reason", r), ("gold_balance", wallet.Profile.Gold), ("ticket_balance", wallet.Profile.Tickets));
                if (!wasShown) gameplay.gameObject.SetActive(false);
                if (!MenuShown) ShowMenuFor(lr, 0f);
                ShowOutOfTickets(lr);
                return;
            }
            if (playTap) AudioManager.Play(Sfx.Tap);
            playing = lr;
            gameplay.Track("screen_open", ("screen", "gameplay"), ("entry_source", source));
            AudioManager.Music(MusicTrack.Gameplay);
            AudioManager.Duck(false);
            gameplay.SetAdsButtonVisible(!wallet.Profile.RemoveAds);
            nav.SetInput(false);
            if (wasShown) { gameplayGroup.alpha = 1f; HideMenuForGameplay(); }
            else StartCoroutine(FadeGameplayIn(0.25f, hideMain: true));
            bool playEntrance = withIntro && r != StartResult.Resumed;
            gameplayGroup.blocksRaycasts = !playEntrance;
            if (playEntrance)
            {
                bool prepared = gameplay.PrepareEntrance(banner, episode);
                gameplay.Track("screen_open", ("screen", "level_intro"));
                intro.Play(episode, entry.package.difficulty,
                    () => gameplay.PlayEntrance(() => gameplayGroup.blocksRaycasts = true),
                    prepared ? (Action)banner.ShowDim : null);
            }
            else
            {
                gameplay.Unlock();
            }
        }

        IEnumerator FadeGameplayIn(float fade, bool hideMain)
        {
            gameplayGroup.alpha = 0f;
            yield return Tween.Fade(gameplayGroup, 1f, fade);
            if (hideMain) HideMenuForGameplay();
        }

        void HideMenuForGameplay()
        {
            main.Hide(0f);
            series.Hide(0f);
            shame.Hide(0f);
            shop.Hide(0f);
            nav.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ Home / Quit
        void OnHomePressed()
        {
            gameplay.Track("quit_offer");
            quit.Show(stay: () => { gameplay.Track("quit_cancel"); quit.Close(); }, quit: () =>
            {
                quit.Close();
                bool charged = wallet.EndAttemptAsLoss("quit_level"); // bỏ lượt: mất 1 vé (GDD §4.1)
                Save();
                gameplay.TrackEnd("quit", "quit_confirmed");
                Debug.Log($"[Flow] Quit → menu (trừ vé: {charged}) · Ticket {wallet.Profile.Tickets}");
                if (playing.HasValue) ShowMenuFor(playing.Value, 0.3f); else ShowMain(0.3f);
            });
        }

        // ------------------------------------------------------------------ Xong level
        void OnLevelFinished()
        {
            const float fade = 0.3f;
            if (!playing.HasValue) { ShowMain(fade); return; }
            var finished = playing.Value;
            int homeEpisode = finished.IsSeries ? CurrentIndex() : finished.Index;
            int next = finished.IsSeries ? -1 : EpisodeFlow.NextPlayableAfter(playable, homeEpisode);
            if (!EpisodeFlow.CanPlay(ids, playable, next, wallet.Profile)) next = -1;

            gameplay.Track("post_win_navigation", ("next_level_id", next >= 0 ? ids[next] : null),
                ("destination", "home"), ("series_id", finished.Series?.Id));
            PresentMain(homeEpisode, fade);
            main.SetInput(false);
            nav.SetInput(false);
            StartCoroutine(FinishVictoryReturn(fade, next, finished.Series));
        }

        IEnumerator FinishVictoryReturn(float fade, int next, SeriesDef finishedSeries)
        {
            yield return HideGameplayAfter(fade);
            if (next >= 0)
            {
                TransitionToMainEpisode(next);
                while (main.IsTransitioning) yield return null;
            }

            yield return PasteAfter(0f);
            main.SetInput(true);
            nav.SetInput(true);
            if (finishedSeries != null) ShowSeriesComplete(finishedSeries);
        }

        /// <summary>Về đúng menu chứa level: tập chính → Main, tập series → bên trong series đó.</summary>
        void ShowMenuFor(LevelRef r, float fade)
        {
            if (r.IsSeries) ShowSeries(r.Series, fade); else ShowMain(fade);
        }

        // ------------------------------------------------------------------ Drama Series
        void ShowSeries(SeriesDef inside, float fade)
        {
            wallet.Tick();
            playing = null;
            shop.Hide(0f);
            main.Hide(0f);
            shame.Hide(0f);
            if (fade > 0f) AudioManager.Play(Sfx.Whoosh);
            AudioManager.Music(MusicTrack.Menu);
            nav.SetSelection(NavTab.Series);
            nav.gameObject.SetActive(true);
            nav.SetInput(true);
            series.Show(fade);
            series.Refresh(wallet.Profile, inside);
            TrackScreen("series", "gameplay_return");
            if (inside != null) TrackSeries("detail_open", inside);
            series.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
            StartCoroutine(HideGameplayAfter(fade));
        }

        void ShowSeriesTab()
        {
            if (InLevel || !MenuShown) return;
            if (series.IsShown) { if (series.Inside != null) series.Refresh(wallet.Profile, null); return; }
            wallet.Tick();
            series.Show(0f);
            series.Refresh(wallet.Profile, null);
            series.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
            main.Hide(0f);
            shop.Hide(0f);
            shame.Hide(0f);
            nav.Navigate(NavTab.Series);
            TrackScreen("series", "nav");
        }

        void RefreshSeries()
        {
            if (!series.IsShown) return;
            series.Refresh(wallet.Profile, series.Inside);
            series.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
        }

        void OnSeriesCard(SeriesDef s)
        {
            if (SeriesProgress.IsUnlocked(s, wallet.Profile)) { series.Refresh(wallet.Profile, s); TrackSeries("detail_open", s); }
            else ShowSeriesUnlock(s);
        }

        void OnSeriesEpisode(SeriesDef s, int i)
        {
            if (InLevel || !SeriesProgress.IsEpisodeOpen(s, i, wallet.Profile)) return;
            TrackSeries("episode_play", s, ("level_id", s.LevelIds[i]), ("level_number", i + 1));
            EnterLevel(LevelRef.Episode(s, i), payGold: false, withIntro: true, playTap: true, source: "series_play");
        }

        void ShowSeriesUnlock(SeriesDef s)
        {
            if (SeriesProgress.IsUnlocked(s, wallet.Profile)) { series.Refresh(wallet.Profile, s); return; }
            TrackSeries("unlock_offer", s);
            seriesUnlock.Show(s, wallet.Profile.Gold,
                buy: () =>
                {
                    var r = wallet.TryUnlockSeries(s);
                    TrackSeries("unlock_result", s, ("result", r));
                    if (r == SeriesUnlockResult.NotEnoughGold)
                    {
                        seriesUnlock.Close();
                        ShowSeriesNotEnough(s);
                        return;
                    }
                    if (r == SeriesUnlockResult.Unlocked) { GameAudio.SeriesUnlocked(); Save(); Debug.Log($"[Series] Mở {s.Id} · Gold {wallet.Profile.Gold}"); }
                    seriesUnlock.Close();
                    series.Refresh(wallet.Profile, s);
                    series.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
                },
                close: () => seriesUnlock.Close());
        }

        void ShowSeriesNotEnough(SeriesDef s)
        {
            TrackSeries("not_enough_gold", s);
            seriesNotEnough.Show(s, wallet.Profile.Gold,
                goToShop: () => { TrackSeries("go_to_shop", s); seriesNotEnough.Close(); ShowShop("series_unlock"); },
                close: () => seriesNotEnough.Close());
        }

        void ShowSeriesComplete(SeriesDef s)
        {
            if (!SeriesProgress.CanClaim(s, wallet.Profile)) return;
            TrackSeries("completion_offer", s);
            GameAudio.SeriesComplete();
            seriesComplete.Show(s,
                claim: () =>
                {
                    int got = wallet.ClaimSeriesReward(s);
                    TrackSeries("reward_claim", s, ("gold_granted", got));
                    if (got > 0) { AudioManager.Play(Sfx.Coin); Save(); Debug.Log($"[Series] Xong {s.Id}: +{got} Gold → {wallet.Profile.Gold}"); }
                    seriesComplete.Close();
                    if (main.IsShown) RefreshHudOnly(); else RefreshSeries();
                },
                close: () => seriesComplete.Close());
        }

        // ------------------------------------------------------------------ Vuốt đổi tập ở Main
        void OnMainPillPressed(int index)
        {
            if (index == selected) return;
            if (!EpisodeFlow.CanPlay(ids, playable, index, wallet.Profile))
            {
                ShowEpisodeLocked(index);
                return;
            }
            TransitionToMainEpisode(index);
            tracking.Record("episode_select", ("level_id", ids[index]), ("source", "pill"));
        }

        void OnMainSwiped(int dir)
        {
            int count = catalog.entries.Count;
            if (count < 2 || !main.IsShown) return;
            // vuốt lên = tập sau, vuốt xuống = tập trước; hết đường thì đi hướng ngược lại (từ EP.02 vuốt về EP.01)
            int to = selected + dir;
            if (to < 0 || to >= count) to = selected - dir;
            if (to < 0 || to >= count || to == selected) return;
            TransitionToMainEpisode(to);
            tracking.Record("episode_select", ("level_id", ids[to]), ("source", "swipe"));
        }

        void TransitionToMainEpisode(int index)
        {
            selected = index;
            main.Transition(BuildMainModel());
        }

        // ------------------------------------------------------------------ Hall of Shame (GDD §2.6, §4.2)
        /// <summary>Mọi level theo thứ tự: tập chính (EP.xx) rồi các tập series theo thứ tự series.</summary>
        List<(string id, string label, CatalogEntry entry)> ShameOrder()
        {
            var list = new List<(string, string, CatalogEntry)>();
            for (int i = 0; i < catalog.entries.Count; i++) list.Add((catalog.entries[i].levelId, $"EP.{i + 1:00}", catalog.entries[i]));
            var all = DramaSeriesConfig.All;
            for (int k = 0; k < all.Count; k++)
                for (int j = 0; j < all[k].LevelIds.Count; j++)
                {
                    string id = all[k].LevelIds[j];
                    var e = seriesCatalog != null ? seriesCatalog.entries.Find(x => x.levelId == id) : null;
                    if (e != null && !list.Any(x => x.Item1 == id)) list.Add((id, $"S{k + 1}·EP.{j + 1}", e));
                }
            return list;
        }

        ShameItem MakeShameItem(string id, string label, CatalogEntry e)
        {
            var rec = HallOfShame.Get(wallet.Profile, id);
            var it = new ShameItem
            {
                LevelId = id, Label = label, Record = rec,
                Unlocked = wallet.Profile.Completed.Contains(id) && rec != null,
                Innocent = e != null && e.shameInnocent,
                Line = e?.shameLine,
                Name = rec?.ShownName,
                IsNew = rec != null && !rec.Seen,
            };
            var lv = Parsed(e);
            string actor = e?.shameActorId;
            var def = lv != null && !string.IsNullOrEmpty(actor) ? lv.FindActor(actor) : null;
            if (def != null && e.package != null)
            {
                // Figma HoS: kẻ hãm (Movable) dùng ảnh phản ứng đầu (M02_R01 — mặt "đắc ý"); nhân vật cố định dùng ảnh BASE (L002 F02_BASE)
                it.Portrait = (def.Type == ActorType.Movable ? e.package.GetSprite(actor, actor + "_R01") : null) ?? e.package.GetSprite(actor, def.InitialAssetId);
                var st = actorSettings != null ? actorSettings : DramaPuzzle.Game.Board.ActorVisualSettings.Default;
                it.CutBottom = st.nameplateCenterFromBottom + st.nameplateHeight * 0.5f + 4f;
            }
            if (string.IsNullOrEmpty(it.Name)) it.Name = actor;
            return it;
        }

        /// <summary>Save cũ (trước Hall of Shame): level đã thắng nhưng chưa có mục → tạo mục với tên ngẫu nhiên ổn định, coi như đã dán/đã xem.</summary>
        void MigrateShame()
        {
            bool dirty = false;
            foreach (var (id, _, e) in ShameOrder())
            {
                if (!wallet.Profile.Completed.Contains(id) || HallOfShame.Get(wallet.Profile, id) != null) continue;
                var lv = Parsed(e);
                string name = null;
                if (lv != null && !string.IsNullOrEmpty(e.shameActorId))
                    NameAssigner.Assign(lv, new System.Random(id.GetHashCode())).TryGetValue(e.shameActorId, out name);
                HallOfShame.RecordWin(wallet.Profile, id, name);
                HallOfShame.MarkSeen(wallet.Profile, id);
                dirty = true;
            }
            if (dirty) Save();
        }

        List<ShameItem> ShameItems() => ShameOrder().Select(x => MakeShameItem(x.id, x.label, x.entry)).ToList();

        void ShowShameTab()
        {
            if (InLevel || !MenuShown || (paste != null && paste.IsRunning)) return;
            if (shame.IsShown) { if (shame.InCulprit) shame.BackToBoard(); return; }
            wallet.Tick();
            shame.Show(0f);
            shame.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
            shame.ShowBoard(ShameItems());
            main.Hide(0f);
            shop.Hide(0f);
            series.Hide(0f);
            nav.Navigate(NavTab.Shame);
            TrackScreen("hall_of_shame", "nav");
            UpdateShameBadge();
        }

        int OnShameThrow(string levelId, ShameThrow kind)
        {
            int n = HallOfShame.Throw(wallet.Profile, levelId, kind);
            Save();
            if (n > 0) tracking.Record("shame_reaction", ("level_id", levelId), ("reaction", kind), ("lifetime_count", n));
            return n;
        }

        void OnShameSeen(string levelId)
        {
            bool wasNew = HallOfShame.Get(wallet.Profile, levelId)?.Seen == false;
            HallOfShame.MarkSeen(wallet.Profile, levelId);
            tracking.Record("shame_photo_open", ("level_id", levelId), ("was_new", wasNew));
            Save();
            UpdateShameBadge();
        }

        void UpdateShameBadge() => nav.SetShameNew(wallet.Profile.Shame.Values.Any(r => !r.Seen && r.Pasted));

        void OnLevelWon(string levelId, IReadOnlyDictionary<string, string> names)
        {
            var e = catalog.entries.Find(x => x.levelId == levelId);
            if (e == null && seriesCatalog != null) e = seriesCatalog.entries.Find(x => x.levelId == levelId);
            string actor = e?.shameActorId;
            string shown = actor != null && names != null && names.TryGetValue(actor, out var n) ? n : null;
            if (HallOfShame.RecordWin(wallet.Profile, levelId, shown)) gameplay.Track("shame_queued");
        }

        /// <summary>Về Main Menu khi hàng chờ "Dán lên bảng" có ảnh → overlay chạy trước (GDD).</summary>
        IEnumerator PasteAfter(float delay)
        {
            if (paste == null || paste.IsRunning) yield break;
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            while (loading != null && loading.IsShown) yield return null;   // đợi Loading mờ hết
            if (!main.IsShown || InLevel) yield break;
            var order = ShameOrder();
            var ids2 = HallOfShame.Pending(wallet.Profile, order.Select(x => x.id));
            if (ids2.Count == 0) { UpdateShameBadge(); yield break; }
            var queue = ids2.Select(id => { var o = order.First(x => x.id == id); return MakeShameItem(o.id, o.label, o.entry); }).ToList();
            nav.SetInput(false);
            tracking.Record("shame_paste_offer", ("card_count", queue.Count));
            paste.Play(queue, id =>
            {
                HallOfShame.MarkPasted(wallet.Profile, id);
                Save();
                tracking.Record("shame_photo_pasted", ("level_id", id));
            }, null);
            while (paste.IsRunning) yield return null;
            nav.SetInput(true);
            UpdateShameBadge();
        }

        // ------------------------------------------------------------------ Shop
        void ShowShop(string source)
        {
            if (!MenuShown || shop.IsShown || InLevel) return;
            wallet.Tick();
            shop.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
            shop.SetWelcomeVisible(!wallet.Profile.WelcomePackBought);
            shop.Show(0f);
            main.Hide(0f);
            series.Hide(0f);
            shame.Hide(0f);
            nav.Navigate(NavTab.Shop);
            shopSource = source;
            TrackScreen("shop", source);
            tracking.Record("shop_catalog_open", ("entry_source", source), ("welcome_available", !wallet.Profile.WelcomePackBought),
                ("gold_pack_count", EconomyConfig.GoldPacks.Length), ("simulated", true));
        }

        void ShowHomeTab()
        {
            if (InLevel || main.IsShown || !MenuShown) return;
            wallet.Tick();
            main.Show(0f);
            RefreshMain();
            shop.Hide(0f);
            series.Hide(0f);
            shame.Hide(0f);
            nav.Navigate(NavTab.Home);
            TrackScreen("home", "nav");
            StartCoroutine(PasteAfter(0f));
        }

        void BuyGoldPack(int index)
        {
            if (ads == null || ads.Busy) return;
            string product = "gold_pack_" + index;
            ads.Purchase(product, shopSource, null, (r, request) =>
            {
                if (r != SimResult.Success) { Debug.Log($"[Shop] Thanh toán {r}: không cấp Gold"); return; }
                wallet.GrantGoldPack(index);
                AudioManager.Play(Sfx.Coin);
                Save();
                tracking.Record("purchase_grant", ("product_id", product), ("request_id", request), ("simulated", true));
                Debug.Log($"[Shop] Mua gói {index}: +{EconomyConfig.GoldPacks[index]} Gold → {wallet.Profile.Gold}");
                shop.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
            });
        }

        void BuyWelcomePack()
        {
            if (ads == null || ads.Busy || wallet.Profile.WelcomePackBought) return;
            ads.Purchase("welcome_pack", shopSource, null, (r, request) =>
            {
                if (r != SimResult.Success) { Debug.Log($"[Shop] Thanh toán {r}: không cấp"); return; }
                if (!wallet.TryBuyWelcomePack()) return;
                AudioManager.Play(Sfx.Coin);
                Save();
                tracking.Record("purchase_grant", ("product_id", "welcome_pack"), ("request_id", request), ("simulated", true));
                Debug.Log($"[Shop] Welcome Pack: Gold {wallet.Profile.Gold}, Note {wallet.Profile.NoteHints}, Character {wallet.Profile.CharacterHints}");
                shop.SetHud(wallet.Profile.Gold, wallet.Profile.Tickets, TimerText());
                shop.SetWelcomeVisible(false);
            });
        }

        // ------------------------------------------------------------------ Popup phụ
        void ShowSettings() => settings.Show(wallet.Profile, () => { Save(); AudioManager.ApplySettings(wallet.Profile.Music, wallet.Profile.Sound); Haptics.Enabled = wallet.Profile.Vibration; }, () => settings.Close());

        void ShowComingSoon()
        {
            TrackScreen("coming_soon", "nav");
            comingSoon.Show(() => comingSoon.Close());
        }

        void ShowEpisodeLocked(int index) => episodeLocked.Show(index >= 0 && index < playable.Count && playable[index]);

        void ShowRemoveAds()
        {
            gameplay.Track("remove_ads_offer", ("simulated", true));
            removeAds.Show(
                buy: () =>
                {
                    if (ads == null || ads.Busy) return;
                    ads.Purchase("remove_ads", "gameplay", gameplay.TrackingContext, (r, request) =>
                    {
                        if (r != SimResult.Success) { Debug.Log($"[Shop] Remove Ads {r}"); return; }
                        wallet.BuyRemoveAds(); Save();
                        gameplay.Track("remove_ads_activated", ("request_id", request), ("simulated", true));
                        AudioManager.Play(Sfx.Coin);
                        removeAds.Close();
                        gameplay.SetAdsButtonVisible(false);
                        Debug.Log("[Shop] Remove Ads đã mua");
                    });
                },
                close: () => removeAds.Close());
        }

        void OnHelpPressed(HintType t)
        {
            bool hasHint = gameplay.HasHint(t);
            gameplay.Track("help_click", ("help_type", t), ("has_inventory", hasHint));
            if (hasHint) { gameplay.BeginHint(t); return; }
            int price = t == HintType.Character ? EconomyConfig.CharacterHintPrice : EconomyConfig.NoteHintPrice;
            bool canBuy = wallet.Profile.Gold >= price;
            gameplay.Track("help_blocked", ("help_type", t), ("reason", "inventory_empty"), ("can_buy_gold", canBuy));
            string placement = t == HintType.Character ? "character_help" : "note_help";
            if (ads != null) ads.RewardOffer(placement, gameplay.TrackingContext);
            help.Show(t, canBuy,
                watchAd: () =>
                {
                    if (ads == null || ads.Busy) return;
                    ads.ShowRewarded(placement, gameplay.TrackingContext, (r, request) =>
                    {
                        gameplay.Track("help_acquire_result", ("help_type", t), ("source", "rewarded"), ("result", r), ("request_id", request));
                        if (r != SimResult.Success) return;
                        interstitial.OnRewardedCompleted();
                        wallet.GrantHintFromAd(t); GameAudio.RewardGranted(); Save(); gameplay.RefreshBadges(); help.Close();
                        ads.RewardResult(placement, request, placement, 1, gameplay.TrackingContext);
                        Debug.Log($"[Help] Rewarded +1 {t}");
                    });
                },
                buyPack: () =>
                {
                    bool bought = wallet.TryBuyHints(t);
                    gameplay.Track("help_acquire_result", ("help_type", t), ("source", "gold"), ("result", bought ? "success" : "not_enough_gold"));
                    if (!bought) return;
                    AudioManager.Play(Sfx.Coin);
                    Save(); gameplay.RefreshBadges(); help.Close();
                    Debug.Log($"[Help] Mua gói 3 {t} · Gold {wallet.Profile.Gold}");
                },
                close: () => help.Close());
        }

        // ------------------------------------------------------------------ Out of Tickets
        void OnMessagesPressed()
        {
            ShowOutOfTickets(null);
        }

        void ShowOutOfTickets(LevelRef? lr)
        {
            pending = lr;
            wallet.Tick();
            bool canPay = lr.HasValue && wallet.Profile.Gold >= EconomyConfig.GoldEntryFee;
            int adsLeft = wallet.Profile.Tickets >= EconomyConfig.MaxTickets ? 0 : wallet.AdTicketsLeftToday();
            var ticketContext = new (string, object)[] { ("target_level_id", lr.HasValue ? Entry(lr.Value)?.levelId : null), ("series_id", lr?.Series?.Id) };
            tracking.Record("ticket_offer", ticketContext, new (string, object)[]
            {
                ("entry_source", lr.HasValue ? "level_gate" : "messages"), ("can_pay_gold", canPay),
                ("rewarded_left", adsLeft), ("ticket_balance", wallet.Profile.Tickets),
            });
            if (ads != null) ads.RewardOffer("ticket", ticketContext, adsLeft > 0);
            outOfTickets.Show(
                enoughGold: canPay,
                adsLeftToday: adsLeft,
                timerProvider: TimerText,
                payGold: () =>
                {
                    if (!pending.HasValue || wallet.Profile.Gold < EconomyConfig.GoldEntryFee) return;
                    var target = pending.Value;
                    outOfTickets.Close();
                    EnterLevel(target, payGold: true, withIntro: true, source: "gold_entry");
                },
                watchAd: () =>
                {
                    if (ads == null || ads.Busy) return;
                    ads.ShowRewarded("ticket", ticketContext, (r, request) =>
                    {
                        if (r != SimResult.Success) { Debug.Log($"[Flow] Rewarded {r}: không cấp vé"); return; }
                        interstitial.OnRewardedCompleted();
                        bool ok = wallet.TryGrantTicketFromAd();
                        Save();
                        ads.RewardResult("ticket", request, "ticket", ok ? 1 : 0, ticketContext);
                        Debug.Log($"[Flow] Rewarded +1 vé: {ok} · Ticket {wallet.Profile.Tickets}");
                        if (!ok) return;
                        GameAudio.RewardGranted();
                        outOfTickets.Close();
                        if (pending.HasValue) EnterLevel(pending.Value, false, true, source: "rewarded_ticket"); // CHƯA CHỐT (GDD §5.1): tự vào lượt sau khi hồi vé
                        else if (main.IsShown) RefreshMain();
                        else RefreshSeries(); // đang ở Drama Exposed: HUD popup tự làm mới
                    });
                },
                close: () =>
                {
                    outOfTickets.Close();
                    if (!pending.HasValue) return;
                    if (main.IsShown) RefreshMain();
                    else if (series.IsShown) RefreshSeries();
                    else ShowMenuFor(pending.Value, 0.3f); // đóng Out of Tickets khi đang trong level → về menu chứa level
                });
        }
    }
}
