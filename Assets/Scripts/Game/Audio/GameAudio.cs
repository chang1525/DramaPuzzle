using UnityEngine;

namespace DramaPuzzle.Game.Audio
{
    /// <summary>
    /// "Kịch bản âm thanh": code gameplay chỉ báo CHUYỆN GÌ vừa xảy ra, class này quyết định phát tiếng nào,
    /// xếp nhịp (trễ), đổi cao độ và chống spam. <see cref="AudioManager"/> lo phần FMOD (bank, bus, nhạc).
    /// </summary>
    public static class GameAudio
    {
        static float nextReactionAt;

        // ------------------------------------------------------------------ Gameplay
        public static void Correct(float progress, int combo, bool lastActor)
        {
            AudioManager.PlayCorrect(progress, combo);
            AudioManager.Intensity(progress);
            if (lastActor) { AudioManager.Play(Sfx.FinalPlace); Haptics.Success(); }
            else if (combo >= 3) AudioManager.Play(Sfx.ConfettiPop, 1f, 0.08f);
        }

        public static void Wrong()
        {
            AudioManager.Play(Sfx.PlaceWrong);
            AudioManager.Play(Sfx.HeartBreak);
            Haptics.Wrong();
        }

        public static void ClueDone() => AudioManager.Play(Sfx.ClueUnlock);
        /// <summary>Trễ một nhịp để không đè lên tiếng "xong clue".</summary>
        public static void NewClue() => AudioManager.Play(Sfx.MsgTing, 1f, 0.25f);
        public static void HeartRestored() => AudioManager.Play(Sfx.HeartRestore);
        public static void NameTapped() => AudioManager.Play(Sfx.NameBoing);

        /// <summary>Nhân vật khác đổi biểu cảm. Nhiều người cùng phản ứng chỉ kêu một lần.</summary>
        public static void Reaction()
        {
            if (Time.unscaledTime < nextReactionAt) return;
            nextReactionAt = Time.unscaledTime + 0.6f;
            AudioManager.Play(Sfx.ReactionPop, 1f, 0.3f);
        }

        public static void OutOfLives()
        {
            AudioManager.Play(Sfx.Lose);
            Haptics.Heavy();
        }

        // ------------------------------------------------------------------ Thắng / thưởng
        public static void Victory()
        {
            AudioManager.Play(Sfx.DramaExpose);
            AudioManager.Play(Sfx.Win, 1f, 0.3f);
        }

        /// <summary>Từng xu chạm ví: cao dần 1 bán cung, tối đa 1 quãng tám.</summary>
        public static void CoinLanded(int index) => AudioManager.Play(Sfx.CoinTick, Semitones(Mathf.Min(index, 12)));
        public static void RewardGranted() => AudioManager.Play(Sfx.RewardGet);

        public static void SeriesUnlocked()
        {
            AudioManager.Play(Sfx.Coin);
            AudioManager.Play(Sfx.Unlock, 1f, 0.2f);
        }

        public static void SeriesComplete() => AudioManager.Play(Sfx.Win, 1f, 0.2f);

        // ------------------------------------------------------------------ Hall of Shame
        public static void Throw(bool love) => AudioManager.Play(love ? Sfx.HeartFloat : Sfx.ThrowWhoosh);
        public static void Splat(bool egg) => AudioManager.Play(egg ? Sfx.SplatEgg : Sfx.SplatTomato);

        /// <summary>Cú chốt x50: cùng tiếng bẹp nhưng bóp trầm cho "khổng lồ", xếp thêm một lớp trễ.</summary>
        public static void GiantSplat(bool egg)
        {
            var s = egg ? Sfx.SplatEgg : Sfx.SplatTomato;
            AudioManager.Play(s, Semitones(-7));
            AudioManager.Play(s, Semitones(-3), 0.07f);
            Haptics.Heavy();
        }

        public static void ComboStamp(bool max) => AudioManager.Play(Sfx.ComboStamp, max ? Semitones(4) : 1f);
        public static void PhotoPopped() => AudioManager.Play(Sfx.ShamePaste);
        public static void PhotoPinned(int index) => AudioManager.Play(Sfx.PinStick, Semitones(index * 2));

        static float Semitones(float n) => Mathf.Pow(2f, n / 12f);
    }
}
