using System;
using System.Collections.Generic;
using System.IO;
using FMOD;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace DramaPuzzle.Game.Audio
{
    public enum Sfx
    {
        Tap, DragPick, DragCancel, PlaceCorrect, PlaceWrong, HeartBreak, ClueUnlock, MsgTing, HintUse,
        MainReveal, Win, Lose, DramaExpose, Coin, ToggleOn, ToggleOff, Whoosh, IntroStinger, PopupOpen, PopupClose, HeartCrack, Notification,
        ThrowWhoosh, SplatEgg, SplatTomato, HeartFloat, ComboStamp, ShamePaste, PinStick, FinalPlace, CoinTick, HeartRestore,
        ConfettiPop, ReactionPop, NameBoing, Unlock, RewardGet, EpisodeSwipe,
    }

    public enum MusicTrack { None, Menu, Gameplay }

    /// <summary>
    /// Âm thanh bằng FMOD Studio (project <c>Game/FmodStudio/DramaPuzzle.fspro</c>, bank <c>Game.bank</c> + <c>Master.bank</c> trong StreamingAssets/FMOD).
    ///  • Events: event:/UI/*, event:/SFX/* (randomizer pitch/volume làm trong Studio), event:/Music/Main (menu) + event:/Music/Gameplay, crossfade trong code.
    ///  • Parameter của nhạc: Intensity (0..1, tiến độ level), LowLives (1 = còn 1 tim), Popup (1 = có popup).
    ///    Studio tự automation volume / pitch / hai lowpass (mở dần theo Intensity; muffle khi Popup) — code chỉ đặt thông số.
    ///  • PlaceCorrect có parameter Progress → pitch tăng dần.
    ///  • Bus: bus:/Music, bus:/SFX, bus:/UI — Settings MUSIC/SOUND mute đúng bus; Main Reveal ducking bằng Bus.setVolume.
    /// Tự khởi tạo (RuntimeInitializeOnLoad). Thiếu bank / lỗi FMOD → game chạy không tiếng, không crash.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        static AudioManager instance;
        public static AudioManager Instance => instance;

        const float DuckVolume = 0.28f;
        const float GameplayMusicLevel = 0.8f;   // nhạc gameplay nhỏ hơn 20% để đọc clue
        const float QuietVolume = 0.5f;          // màn ném ở Hall of Shame
        float quiet = 1f, quietTarget = 1f;

        FMOD.Studio.System studio;
        FMOD.System core;
        Bus busMusic, busSfx, busUi, busUiLoud;
        readonly Dictionary<Sfx, EventDescription[]> events = new Dictionary<Sfx, EventDescription[]>();
        readonly Dictionary<Sfx, int> lastVariant = new Dictionary<Sfx, int>();
        readonly List<(Sfx sfx, float pitch, float at)> delayed = new List<(Sfx, float, float)>();
        EventInstance menuMusic, gameMusic;
        bool menuStarted, gameStarted, ready;
        /// <summary>0 = nhạc menu, 1 = nhạc gameplay; chuyển dần để crossfade.</summary>
        float blend;
        const float CrossfadeSeconds = 1.6f;

        // thông số nhạc (làm mượt ở C#, Studio lo phần automation)
        MusicTrack track = MusicTrack.None;
        float intensityTarget = 1f, intensity = 1f;
        float blendTarget;
        float lowLives, lowLivesTarget;
        float popup, popupTarget;
        int popupDepth;
        float duckTarget = 1f, duck = 1f;
        public bool MusicOn { get; private set; } = true;
        public bool SoundOn { get; private set; } = true;

        static readonly Dictionary<Sfx, string> paths = new Dictionary<Sfx, string>
        {
            { Sfx.Tap, "event:/UI/Tap" }, { Sfx.PopupOpen, "event:/UI/PopupOpen" }, { Sfx.PopupClose, "event:/UI/PopupClose" },
            { Sfx.ToggleOn, "event:/UI/ToggleOn" }, { Sfx.ToggleOff, "event:/UI/ToggleOff" }, { Sfx.Whoosh, "event:/UI/Whoosh" }, { Sfx.Coin, "event:/UI/Coin" },
            { Sfx.DragPick, "event:/SFX/DragPick" }, { Sfx.DragCancel, "event:/SFX/DragCancel" }, { Sfx.PlaceCorrect, "event:/SFX/PlaceCorrect" },
            { Sfx.PlaceWrong, "event:/SFX/PlaceWrong" }, { Sfx.HeartBreak, "event:/SFX/HeartBreak" }, { Sfx.HeartCrack, "event:/SFX/HeartCrack" }, { Sfx.Notification, "event:/UI/Notification" }, { Sfx.ClueUnlock, "event:/SFX/ClueUnlock" },
            { Sfx.MsgTing, "event:/SFX/MsgTing" }, { Sfx.HintUse, "event:/SFX/HintUse" }, { Sfx.IntroStinger, "event:/SFX/IntroStinger" },
            { Sfx.Lose, "event:/SFX/Lose" }, { Sfx.MainReveal, "event:/SFX/MainReveal" }, { Sfx.Win, "event:/SFX/Win" }, { Sfx.DramaExpose, "event:/SFX/DramaExpose" },
            { Sfx.ThrowWhoosh, "event:/SFX/ThrowWhoosh" }, { Sfx.SplatEgg, "event:/SFX/SplatEgg" }, { Sfx.SplatTomato, "event:/SFX/SplatTomato" },
            { Sfx.HeartFloat, "event:/SFX/HeartFloat" }, { Sfx.ComboStamp, "event:/SFX/ComboStamp" }, { Sfx.ShamePaste, "event:/SFX/ShamePaste" },
            { Sfx.PinStick, "event:/SFX/PinStick" }, { Sfx.FinalPlace, "event:/SFX/FinalPlace" }, { Sfx.CoinTick, "event:/UI/CoinTick" },
            { Sfx.HeartRestore, "event:/SFX/HeartRestore" }, { Sfx.ConfettiPop, "event:/SFX/ConfettiPop" }, { Sfx.ReactionPop, "event:/SFX/ReactionPop" },
            { Sfx.NameBoing, "event:/SFX/NameBoing" }, { Sfx.Unlock, "event:/UI/Unlock" }, { Sfx.EpisodeSwipe, "event:/UI/EpisodeSwipe" }, { Sfx.RewardGet, "event:/UI/RewardGet" },
        };
        // Tiếng có nhiều biến thể: event đặt tên Name1..NameN, phát ngẫu nhiên và không lặp lại biến thể vừa phát.
        static readonly Dictionary<Sfx, int> variants = new Dictionary<Sfx, int> { { Sfx.ThrowWhoosh, 3 }, { Sfx.CoinTick, 2 }, { Sfx.ReactionPop, 3 } };

        // ------------------------------------------------------------------ khởi tạo
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject("AudioManager (FMOD Studio)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AudioManager>();
            go.AddComponent<AudioDebugOverlay>();
            go.AddComponent<StudioListener>(); // tránh cảnh báo thiếu listener (game 2D, không dùng 3D)
        }

        void Awake()
        {
            try { Init(); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[Audio] Khởi tạo FMOD lỗi, game chạy không âm thanh: " + e.Message); }
        }

        void Init()
        {
            studio = RuntimeManager.StudioSystem;
            core = RuntimeManager.CoreSystem;
            // Android: StreamingAssets nằm trong APK (đường dẫn jar:), FMOD chỉ đọc được qua file:///android_asset.
            string dir = Application.platform == RuntimePlatform.Android
                ? "file:///android_asset/FMOD"
                : Path.Combine(Application.streamingAssetsPath, "FMOD");
            foreach (var bank in new[] { "Master.bank", "Master.strings.bank", "Game.bank" })
            {
                Check(studio.loadBankFile(Path.Combine(dir, bank), LOAD_BANK_FLAGS.NORMAL, out var loaded), "bank " + bank);
                // Nạp sẵn dữ liệu âm thanh vào RAM: nếu không, FMOD đọc file mỗi lần phát nên tiếng ra trễ.
                if (bank == "Game.bank") Check(loaded.loadSampleData(), "sample data");
            }
            Check(studio.getBus("bus:/Music", out busMusic), "bus Music");
            Check(studio.getBus("bus:/SFX", out busSfx), "bus SFX");
            Check(studio.getBus("bus:/UI", out busUi), "bus UI");
            Check(studio.getBus("bus:/UILoud", out busUiLoud), "bus UILoud");
            foreach (var kv in paths)
            {
                bool many = variants.TryGetValue(kv.Key, out int n);
                var list = new List<EventDescription>();
                for (int i = 1; i <= (many ? n : 1); i++)
                {
                    string path = many ? kv.Value + i : kv.Value;
                    if (studio.getEvent(path, out var d) == RESULT.OK) list.Add(d);
                    else UnityEngine.Debug.LogWarning("[Audio] Thiếu event " + path);
                }
                if (list.Count > 0) events[kv.Key] = list.ToArray();
            }
            ready = true;
            core.getVersion(out uint ver);
            UnityEngine.Debug.Log($"[Audio] FMOD Studio {(ver >> 16):x}.{((ver >> 8) & 0xff):x2}.{(ver & 0xff):x2} · bank Game · {events.Count} event · bus Music/SFX/UI");
        }

        static void Check(RESULT r, string what) { if (r != RESULT.OK) throw new Exception($"{what}: {r}"); }

        // ------------------------------------------------------------------ SFX
        public static void Play(Sfx s) => instance?.Request(s);

        /// <summary>Phát có đổi cao độ và/hoặc trễ (giây, thời gian thật).</summary>
        public static void Play(Sfx s, float pitch, float delay = 0f)
        {
            if (instance == null) return;
            if (delay > 0f) instance.delayed.Add((s, pitch, Time.unscaledTime + delay));
            else instance.PlayInternal(s, null, pitch);
        }

        bool Pick(Sfx s, out EventDescription d)
        {
            d = default;
            if (!events.TryGetValue(s, out var list)) return false;
            int i = 0;
            if (list.Length > 1)
            {
                int last = lastVariant.TryGetValue(s, out var l) ? l : -1;
                i = UnityEngine.Random.Range(0, last < 0 ? list.Length : list.Length - 1);
                if (last >= 0 && i >= last) i++;
                lastVariant[s] = i;
            }
            d = list[i];
            return true;
        }

        // Tap phát NGAY (không trễ). Nếu cùng cú bấm đó còn có tiếng "to hơn" (popup, whoosh, xu, toggle, stinger…) thì tắt luôn Tap vừa phát,
        // tránh hai tiếng chồng nhau (PopupOpen/Close dùng chung file với Tap, chỉ lệch pitch).
        EventInstance lastTap; int lastTapFrame = -1;

        void Request(Sfx s)
        {
            if (!ready) return;
            if (s == Sfx.Tap)
            {
                if (lastTapFrame >= 0) { lastTap.release(); lastTapFrame = -1; } // hai Tap trong cùng frame: nhả cái cũ
                if (!Pick(s, out var d) || d.createInstance(out var inst) != RESULT.OK) return;
                inst.start(); // chưa release: giữ lại để có thể tắt nếu cùng frame có tiếng khác
                lastTap = inst; lastTapFrame = Time.frameCount;
                return;
            }
            if (lastTapFrame == Time.frameCount && (s == Sfx.PopupOpen || s == Sfx.PopupClose || s == Sfx.Whoosh || s == Sfx.Coin
                || s == Sfx.ToggleOn || s == Sfx.ToggleOff || s == Sfx.IntroStinger || s == Sfx.HintUse
                || s == Sfx.RewardGet || s == Sfx.EpisodeSwipe || s == Sfx.HeartFloat || s == Sfx.ThrowWhoosh))
            {
                lastTap.stop(STOP_MODE.IMMEDIATE);
                lastTapFrame = -1;
            }
            PlayInternal(s, null);
        }

        void LateUpdate()
        {
            // giải phóng Tap của frame trước (instance tự dừng khi âm thanh hết)
            if (lastTapFrame >= 0 && lastTapFrame != Time.frameCount) { lastTap.release(); lastTapFrame = -1; }
        }

        /// <summary>Đặt đúng: parameter Progress (0..1) làm pitch tăng dần — nhân vật cuối nghe "cao" nhất.</summary>
        /// <summary>§8.5.1a: "ting" theo combo — combo 2 cao hơn combo 1 (+2 cung), từ combo 3 cao nhất (+4 cung) và giữ nguyên.</summary>
        public static void PlayCorrect(float progress, int combo = 1) => instance?.PlayInternal(Sfx.PlaceCorrect, Mathf.Clamp01(progress), ComboPitch(combo));

        public static float ComboPitch(int combo) => Mathf.Pow(2f, (combo >= 3 ? 4 : combo == 2 ? 2 : 0) / 12f);

        /// <summary>Có popup đang mở (đồng hồ combo dừng).</summary>
        public static bool AnyPopup => instance != null && instance.popupDepth > 0;

        void PlayInternal(Sfx s, float? progress, float pitch = 1f)
        {
            if (!ready || !Pick(s, out var d)) return;
            if (d.createInstance(out var inst) != RESULT.OK) return;
            if (progress.HasValue) inst.setParameterByName("Progress", progress.Value);
            if (pitch != 1f) inst.setPitch(pitch);
            inst.start();
            inst.release();
            studio.update(); // gửi lệnh phát đi ngay, không đợi lượt update sau của FMOD
        }

        // ------------------------------------------------------------------ Nhạc
        public static void Music(MusicTrack t) => instance?.SetTrack(t);
        public static void Intensity(float v) { if (instance != null) instance.intensityTarget = Mathf.Clamp01(v); }
        public static void LowLives(bool on) { if (instance != null) instance.lowLivesTarget = on ? 1f : 0f; }
        public static void ResetPopups() { if (instance != null) { instance.popupDepth = 0; instance.popupTarget = 0f; instance.duckTarget = 1f; } }
        public static void PopupOpened() { if (instance != null) instance.SetPopupDepth(+1); }
        public static void PopupClosed() { if (instance != null) instance.SetPopupDepth(-1); }
        /// <summary>Ducking thủ công (Main Reveal → Drama Exposed): Bus.setVolume của bus Music.</summary>
        public static void Duck(bool on) { if (instance != null) instance.duckTarget = on ? DuckVolume : 1f; }

        void SetTrack(MusicTrack t)
        {
            if (!ready || t == track) return;
            track = t;
            if (t == MusicTrack.None) { StopMusic(ref menuMusic, ref menuStarted, STOP_MODE.ALLOWFADEOUT); StopMusic(ref gameMusic, ref gameStarted, STOP_MODE.ALLOWFADEOUT); return; }
            blendTarget = t == MusicTrack.Gameplay ? 1f : 0f;
            if (t == MusicTrack.Menu)
            {
                if (!menuStarted) menuStarted = StartMusic("event:/Music/Main", out menuMusic, 1f);
                else menuMusic.setPaused(false); // nhạc menu chạy tiếp từ chỗ đã dừng
                intensityTarget = 1f; lowLivesTarget = 0f; // Main/Shop: nhạc "mở" hoàn toàn
            }
            else
            {
                if (!gameStarted) gameStarted = StartMusic("event:/Music/Gameplay", out gameMusic, 0f);
                intensityTarget = 0f;
            }
        }

        bool StartMusic(string path, out EventInstance inst, float startIntensity)
        {
            inst = default;
            if (studio.getEvent(path, out var d) != RESULT.OK || d.createInstance(out inst) != RESULT.OK) return false;
            inst.setParameterByName("Intensity", startIntensity, true);
            inst.setVolume(0f);
            inst.start();
            return true;
        }

        static void StopMusic(ref EventInstance inst, ref bool started, STOP_MODE mode)
        {
            if (!started) return;
            inst.stop(mode); inst.release(); started = false;
        }

        /// <summary>Crossfade giữ công suất (cos/sin): giữa chừng không bị hụt tiếng. Nhạc tắt hẳn thì dừng / tạm dừng.</summary>
        void UpdateMusic(float dt)
        {
            blend = Mathf.MoveTowards(blend, blendTarget, dt / CrossfadeSeconds);
            float angle = blend * Mathf.PI * 0.5f;
            if (menuStarted)
            {
                menuMusic.setVolume(Mathf.Max(0f, Mathf.Cos(angle)));
                if (blend >= 1f) menuMusic.setPaused(true);
                Drive(menuMusic, 1f); // đang rời đi: giữ nguyên độ sáng, không bị bóp theo tiến độ level
            }
            if (gameStarted)
            {
                gameMusic.setVolume(Mathf.Sin(angle) * GameplayMusicLevel);
                Drive(gameMusic, intensity);
                if (blend <= 0f && blendTarget <= 0f) StopMusic(ref gameMusic, ref gameStarted, STOP_MODE.IMMEDIATE); // vào level sau phát lại từ đầu
            }
        }

        void Drive(EventInstance m, float level)
        {
            // Intensity là liên tục (làm mượt ở C#); LowLives / Popup là rời rạc 0/1 trong Studio
            m.setParameterByName("Intensity", level, true);
            m.setParameterByName("LowLives", lowLives >= 0.5f ? 1f : 0f, true);
            m.setParameterByName("Popup", popup >= 0.5f ? 1f : 0f, true);
        }

        public static void Quiet(bool on) { if (instance != null) instance.quietTarget = on ? QuietVolume : 1f; }

        void SetPopupDepth(int d)
        {
            popupDepth = Mathf.Max(0, popupDepth + d);
            popupTarget = popupDepth > 0 ? 1f : 0f;
        }

        // ------------------------------------------------------------------ Settings (profile)
        public static void ApplySettings(bool music, bool sound) => instance?.Apply(music, sound);

        void Apply(bool musicOn, bool soundOn)
        {
            MusicOn = musicOn; SoundOn = soundOn;
            if (!ready) return;
            busMusic.setMute(!musicOn);
            busSfx.setMute(!soundOn);
            busUi.setMute(!soundOn);
            busUiLoud.setMute(!soundOn);
        }

        // ------------------------------------------------------------------ vòng lặp
        void Update()
        {
            if (!ready) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = delayed.Count - 1; i >= 0; i--)
                if (Time.unscaledTime >= delayed[i].at) { var q = delayed[i]; delayed.RemoveAt(i); PlayInternal(q.sfx, null, q.pitch); }
            intensity = Mathf.MoveTowards(intensity, intensityTarget, dt * 0.6f);
            lowLives = Mathf.MoveTowards(lowLives, lowLivesTarget, dt * 2f);
            popup = Mathf.MoveTowards(popup, popupTarget, dt * 4f);
            duck = Mathf.MoveTowards(duck, duckTarget, dt * 2.2f);
            quiet = Mathf.MoveTowards(quiet, quietTarget, dt * 1.5f);
            busMusic.setVolume(duck * quiet);
            UpdateMusic(dt);
        }

        void OnDestroy()
        {
            if (!ready) return;
            ready = false;
            StopMusic(ref menuMusic, ref menuStarted, STOP_MODE.IMMEDIATE);
            StopMusic(ref gameMusic, ref gameStarted, STOP_MODE.IMMEDIATE);
            if (instance == this) instance = null;
        }

        // ------------------------------------------------------------------ thông số cho màn debug
        public struct Stats
        {
            public int channelsPlaying; public float cpuDsp, cpuStream; public float intensity, gameplay, lowLives, popup, duck;
            public bool musicOn, soundOn; public MusicTrack track; public int popupDepth; public int loadedSfx; public float busMusicVol;
        }

        public Stats Snapshot()
        {
            var st = new Stats { intensity = intensity, gameplay = blend, lowLives = lowLives, popup = popup, duck = duck, musicOn = MusicOn, soundOn = SoundOn, track = track, popupDepth = popupDepth, loadedSfx = events.Count };
            if (ready)
            {
                core.getChannelsPlaying(out st.channelsPlaying);
                core.getCPUUsage(out var cpu);
                st.cpuDsp = cpu.dsp; st.cpuStream = cpu.stream;
                busMusic.getVolume(out st.busMusicVol);
            }
            return st;
        }
    }
}
