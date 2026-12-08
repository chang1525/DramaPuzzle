using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>PNG export từ Figma (get_screenshot contentsOnly, scale 1) cho Loading, Main, Level Intro và popup Quit / Messages.</summary>
    [CreateAssetMenu(menuName = "Drama Puzzle/Flow Art")]
    public sealed class FlowArt : ScriptableObject
    {
        [Header("Loading 312:185")]
        public Sprite loadBgPattern, loadBgGlow, loadTitle, loadGirl, loadSnake, loadHearts, loadSparkles, loadKnob;
        public Sprite loadTitleDrama, loadTitleDramaExtrude, loadTitlePuzzle, loadTitlePuzzleExtrude;
        [Tooltip("Loading Animated 317:286: lớp chớp mắt (opacity 0→1 theo bước), 3 tim, 4 sparkle riêng lẻ (@2x, xoay nướng sẵn)")]
        public Sprite loadGirlBlinkClosed, loadGirlBlinkHalf, loadSnakeBlinkClosed;
        public Sprite[] loadHeartsFx, loadSparklesFx;
        [Tooltip("Main 370:2…370:8: 7 biến thể mặt mascot (Blink Half, Blink, Smirk In, Smirk, Tongue 1, Tongue 2, Tongue), đã khớp khung mascot.png")]
        public Sprite[] mascotFaces;
        [Tooltip("Level Intro 409:2 / 409:13 / 404:759-761: chớp mắt cô gái + rắn, 3 khung lè lưỡi (Tongue 1, Tongue 2, Tongue)")]
        public Sprite introGirlBlink, introSnakeBlink;
        public Sprite[] introTongues;
        [Header("Main 374:241")]
        public Sprite mainMascot, hudBubble, hudHeart, hudAdd, hudCoin, hudGear;
        public Sprite cardTail, cardTailLine, pillTailWhite, pillTailWhiteLine, pillTailLilac, pillTailLilacLine, pillPlay, pillLock;
        public Sprite playShape, playDeco, navLock, navHome, navShop;
        [Header("Level Intro 404:2")]
        public Sprite introRays, introGirl, introSnake;
        [Tooltip("404:751 / 404:753: 2 lớp tia (vàng #FFF273, hồng #FF8FC4) 2327×2327, alpha theo gradient bán kính — dựng lại từ SVG Figma")]
        public Sprite introRaysYellow, introRaysPink;
        [Header("Shop 238:2426")]
        public Sprite shopAwning, shopRays, shopWelcomeBox, shopOfferTitle, shopDiscount, shopPopular, shopBestValue;
        public Sprite shopPackGlow, shopOfferCoin, shopOfferNote, shopOfferCharacter, shopOfferChip, shopShine, shopGlossLeft, shopGlossDot;
        public Sprite[] shopPackArt, shopValueChips;
        public Sprite navSoonTag, navHomeIdle, navShopSelected, navHomeLabel, navShopLabel;
        [Header("Settings 337:2 / Remove Ads 276:20538 / Coming Soon 343:2 / Help 276:21158")]
        public Sprite setMusic, setSound, setVibrate, setKnob;
        public Sprite adsSign, adsLettering, benefitRequired, benefitBanner, benefitReward, soonLock, soonHourglass, helpReveal, helpNote;
        public Sprite[] helpCharacterSparkles;
        public Sprite helpNoteCheck, helpNotePencil;
        [Header("Popup Quit 276:20418 / Messages 276:20388")]
        public Sprite iconMessage, iconMessageBroken;
        [Header("Drama Series 536:5 / 536:579 · Nav v2")]
        public Sprite navShame, navSeries, seriesBack, seriesDone, seriesLock, peekBubble, peekGirl, peekGirlWinkMid, peekGirlWinkGrin;
        [Header("Hall of Shame 533:5 / 533:464 (export Figma)")]
        public Sprite shameIconLove, shameIconEgg, shameIconTomato, shameBtnLove, shameBtnEgg, shameBtnTomato;
        public Sprite shameSplatEgg, shameSplatTomato, shameLock, shamePin;
    }
}
