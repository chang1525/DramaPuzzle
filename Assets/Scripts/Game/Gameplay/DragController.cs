using System;
using DramaPuzzle.Game.Board;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// Kéo thả từ khay bằng Input System (chuột/touch qua Pointer). Ngưỡng 12 px (GDD §8.3);
    /// vuốt bắt đầu trên khay với |dx| &gt; 1.25·|dy| là cuộn khay, không kéo.
    /// </summary>
    public sealed class DragController : MonoBehaviour
    {
        public float startThresholdPx = 12f;   // px tham chiếu 1080×2340
        public float scrollBias = 1.25f;
        public float liftScale = 1.08f;

        public TrayView tray;
        public RectTransform dragLayer;
        public Camera uiCamera;
        public ActorVisualSettings actorSettings;

        /// <summary>Gameplay cho phép kéo không (khoá khi Main Reveal / popup).</summary>
        public Func<bool> CanInteract = () => true;
        /// <summary>Tutorial: chỉ cho kéo nhân vật được chỉ định.</summary>
        public Func<string, bool> CanDragActor = _ => true;
        /// <summary>Thả: (actorId, ghost, vị trí màn hình của tâm ghost).</summary>
        public Action<string, ActorView, Vector2> Dropped;
        /// <summary>Bắt đầu kéo một nhân vật (để hiện slot gợi ý) / kết thúc (thả hoặc huỷ).</summary>
        public Action DragBegan, DragEnded;
        /// <summary>Ngón tay vừa chạm vào một thẻ nhân vật (trước ngưỡng 12 px): dùng để kêu tiếng nhấc ngay.</summary>
        public Action CardPressed;

        enum Mode { None, Pending, Scrolling, Dragging }
        Mode mode;
        TrayView.Card card;
        Vector2 pressPos, lastPos, grabOffset;
        ActorView ghost;
        Canvas canvas;

        public bool IsDragging => mode == Mode.Dragging;

        float PxScale => canvas != null ? canvas.scaleFactor * dragLayer.lossyScale.x / canvas.transform.lossyScale.x : 1f;

        void Awake() => canvas = GetComponentInParent<Canvas>();

        void Update()
        {
            var p = Pointer.current;
            if (p == null) return;
            var pos = p.position.ReadValue();

            if (p.press.wasPressedThisFrame) Begin(pos);
            else if (p.press.isPressed && mode != Mode.None) Move(pos);
            if (p.press.wasReleasedThisFrame && mode != Mode.None) End(pos);

            if (mode != Mode.None && !CanInteract()) Cancel();
        }

        void Begin(Vector2 pos)
        {
            mode = Mode.None;
            if (!CanInteract() || tray == null || !tray.Contains(pos, uiCamera)) return;
            card = tray.CardAt(pos, uiCamera);
            if (card != null && !CanDragActor(card.ActorId)) { card = null; return; }
            pressPos = lastPos = pos;
            mode = Mode.Pending;
            if (card != null) CardPressed?.Invoke();
        }

        void Move(Vector2 pos)
        {
            var delta = pos - pressPos;
            float threshold = startThresholdPx * PxScale;
            if (mode == Mode.Pending && delta.magnitude >= threshold)
            {
                // khay không cuộn được (ít thẻ) thì mọi cú kéo trên thẻ đều là kéo nhân vật, tránh "lúc được lúc không"
                bool swipe = tray.CanScroll && Mathf.Abs(delta.x) > scrollBias * Mathf.Abs(delta.y);
                if (swipe || card == null) mode = Mode.Scrolling;
                else StartDrag(pos);
            }
            if (mode == Mode.Scrolling)
                tray.ScrollBy((pos.x - lastPos.x) / PxScale);
            else if (mode == Mode.Dragging && ghost != null)
                ghost.transform.position = ScreenToWorld(pos) + (Vector3)grabOffset;
            lastPos = pos;
        }

        void StartDrag(Vector2 pos)
        {
            mode = Mode.Dragging;
            var src = card.Actor;
            ghost = ActorView.Create(dragLayer, actorSettings, src.Package);
            ghost.Setup(card.ActorId, src.Sprite, src.DisplayName, src.Scale);
            ghost.transform.position = src.Rect.TransformPoint(src.Rect.rect.center);
            ghost.transform.localScale = Vector3.one * liftScale;
            grabOffset = ghost.transform.position - ScreenToWorld(pos);
            src.gameObject.SetActive(false);
            DragBegan?.Invoke();
        }

        void End(Vector2 pos)
        {
            if (mode == Mode.Dragging && ghost != null)
            {
                var g = ghost; var id = card.ActorId;
                ghost = null; mode = Mode.None; card = null;
                DragEnded?.Invoke();
                Dropped?.Invoke(id, g, RectTransformUtility.WorldToScreenPoint(uiCamera, g.transform.position));
                return;
            }
            mode = Mode.None; card = null;
        }

        /// <summary>Huỷ kéo an toàn (popup bật / khoá input): trả nhân vật về khay, không tính lượt.</summary>
        public void Cancel()
        {
            if (ghost != null) { Destroy(ghost.gameObject); DragEnded?.Invoke(); }
            if (card != null && card.Actor != null) card.Actor.gameObject.SetActive(true);
            ghost = null; card = null; mode = Mode.None;
        }

        Vector3 ScreenToWorld(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToWorldPointInRectangle(dragLayer, screen, uiCamera, out var w);
            return w;
        }
    }
}
