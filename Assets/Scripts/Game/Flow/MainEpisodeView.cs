using System;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Game.Content;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>One view keeps the identity, content and layout of an episode through every feed pose.</summary>
    internal sealed class MainEpisodeView
    {
        internal const float FirstPillY = 1104f, PillStep = 161f;
        const float HookWidth = 912f, HookSize = 46f, HookLeading = 1.12f;
        const float SceneWidth = 952f, SceneHeight = 560f;
        static readonly Color LockedFill = Palette.Hex(0xD8C5EF);

        internal struct Layout
        {
            public Rect Bubble;
            public float Expansion, Visibility;
            public Color Fill;

            public static Layout Interpolate(Layout from, Layout to, float p) => new Layout
            {
                Bubble = new Rect(Vector2.LerpUnclamped(from.Bubble.position, to.Bubble.position, p),
                    Vector2.LerpUnclamped(from.Bubble.size, to.Bubble.size, p)),
                Expansion = Mathf.LerpUnclamped(from.Expansion, to.Expansion, p),
                Visibility = Mathf.LerpUnclamped(from.Visibility, to.Visibility, p),
                Fill = Color.Lerp(from.Fill, to.Fill, p)
            };
        }

        public RectTransform Root { get; }
        public int Number { get; }
        public float CaptionExtra { get; private set; }
        public bool Unlocked { get; private set; }

        readonly RoundedBox bubble, sceneClip, sceneBorder, tag;
        readonly MainEpisodeTail tail, tailLine;
        readonly RectTransform sceneContent, tagMotion, labelFrame, labelArt;
        readonly CanvasGroup group, sceneOpacity, tagOpacity, hookOpacity;
        readonly TextMeshProUGUI hook;
        readonly Image background, play, padlock;
        readonly Image[] actors = new Image[2];
        readonly Button pill;
        LevelPackage package;
        LevelDefinition level;
        string caption;
        int pillIndex;
        Layout current, from, to;
        bool tweening, morphingCard;

        public MainEpisodeView(int number, RectTransform feed, FlowArt art, Action<int> pick)
        {
            Number = number;
            pillIndex = number - 1;
            Root = Ui.Stretch($"Ep {number:00}", feed);
            group = Root.gameObject.AddComponent<CanvasGroup>();

            bubble = Ui.Box("Bubble", Root, 0f, 0f, 292f, 112f, Palette.White, 56f, 5f);
            pill = Ui.MakeButton(bubble.gameObject, () => pick(pillIndex), tapSound: false); // đổi tập đã có tiếng EpisodeSwipe
            tail = Ui.Rect("Tail", Root, 0f, 0f, 84f, 72.5f).gameObject.AddComponent<MainEpisodeTail>();
            tailLine = Ui.Rect("Tail Line", Root, 0f, 0f, 84f, 63.5f).gameObject.AddComponent<MainEpisodeTail>();
            tail.raycastTarget = tailLine.raycastTarget = false;
            tailLine.color = Palette.Ink;

            sceneClip = Ui.Box("Scene", Root, 0f, 0f, SceneWidth, SceneHeight, Palette.White, 40f);
            sceneClip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            sceneOpacity = sceneClip.gameObject.AddComponent<CanvasGroup>();
            sceneContent = Ui.Rect("Scene Content", sceneClip.transform, 0f, 0f, SceneWidth, SceneHeight);
            background = Ui.Img("Scene BG", sceneContent, 0f, 0f, null);
            for (int i = 0; i < actors.Length; i++) actors[i] = Ui.Img($"Actor {i + 1}", sceneContent, 0f, 0f, null);
            sceneBorder = Ui.Box("Scene Border", Root, 0f, 0f, SceneWidth, SceneHeight, Color.clear, 40f, 5f);

            tagMotion = Ui.Rect("Episode Tag", Root, 0f, 0f, 330f, 142f);
            tag = Ui.Box("Tag", tagMotion, 0f, 0f, 330f, 142f, Palette.Pink, 44f, 7f);
            tagOpacity = tag.gameObject.AddComponent<CanvasGroup>();
            labelFrame = Ui.Rect("Label", tagMotion, 0f, 0f, 245f, 116f);
            labelArt = Ui.Rect("Text and Stroke", labelFrame, 0f, 0f, 245f, 116f);
            var label = Ui.Text("EP", labelArt, $"EP.{number:00}", 0f, 0f, 270f, TextStyles.Bold,
                96f, Palette.White, 4.645161f, 1.05f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            hook = Ui.Text("Hook", Root, "", 0f, 0f, HookWidth, TextStyles.SemiBold, HookSize, Palette.Ink, 0f, HookLeading);
            hookOpacity = hook.gameObject.AddComponent<CanvasGroup>();
            play = Ui.Img("Icon - Play", Root, 0f, 0f, art.pillPlay);
            padlock = Ui.Img("Icon - Lock", Root, 0f, 0f, art.pillLock);
        }

        public void SetPill(int index, bool unlocked)
        {
            pillIndex = index;
            Unlocked = unlocked;
        }

        public void SetDetails(MainModel model)
        {
            SetPill(model.EpisodeNumber - 1, model.Unlocked);
            string teaser = model.Teaser ?? "";
            if (caption != teaser)
            {
                caption = teaser;
                var rect = hook.rectTransform;
                var previousSize = rect.sizeDelta;
                rect.sizeDelta = new Vector2(HookWidth, 156f);
                hook.text = teaser;
                hook.ForceMeshUpdate(ignoreActiveState: true);
                CaptionExtra = (Mathf.Clamp(hook.textInfo.lineCount, 1, 3) - 1) * 52f;
                rect.sizeDelta = previousSize;
            }

            if (package == model.Package && level == model.Level) return;
            package = model.Package;
            level = model.Level;
            background.sprite = package != null ? package.background : null;
            foreach (var actor in actors) actor.sprite = null;
            if (level == null || package == null) return;
            int i = 0;
            foreach (var actor in level.Actors)
            {
                if (actor.Type != ActorType.Movable) continue;
                var sprite = package.GetSprite(actor.Id, actor.InitialAssetId);
                if (sprite == null) continue;
                actors[i++].sprite = sprite;
                if (i == actors.Length) break;
            }
        }

        float PillWidth => Number switch { 2 or 3 => 293f, 5 => 289f, 6 or 7 => 291f, _ => 292f };

        public Layout Expanded() => new Layout
        {
            Bubble = new Rect(40f, 340f, 1000f, 696f + CaptionExtra),
            Expansion = 1f, Visibility = 1f, Fill = Palette.White
        };

        public Layout Compact(float y, bool shown) => new Layout
        {
            Bubble = new Rect(179f, y, PillWidth, 112f),
            Visibility = shown ? 1f : 0f,
            Fill = Unlocked ? Palette.White : LockedFill
        };

        public void MoveTo(Layout target, bool animate)
        {
            from = current;
            to = target;
            tweening = animate && (from.Visibility > 0f || to.Visibility > 0f || Root.gameObject.activeSelf);
            morphingCard = from.Expansion > 0f || to.Expansion > 0f;
            if (tweening)
            {
                Root.gameObject.SetActive(true);
                Draw(from, morphingCard);
            }
            else Complete();
        }

        public void Pose(float progress)
        {
            if (tweening) Draw(Layout.Interpolate(from, to, progress), morphingCard);
        }

        public void Complete()
        {
            tweening = false;
            Draw(to, false);
            Root.gameObject.SetActive(to.Visibility > 0f);
        }

        void Draw(Layout pose, bool keepCardOpaque)
        {
            current = pose;
            float expand = pose.Expansion;
            float detail = Mathf.Clamp01(expand);
            var b = pose.Bubble;
            group.alpha = keepCardOpaque ? 1f : Mathf.Clamp01(pose.Visibility);
            pill.interactable = detail < 0.65f && group.alpha > 0.5f;
            SetRect(bubble.rectTransform, b.x, b.y, b.width, b.height);
            bubble.Fill = tail.color = pose.Fill;

            SetRect(tail.rectTransform, b.x + Mix(53.87256f, 70f, expand), b.yMax + Mix(-8f, -6f, expand),
                Mix(32.707485f, 84f, expand), Mix(28.642084f, 72.5f, expand), Mix(-3.748605f, 0f, expand));
            tail.SetPath(false, 2f / 11f);
            SetRect(tailLine.rectTransform, b.x + Mix(53.90625f, 70f, expand), b.yMax + Mix(-4f, -6f, expand),
                Mix(33.014919f, 84f, expand), Mix(26.747326f, 63.5f, expand), Mix(-1.941328f, 0f, expand));
            tailLine.SetPath(true, Mix(4.553782f / 33.014919f, 11.586207f / 84f, expand));

            float cx = b.x + Mix(8f, 24f, expand), cy = b.y + Mix(8f, 24f, expand);
            float w = b.width - Mix(16f, 48f, expand), h = Mix(96f, SceneHeight, expand);
            SetRect(sceneClip.rectTransform, cx, cy, w, h);
            SetRect(sceneBorder.rectTransform, cx, cy, w, h);
            sceneClip.Radius = sceneBorder.Radius = Mix(48f, 40f, expand);
            sceneOpacity.alpha = detail;
            sceneBorder.color = new Color(1f, 1f, 1f, detail);
            if (detail > 0f) SetSceneContents(w, h);

            float tagX = Mix(20f, -23.44434f, expand), tagY = Mix(10f, -30.27743f, expand);
            float tagWidth = Mix(PillWidth - 110f, 329.6378f, expand), tagHeight = Mix(92f, 141.626f, expand);
            SetRect(tagMotion, b.x + tagX, b.y + tagY, tagWidth, tagHeight);
            SetRect(tag.rectTransform, 0f, 0f, tagWidth, tagHeight, Mix(0f, 10.15654f, expand));
            tag.Radius = Mix(46f, 44f, expand);
            tag.SetBorder(Palette.Ink, Mix(5f, 7f, expand));
            tagOpacity.alpha = detail;

            SetRect(labelFrame, Mix(36f, Number == 4 ? 18.239f : 17.75049f, expand) - tagX,
                Mix(22f, Number == 4 ? -27.79f : -27.70441f, expand) - tagY,
                Mix(PillWidth - 150f, Number == 4 ? 244f : 245f, expand), Mix(68f, 116f, expand),
                Mix(0f, 10.06248f, expand));
            labelArt.localScale = Vector3.one * (Mix(56f, 96f, expand) / 96f);

            float hookTop = TextStyles.TopOffset(hook.font, HookSize, HookLeading);
            float compactHookWidth = Number switch { 2 => 554f, 3 => 999f, _ => HookWidth };
            SetRect(hook.rectTransform, b.x + Mix(20f, 44f, expand), b.y + Mix(10f, 610f, expand) + hookTop,
                Mix(compactHookWidth, HookWidth, expand), Mix(Number is 2 or 3 ? 52f : 52f + CaptionExtra, 52f + CaptionExtra, expand) - hookTop);
            hookOpacity.alpha = detail;

            float iconAlpha = 1f - detail;
            SetRect(play.rectTransform, b.x + Mix(PillWidth - 76f, 900f, expand), b.y + Mix(30f, 20f, expand),
                Mix(42f, 48.46f, expand), Mix(52f, 60f, expand));
            SetRect(padlock.rectTransform, b.x + Mix(PillWidth - 80f, 900f, expand), b.y + Mix(28f, 20f, expand),
                Mix(46f, 49.29f, expand), Mix(56f, 60f, expand));
            play.color = new Color(1f, 1f, 1f, Unlocked ? iconAlpha : 0f);
            padlock.color = new Color(1f, 1f, 1f, Unlocked ? 0f : iconAlpha);
        }

        void SetSceneContents(float w, float h)
        {
            SetRect(sceneContent, 0f, 0f, w, h);
            if (background.sprite != null)
            {
                var original = background.sprite.rect.size;
                float scale = Mathf.Max(w / original.x, h / original.y);
                var size = original * scale;
                SetRect(background.rectTransform, (w - size.x) * 0.5f, (h - size.y) * 0.55f, size.x, size.y);
            }
            background.enabled = background.sprite != null;
            for (int i = 0; i < actors.Length; i++)
            {
                var image = actors[i];
                image.enabled = image.sprite != null;
                if (!image.enabled) continue;
                float height = h * (480f / SceneHeight);
                float width = height * image.sprite.rect.width / image.sprite.rect.height;
                SetRect(image.rectTransform, w * (i == 0 ? 0.27f : 0.73f) - width * 0.5f,
                    h - height + h * (100f / SceneHeight), width, height);
            }
        }

        public void Wobble(float tagAngle, float lockAngle)
        {
            if (!Root.gameObject.activeSelf) return;
            float expand = Mathf.Clamp01(current.Expansion);
            tagMotion.localRotation = Quaternion.Euler(0f, 0f, -tagAngle * expand);
            padlock.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -lockAngle * (1f - expand));
        }

        static float Mix(float a, float b, float p) => Mathf.LerpUnclamped(a, b, p);

        static void SetRect(RectTransform rect, float x, float y, float w, float h, float angle = 0f)
        {
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
