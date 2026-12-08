using System.Collections;
using DramaPuzzle.Game.Content;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DramaPuzzle.Game.UI.Kit;

namespace DramaPuzzle.Game.Board
{
    /// <summary>Một nhân vật trên board/khay: sprite (đã có khung bảng tên) + chữ tên đặt lên khung.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class ActorView : MonoBehaviour
    {
        [SerializeField] string actorId;
        [SerializeField] Image image;
        [SerializeField] TextMeshProUGUI label;
        [SerializeField] float scale = 1f;
        ActorVisualSettings settings;
        RectTransform visual, bounce;
        Coroutine bounceRoutine;
        Vector2 lastIdlePose;
        float idleWeight;

        public string ActorId => actorId;
        public RectTransform Rect => (RectTransform)transform;
        public float Scale => scale;
        public Sprite Sprite => image != null ? image.sprite : null;
        public string DisplayName => label != null ? label.text : "";
        internal Image SpriteImage => image;
        internal int ActiveEffects { get; set; }
        internal bool IsBouncing => bounceRoutine != null;
        internal LevelPackage Package { get; private set; }

        /// <summary>Ô tên trong local của actor: (x tâm, y mép trên, rộng) — để neo mặt mếu §8.5.2.</summary>
        public Vector3 NameplateRect()
        {
            var lr = label.rectTransform;
            var c = transform.InverseTransformPoint(lr.TransformPoint(lr.rect.center));
            var size = Vector2.Scale(lr.rect.size, (Vector2)lr.lossyScale) / Mathf.Max(1e-5f, transform.lossyScale.x);
            return new Vector3(c.x, c.y + size.y * 0.5f, size.x);
        }

        public static ActorView Create(Transform parent, ActorVisualSettings settings, LevelPackage package = null)
        {
            var go = new GameObject("Actor", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<ActorView>();
            view.settings = settings != null ? settings : ActorVisualSettings.Default;
            view.Package = package;

            view.visual = Ui.Stretch("Visual", go.transform);
            view.bounce = Ui.Stretch("Bounce", view.visual);
            view.image = view.bounce.gameObject.AddComponent<Image>();
            view.image.raycastTarget = true;

            var labelGo = new GameObject("Name", typeof(RectTransform));
            labelGo.transform.SetParent(view.bounce, false);
            view.label = labelGo.AddComponent<TextMeshProUGUI>();
            view.label.alignment = TextAlignmentOptions.Center;
            view.label.enableAutoSizing = true;
            view.label.fontSizeMin = 10f;
            view.label.textWrappingMode = TextWrappingModes.NoWrap;
            view.label.raycastTarget = false;
            return view;
        }

        /// <summary>Freeze the last sample when paused and settle the visual at the slot centre.</summary>
        public void ApplyIdle(Vector2 pose, bool playing, float blendStep)
        {
            if (!playing && idleWeight == 0f) return;
            if (playing) lastIdlePose = pose;
            idleWeight = Mathf.MoveTowards(idleWeight, playing ? 1f : 0f, blendStep);
            visual.anchoredPosition = Vector2.up * (lastIdlePose.x * idleWeight);
            visual.localRotation = Quaternion.AngleAxis(lastIdlePose.y * idleWeight, Vector3.forward);
        }

        public void Setup(string id, Sprite sprite, string displayName, float actorScale)
        {
            actorId = id;
            gameObject.name = id;
            scale = actorScale;
            label.text = displayName;
            SetSprite(sprite);
        }

        public void SetSprite(Sprite sprite)
        {
            image.sprite = sprite;
            image.enabled = sprite != null;
            var size = sprite != null ? sprite.rect.size : new Vector2(120, 180);
            Rect.sizeDelta = size * scale;
            Layout(size);
        }

        /// <summary>Cùng track nảy khi chạm tên và khi sprite đổi reaction.</summary>
        internal void PlayBounce(float end = 0.62f)
        {
            if (!isActiveAndEnabled) return;
            StopBounce();
            bounceRoutine = StartCoroutine(Bounce(end));
        }

        IEnumerator Bounce(float end)
        {
            const string frame = "530:557", layer = "530:721";
            var translation = MotionLibrary.Track(frame, layer, "TRANSLATION_Y");
            var scaleX = MotionLibrary.Track(frame, layer, "SCALE_X");
            var scaleY = MotionLibrary.Track(frame, layer, "SCALE_Y");
            for (float t = 0.1f; t < end; t += Time.unscaledDeltaTime)
            {
                float fallback = t < 0.5f ? -22f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.1f) / 0.4f)) : 0f;
                bounce.anchoredPosition = Vector2.down * translation.S(t, fallback);
                bounce.localScale = new Vector3(scaleX.S(t, 1f), scaleY.S(t, 1f), 1f);
                yield return null;
            }
            bounceRoutine = null;
            ResetBouncePose();
        }

        void OnDisable() => StopBounce();

        void StopBounce()
        {
            if (bounceRoutine == null) return;
            StopCoroutine(bounceRoutine);
            bounceRoutine = null;
            ResetBouncePose();
        }

        void ResetBouncePose()
        {
            bounce.anchoredPosition = Vector2.zero;
            bounce.localScale = Vector3.one;
        }

        void Layout(Vector2 spriteSize)
        {
            var s = settings != null ? settings : ActorVisualSettings.Default;
            var lr = label.rectTransform;
            lr.pivot = new Vector2(0.5f, 0.5f);
            var plate = Package != null ? Package.GetNameplate(actorId, image.sprite) : default;
            if (plate.width > 0f && plate.height > 0f)
            {
                lr.anchorMin = lr.anchorMax = Vector2.zero;
                lr.anchoredPosition = Vector2.Scale(plate.center, spriteSize) * scale;
                lr.sizeDelta = Vector2.Scale(plate.size, spriteSize) * scale;
            }
            else
            {
                lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0f);
                lr.anchoredPosition = new Vector2(0f, s.nameplateCenterFromBottom * scale);
                lr.sizeDelta = new Vector2(s.nameplateWidth, s.nameplateHeight) * scale;
            }
            label.fontSizeMax = s.fontSize * scale;
            label.fontSize = s.fontSize * scale;
            label.color = s.nameColor;
            if (s.font != null) label.font = s.font;
        }
    }
}
