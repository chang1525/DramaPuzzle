using DramaPuzzle.Game.Board;
using DramaPuzzle.Game.Content;
using DramaPuzzle.Game.Flow;
using DramaPuzzle.Game.Services;
using DramaPuzzle.Game.UI.Kit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DramaPuzzle.Editor.Game
{
    /// <summary>Dựng scene Assets/Scenes/Game.unity: Camera + Canvas 1080×2340 (Screen Space - Camera) + Gameplay L001.</summary>
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";
        const string ArtDir = "Assets/Art/UI";

        [MenuItem("Drama Puzzle/Build Game Scene")]
        public static void Build()
        {
            ImportUiSprites();
            var art = EnsureArt();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Cream;
            cam.transform.position = new Vector3(0, 0, -10);

            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 |
                AdditionalCanvasShaderChannels.TexCoord3 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 2340);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var bg = Ui.Stretch("Screen Background", canvasGo.transform).gameObject.AddComponent<Image>();
            bg.color = Palette.Cream; bg.raycastTarget = false;
            var safe = Ui.Stretch("SafeArea", canvasGo.transform);
            var frame = Ui.Rect("App (1080x2340)", safe, 0, 0, 1080, 2340);
            var fit = safe.gameObject.AddComponent<SafeAreaFit>();
            fit.designFrame = frame;

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(null);

            var sim = new GameObject("Ad & IAP Simulator").AddComponent<AdSimulator>();

            var flow = frame.gameObject.AddComponent<AppFlow>();
            flow.catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Content/Levels/LevelCatalog.asset");
            flow.seriesCatalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Content/Levels/SeriesCatalog.asset");
            flow.art = art;
            flow.flowArt = EnsureFlowArt();
            flow.actorSettings = Resources.Load<ActorVisualSettings>("ActorVisualSettings");
            flow.ads = sim;
            flow.uiCamera = cam;
            flow.BuildAll();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath)) { list.Insert(0, new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
            Debug.Log("[GameSceneBuilder] Đã dựng " + ScenePath);
        }

        static void ImportUiSprites()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                bool dirty = ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed
                    || ti.spriteImportMode != SpriteImportMode.Single || !ti.alphaIsTransparency;
                if (!dirty) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.filterMode = FilterMode.Bilinear;
                ti.SaveAndReimport();
            }
        }


        static FlowArt EnsureFlowArt()
        {
            const string path = ArtDir + "/FlowArt.asset";
            var a = AssetDatabase.LoadAssetAtPath<FlowArt>(path);
            if (a == null) { a = ScriptableObject.CreateInstance<FlowArt>(); AssetDatabase.CreateAsset(a, path); }
            a.loadBgPattern = S("Loading/bg_pattern"); a.loadBgGlow = S("Loading/bg_glow"); a.loadTitle = S("Loading/title");
            a.loadTitleDrama = S("Loading/title_drama"); a.loadTitleDramaExtrude = S("Loading/title_drama_extrude");
            a.loadTitlePuzzle = S("Loading/title_puzzle"); a.loadTitlePuzzleExtrude = S("Loading/title_puzzle_extrude");
            a.loadGirl = S("Loading/art_girl"); a.loadSnake = S("Loading/art_snake"); a.loadHearts = S("Loading/fx_hearts");
            a.loadSparkles = S("Loading/fx_sparkles"); a.loadKnob = S("Loading/bar_knob");
            a.loadGirlBlinkClosed = S("Loading/art_girl_blink_closed"); a.loadGirlBlinkHalf = S("Loading/art_girl_blink_half"); a.loadSnakeBlinkClosed = S("Loading/art_snake_blink_closed");
            a.introGirlBlink = S("Intro/head_girl_blink"); a.introSnakeBlink = S("Intro/head_snake_blink");
            a.introTongues = new[] { S("Intro/head_snake_tongue_1"), S("Intro/head_snake_tongue_2"), S("Intro/head_snake_tongue") };
            a.mascotFaces = new[] { S("Main/mascot_blink_half"), S("Main/mascot_blink"), S("Main/mascot_smirk_in"), S("Main/mascot_smirk"), S("Main/mascot_tongue_1"), S("Main/mascot_tongue_2"), S("Main/mascot_tongue") };
            a.loadHeartsFx = new[] { S("Loading/fx_heart_1"), S("Loading/fx_heart_2"), S("Loading/fx_heart_3") };
            a.loadSparklesFx = new[] { S("Loading/fx_sparkle_1"), S("Loading/fx_sparkle_2"), S("Loading/fx_sparkle_3"), S("Loading/fx_sparkle_4") };
            a.mainMascot = S("Main/mascot"); a.hudBubble = S("Main/hud_bubble"); a.hudHeart = S("Main/hud_heart"); a.hudAdd = S("Main/hud_add");
            a.hudCoin = S("Main/hud_coin"); a.hudGear = S("Main/hud_gear"); a.cardTail = S("Main/card_tail"); a.cardTailLine = S("Main/card_tail_line");
            a.pillTailWhite = S("Main/pill_tail_white"); a.pillTailWhiteLine = S("Main/pill_tail_white_line");
            a.pillTailLilac = S("Main/pill_tail_lilac"); a.pillTailLilacLine = S("Main/pill_tail_lilac_line"); a.pillPlay = S("Main/pill_play"); a.pillLock = S("Main/pill_lock");
            a.playShape = S("Main/play_shape"); a.playDeco = S("Main/play_deco"); a.navLock = S("Main/nav_lock"); a.navHome = S("Main/nav_home"); a.navShop = S("Main/nav_shop");
            a.introRays = S("Intro/rays"); a.introGirl = S("Intro/head_girl"); a.introSnake = S("Intro/head_snake");
            a.shopAwning = S("Shop/awning");
            a.shopRays = S("Shop/layer_rays_full"); a.shopWelcomeBox = S("Shop/layer_box"); a.shopOfferTitle = S("Shop/layer_offer_title");
            a.shopDiscount = S("Shop/layer_discount"); a.shopPopular = S("Shop/layer_popular"); a.shopBestValue = S("Shop/layer_best");
            a.shopPackGlow = S("Shop/layer_glow"); a.shopShine = S("Shop/layer_shine");
            a.shopOfferCoin = S("Shop/layer_offer_coin"); a.shopOfferNote = S("Shop/layer_offer_note"); a.shopOfferCharacter = S("Shop/layer_offer_character");
            a.shopGlossLeft = S("Shop/layer_gloss_left"); a.shopGlossDot = S("Shop/layer_gloss_dot");
            a.shopPackArt = new[] { S("Shop/layer_coin_small"), S("Shop/layer_coin_medium"), S("Shop/layer_coin_large"),
                S("Shop/layer_coin_chest"), S("Shop/layer_coin_sack"), S("Shop/layer_coin_safe") };
            a.shopOfferChip = S("Shop/layer_offer_chip");
            a.shopValueChips = new[] { S("Shop/layer_value2"), S("Shop/layer_value3"), S("Shop/layer_value4"), S("Shop/layer_value5"), S("Shop/layer_value6") };
            a.navSoonTag = S("Shop/layer_shop_soon"); a.navHomeLabel = S("Shop/layer_home_label"); a.navShopLabel = S("Shop/layer_shop_label");
            a.navHomeIdle = S("Shop/nav_home_idle"); a.navShopSelected = S("Shop/nav_shop_selected");
            a.setMusic = S("Settings/icon_music"); a.setSound = S("Settings/icon_sound"); a.setVibrate = S("Settings/icon_vibrate"); a.setKnob = S("Settings/knob");
            a.adsSign = S("Popups/remove_ads_sign"); a.adsLettering = S("Popups/remove_ads_lettering");
            a.benefitRequired = S("Popups/benefit_required");
            a.benefitBanner = S("Popups/benefit_banner"); a.benefitReward = S("Popups/benefit_reward");
            a.soonLock = S("Popups/soon_lock"); a.soonHourglass = S("Popups/soon_hourglass");
            a.helpReveal = S("Popups/help_character_card");
            a.helpNote = S("Popups/help_note_sheet");
            a.helpCharacterSparkles = new[]
            {
                S("Popups/help_character_sparkle_top_right"), S("Popups/help_character_sparkle_bottom_left"),
                S("Popups/help_character_sparkle_top_left"), S("Popups/help_character_sparkle_bottom_right")
            };
            a.helpNoteCheck = S("Popups/help_note_check");
            a.helpNotePencil = S("Popups/help_note_pencil");
            a.iconMessage = S("Popups/icon_message"); a.iconMessageBroken = S("Popups/icon_message_broken");
            a.navShame = S("Series/nav_shame"); a.navSeries = S("Series/nav_series"); a.seriesBack = S("Series/icon_back"); a.seriesDone = S("Series/icon_done");
            a.seriesLock = S("Series/icon_lock"); a.peekBubble = S("Series/peek_bubble"); a.peekGirl = S("Series/peek_girl");
            a.peekGirlWinkMid = S("Series/peek_girl_wink_mid"); a.peekGirlWinkGrin = S("Series/peek_girl_wink_grin");
            AssignShame(a);
            EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets();
            return a;
        }

        /// <summary>Asset Hall of Shame (Art/UI/Shame, export Figma 533:*).</summary>
        public static void AssignShame(FlowArt a)
        {
            a.shameIconLove = S("Shame/icon_love"); a.shameIconEgg = S("Shame/icon_egg"); a.shameIconTomato = S("Shame/icon_tomato");
            a.shameBtnLove = S("Shame/btn_love"); a.shameBtnEgg = S("Shame/btn_egg"); a.shameBtnTomato = S("Shame/btn_tomato");
            a.introRaysYellow = S("Intro/rays_yellow"); a.introRaysPink = S("Intro/rays_pink");
            a.shameSplatEgg = S("Shame/splat_egg"); a.shameSplatTomato = S("Shame/splat_tomato"); a.shameLock = S("Shame/lock"); a.shamePin = S("Shame/pin");
            EditorUtility.SetDirty(a);
        }

        /// <summary>Motion spec + mặt mếu §8.5.2 (gọi được riêng qua menu, không cần dựng lại scene).</summary>
        public static void AssignMotion(GameplayArt art)
        {
            art.motionSpec = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Content/Motion/motion_spec.json");
            art.sadFaces = new[] { S("Feel/face_cry_sparkle"), S("Feel/face_shock"), S("Feel/face_ugly_cry") };
        }

        [MenuItem("Drama Puzzle/Assign Motion Spec")]
        static void AssignMotionMenu()
        {
            ImportUiSprites();
            var art = AssetDatabase.LoadAssetAtPath<GameplayArt>(ArtDir + "/GameplayArt.asset");
            AssignMotion(art);
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log($"[GameSceneBuilder] motionSpec={(art.motionSpec != null)} sadFaces={art.sadFaces.Length}");
        }

        static Sprite S(string rel) => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtDir}/{rel}.png");

        static GameplayArt EnsureArt()
        {
            const string path = ArtDir + "/GameplayArt.asset";
            var art = AssetDatabase.LoadAssetAtPath<GameplayArt>(path);
            if (art == null) { art = ScriptableObject.CreateInstance<GameplayArt>(); AssetDatabase.CreateAsset(art, path); }
            art.heartFull = S("Gameplay/heart_full"); art.heartEmpty = S("Gameplay/heart_empty");
            art.iconHome = S("Gameplay/icon_home"); art.iconNoteHint = S("Gameplay/icon_note_hint"); art.iconRevealHint = S("Gameplay/icon_reveal_hint");
            art.buttonAds = S("Gameplay/button_ads"); art.tailPink = S("Gameplay/tail_pink"); art.tailWhite = S("Gameplay/tail_white");
            art.adsTile = S("Gameplay/ads_tile"); art.adsSign = S("Gameplay/ads_sign"); art.adsLabel = S("Gameplay/ads_label");
            art.tailLilac = S("Gameplay/tail_lilac"); art.iconCheck = S("Gameplay/icon_check"); art.cardBackground = S("Gameplay/card_bg"); art.tutorialHand = S("Tutorial/hand");
            art.iconLock = S("Gameplay/icon_lock"); art.slotMystery = S("Gameplay/slot_mystery");
            art.noteThread = S("Gameplay/note_thread");
            art.avatarGirl = S("Popups/avatar_girl"); art.iconVerified = S("Popups/icon_verified"); art.iconLike = S("Popups/icon_like");
            art.iconLiked = S("Popups/icon_liked"); art.iconComment = S("Popups/icon_comment"); art.iconShare = S("Popups/icon_share");
            art.videoAdTilted = S("Popups/video_ad_tilted"); art.badgeX2 = S("Popups/badge_x2"); art.decoOmg = S("Popups/deco_omg");
            art.iconClose = S("Popups/icon_close"); art.brokenHeart = S("Popups/broken_heart"); art.iconHeartSmall = S("Popups/icon_heart_small");
            art.iconVideoAd = S("Popups/icon_video_ad"); art.coinFace = S("Popups/coin_face");
            art.hudCoin = S("Main/hud_coin"); art.hudBubble = S("Main/hud_bubble"); art.hudHeart = S("Main/hud_heart"); art.hudAdd = S("Main/hud_add");
            art.brokenHalfLeft = S("Popups/broken_half_left"); art.brokenHalfRight = S("Popups/broken_half_right");
            art.brokenHalfLeftRed = S("Popups/broken_half_left_red"); art.brokenHalfRightRed = S("Popups/broken_half_right_red");
            art.quitBubble = S("Popups/quit_bubble"); art.quitHalfLeft = S("Popups/quit_half_left"); art.quitHalfRight = S("Popups/quit_half_right");
            art.fxHearts = new[] { S("Popups/fx_heart_1"), S("Popups/fx_heart_2"), S("Popups/fx_heart_3"), S("Popups/fx_heart_4"), S("Popups/fx_heart_5"), S("Popups/fx_heart_6") };
            AssignMotion(art);
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            return art;
        }
    }
}
