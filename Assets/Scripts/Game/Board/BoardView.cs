using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Game.Content;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Board
{
    /// <summary>
    /// Board 1080×1610: BG phủ kín + nhân vật đặt theo toạ độ board (layout đè lên level.json).
    /// Dùng chung cho game và Level Workbench.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] ActorVisualSettings visualSettings;
        [SerializeField] Image background;
        [SerializeField] RectTransform actorLayer;
        [SerializeField] string shownLevelId;
        readonly List<ActorView> actors = new List<ActorView>();
        LevelPackage shownPackage;

        /// <summary>Level đang hiện trên board (để tool không lưu nhầm layout sang level khác).</summary>
        public string ShownLevelId => shownLevelId;

        public RectTransform Rect => (RectTransform)transform;
        public RectTransform ActorLayer => actorLayer;
        public IEnumerable<ActorView> Actors => actors;
        public ActorView Find(string id) => actors.FirstOrDefault(a => a != null && a.ActorId == id);

        public void Show(LevelDefinition level, LevelLayout layout, LevelPackage package,
            IReadOnlyDictionary<string, string> names, bool showMovablesAtSlots)
        {
            EnsureLayers();
            background.sprite = package != null ? package.background : null;
            background.enabled = background.sprite != null;

            Clear();
            shownPackage = package;
            shownLevelId = level.Id;
            var size = Rect.rect.size;
            // Nhân vật thấp hơn (y lớn) vẽ sau để đứng trước.
            foreach (var actor in level.Actors.OrderBy(a => LayoutApplier.PositionOf(a, layout).Y))
            {
                if (actor.Type == ActorType.Movable && !showMovablesAtSlots) continue;
                var view = ActorView.Create(actorLayer, visualSettings, shownPackage);
                var name = names != null && names.TryGetValue(actor.Id, out var n) ? n : actor.Id;
                view.Setup(actor.Id, package != null ? package.GetSprite(actor.Id, actor.InitialAssetId) : null, name, LayoutApplier.ScaleOf(actor, layout));
                var (ax, ay) = BoardCoordinates.ToAnchored(LayoutApplier.PositionOf(actor, layout), size.x, size.y);
                view.Rect.anchoredPosition = new Vector2(ax, ay);
                actors.Add(view);
            }
        }

        /// <summary>Thêm một nhân vật lên board ở toạ độ board (vd Movable vừa đặt đúng) và xếp lại thứ tự vẽ theo y.</summary>
        public ActorView Place(ActorDef actor, BoardPoint at, float scale, Sprite sprite, string displayName)
        {
            EnsureLayers();
            var view = ActorView.Create(actorLayer, visualSettings, shownPackage);
            view.Setup(actor.Id, sprite, displayName, scale);
            var size = Rect.rect.size;
            var (ax, ay) = BoardCoordinates.ToAnchored(at, size.x, size.y);
            view.Rect.anchoredPosition = new Vector2(ax, ay);
            actors.Add(view);
            foreach (var a in actors.Where(a => a != null).OrderByDescending(a => a.Rect.anchoredPosition.y)) a.transform.SetAsLastSibling();
            return view;
        }

        // ---- Slot gợi ý (hình "?" của Figma Prop - Mystery): hiện ở mọi slot Movable còn trống khi đang kéo.
        CanvasGroup markerGroup;
        readonly Dictionary<string, GameObject> markers = new Dictionary<string, GameObject>();
        Coroutine markerFade;

        public void SetSlotMarkers(IEnumerable<(string id, BoardPoint at, float scale)> slots, Sprite sprite)
        {
            EnsureLayers();
            if (markerGroup == null)
            {
                var go = new GameObject("Slot Markers", typeof(RectTransform), typeof(CanvasGroup));
                go.transform.SetParent(transform, false);
                Stretch((RectTransform)go.transform);
                markerGroup = go.GetComponent<CanvasGroup>();
                markerGroup.alpha = 0f; markerGroup.blocksRaycasts = false; markerGroup.interactable = false;
            }
            foreach (var m in markers.Values) if (m != null) Destroy(m);
            markers.Clear();
            if (sprite == null) return;
            var size = Rect.rect.size;
            foreach (var (id, at, scale) in slots)
            {
                var go = new GameObject("Slot " + id, typeof(RectTransform));
                go.transform.SetParent(markerGroup.transform, false);
                var img = go.AddComponent<Image>();
                img.sprite = sprite; img.raycastTarget = false;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = sprite.rect.size * scale;
                var (ax, ay) = BoardCoordinates.ToAnchored(at, size.x, size.y);
                rt.anchoredPosition = new Vector2(ax, ay);
                markers[id] = go;
            }
        }

        /// <summary>Hiện/ẩn các slot gợi ý (mờ dần ngắn). Slot đã đặt thì xoá hẳn bằng RemoveSlotMarker.</summary>
        public void ShowSlotMarkers(bool show)
        {
            if (markerGroup == null) return;
            if (markerFade != null) StopCoroutine(markerFade);
            markerFade = StartCoroutine(FadeMarkers(show ? 1f : 0f, show ? 0.12f : 0.08f));
        }

        public void RemoveSlotMarker(string id)
        {
            if (markers.TryGetValue(id, out var go) && go != null) Destroy(go);
            markers.Remove(id);
        }

        System.Collections.IEnumerator FadeMarkers(float to, float seconds)
        {
            float from = markerGroup.alpha, t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                markerGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / seconds));
                yield return null;
            }
            markerGroup.alpha = to;
        }

        /// <summary>Điểm màn hình → toạ độ board 1080×1610.</summary>
        public BoardPoint ScreenToBoard(Vector2 screen, Camera cam)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, screen, cam, out var local);
            var r = Rect.rect;
            return BoardCoordinates.FromAnchored(local.x - r.center.x, local.y - r.center.y, r.width, r.height);
        }

        /// <summary>Toạ độ board → vị trí world (để bay ghost tới slot).</summary>
        public Vector3 BoardToWorld(BoardPoint p)
        {
            var r = Rect.rect;
            var (ax, ay) = BoardCoordinates.ToAnchored(p, r.width, r.height);
            return Rect.TransformPoint(new Vector3(ax + r.center.x, ay + r.center.y, 0));
        }

        public BoardPoint BoardPositionOf(ActorView view)
        {
            var size = Rect.rect.size;
            var p = view.Rect.anchoredPosition;
            return BoardCoordinates.FromAnchored(p.x, p.y, size.x, size.y);
        }

        public void Clear()
        {
            EnsureLayers();
            for (int i = actorLayer.childCount - 1; i >= 0; i--)
            {
                var child = actorLayer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            actors.Clear();
            shownLevelId = null;
        }

        void EnsureLayers()
        {
            if (background == null)
            {
                var bg = new GameObject("Background", typeof(RectTransform));
                bg.transform.SetParent(transform, false);
                Stretch((RectTransform)bg.transform);
                background = bg.AddComponent<Image>();
                background.raycastTarget = false;
            }
            if (actorLayer == null)
            {
                var layer = new GameObject("Actors", typeof(RectTransform));
                layer.transform.SetParent(transform, false);
                actorLayer = (RectTransform)layer.transform;
                Stretch(actorLayer);
            }
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }
    }
}
