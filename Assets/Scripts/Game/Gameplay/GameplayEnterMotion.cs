using System;
using System.Collections.Generic;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>Plays the CSS keyframe export from Figma 434:2 on the live gameplay UI.</summary>
    internal sealed class GameplayEnterMotion
    {
        enum Property { Opacity, Scale, ScaleX, ScaleY, TranslateX, TranslateY, Rotate }
        enum Easing { Linear, EaseOut, EaseIn, EaseInOut, Overshoot, Hold }

        static readonly Func<float, float>[] Curves =
        {
            Tween.Linear, Tween.CssEaseOut, Tween.CssEaseIn, Tween.CssEaseInOut,
            Tween.Overshoot, t => t < 1f ? 0f : 1f
        };

        [Serializable]
        sealed class Track
        {
            public Property property;
            public float[] times, values;
            public Easing[] easing;
            Func<float, float>[] curves;

            public float Sample(float time)
            {
                if (curves == null)
                {
                    curves = Array.ConvertAll(easing, ease => Curves[(int)ease]);
                }
                return Tween.Keys(time, times, values, curves);
            }
        }

        [Serializable]
        sealed class Layer
        {
            public string id;
            public Track[] tracks;
        }

        [Serializable]
        sealed class Timeline
        {
            public float duration;
            public Layer[] layers;
        }

        sealed class Binding
        {
            readonly RectTransform rect;
            readonly CanvasGroup opacity;
            readonly Track[] tracks;
            readonly Vector2 originalPivot, originalPosition, centerPosition;
            readonly Quaternion rotation;
            readonly Vector3 scale;
            readonly float alpha;

            public Binding(RectTransform rect, Track[] tracks, bool opacityOnly)
            {
                this.rect = rect;
                this.tracks = opacityOnly ? Array.FindAll(tracks, track => track.property == Property.Opacity) : tracks;
                originalPivot = rect.pivot;
                originalPosition = rect.anchoredPosition;
                rotation = rect.localRotation;
                scale = rect.localScale;
                if (Array.Exists(this.tracks, track =>
                    track.property == Property.Scale || track.property == Property.ScaleX ||
                    track.property == Property.ScaleY || track.property == Property.Rotate))
                {
                    var pivotOffset = Vector2.Scale(rect.rect.size, new Vector2(0.5f, 0.5f) - originalPivot);
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.anchoredPosition = originalPosition + (Vector2)(rotation * Vector3.Scale(pivotOffset, scale));
                }
                centerPosition = rect.anchoredPosition;

                if (Array.Exists(this.tracks, track => track.property == Property.Opacity))
                {
                    if (!rect.TryGetComponent(out CanvasGroup existing)) existing = rect.gameObject.AddComponent<CanvasGroup>();
                    opacity = existing;
                    alpha = opacity.alpha;
                }
            }

            public void Pose(float time)
            {
                var offset = Vector2.zero;
                var multiplier = Vector3.one;
                float angle = 0f;
                foreach (var track in tracks)
                {
                    float value = track.Sample(time);
                    switch (track.property)
                    {
                        case Property.Opacity: opacity.alpha = alpha * value; break;
                        case Property.Scale: multiplier.x = multiplier.y = value; break;
                        case Property.ScaleX: multiplier.x = value; break;
                        case Property.ScaleY: multiplier.y = value; break;
                        case Property.TranslateX: offset.x = value; break;
                        case Property.TranslateY: offset.y = -value; break;
                        case Property.Rotate: angle = -value * Mathf.Rad2Deg; break;
                    }
                }
                rect.anchoredPosition = centerPosition + offset;
                rect.localScale = Vector3.Scale(scale, multiplier);
                rect.localRotation = rotation * Quaternion.Euler(0f, 0f, angle);
            }

            public void Restore()
            {
                if (rect == null) return;
                rect.pivot = originalPivot;
                rect.anchoredPosition = originalPosition;
                rect.localRotation = rotation;
                rect.localScale = scale;
                if (opacity != null) opacity.alpha = alpha;
            }
        }

        static Timeline timeline;
        static Dictionary<string, Track[]> tracksByLayer;
        readonly List<Binding> bindings = new List<Binding>();
        readonly List<GameObject> temporary = new List<GameObject>();
        static readonly string[] actors = { "434:14", "434:121" };
        static readonly string[] cards = { "434:192", "434:294", "434:405", "434:468", "434:587" };
        static readonly string[][] notes =
        {
            new[] { "434:652", "434:653", "434:657", "434:658", "434:660", "434:661", "439:30", "439:3", "439:12", "439:21" },
            new[] { "434:664", "434:665", "434:669", "434:670", "434:672", "434:673", "439:131", "439:104", "439:113", "439:122" },
            new[] { "434:676", "434:677", "434:682", "434:683", "434:685", "434:686", "439:232", "439:205", "439:214", "439:223" }
        };

        public float Duration => timeline.duration;

        public static GameplayEnterMotion Create()
        {
            if (timeline == null)
            {
                var source = Resources.Load<TextAsset>("GameplayEnterMotion");
                if (source == null)
                {
                    Debug.LogError("[Gameplay] Missing GameplayEnterMotion.json");
                    return null;
                }
                timeline = JsonUtility.FromJson<Timeline>(source.text);
                tracksByLayer = new Dictionary<string, Track[]>();
                foreach (var layer in timeline.layers) tracksByLayer.Add(layer.id, layer.tracks);
            }
            return new GameplayEnterMotion();
        }

        public void Bind(string id, RectTransform rect, bool opacityOnly = false) =>
            bindings.Add(new Binding(rect, tracksByLayer[id], opacityOnly));

        public void BindActor(RectTransform rect, int index) =>
            Bind(actors[Mathf.Min(index, actors.Length - 1)], rect);

        public void BindCard(RectTransform rect, int index) =>
            Bind(cards[Mathf.Min(index, cards.Length - 1)], rect);

        public void BindNotes(IReadOnlyList<NoteRow> rows)
        {
            string[] owner = notes[(int)NoteStyle.Active];
            foreach (var row in rows)
            {
                if (row.Text == null)
                {
                    // The locked-count pill belongs to the preceding row and has no Figma track.
                    Bind(owner[4], row.Rect, opacityOnly: true);
                    continue;
                }
                owner = notes[(int)row.Style];
                Bind(owner[0], row.Rect);
                Bind(owner[1], row.Avatar);
                Bind(owner[2], row.Bubble);
                // The Figma fill and border have identical tracks. RoundedBox renders both.
                Bind(owner[3], row.Surface);
                Bind(owner[4], row.Text.rectTransform);
                Bind(owner[5], row.Tail);

                var typing = Ui.Rect("Typing", row.Bubble, row.Surface.anchoredPosition.x,
                    row.Height * 2f / 3f - 40f, 150f, 80f);
                temporary.Add(typing.gameObject);
                Ui.Box("Typing Pill", typing, 0f, 0f, 150f, 80f, row.BubbleFill, 40f, 4f);
                Bind(owner[6], typing);
                for (int i = 0; i < 3; i++)
                {
                    var dot = Ui.Box("Ellipse", typing, 38f + 30f * i, 32f, 16f, 16f, Palette.Ink, 8f);
                    Bind(owner[7 + i], dot.rectTransform);
                }
            }
        }

        public void Pose(float time)
        {
            foreach (var binding in bindings) binding.Pose(time);
        }

        public void Restore()
        {
            foreach (var binding in bindings) binding.Restore();
            foreach (var obj in temporary)
            {
                if (obj == null) continue;
                obj.SetActive(false);
                UnityEngine.Object.Destroy(obj);
            }
        }
    }
}
