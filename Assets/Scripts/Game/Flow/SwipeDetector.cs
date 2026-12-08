using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>Vuốt dọc trên một màn: +1 = vuốt lên (ngón đi lên), −1 = vuốt xuống. Ngưỡng 6% chiều cao màn (px màn hình).</summary>
    public sealed class SwipeDetector : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public event Action<int> Swiped;
        Vector2 start;
        bool vertical;

        public void OnBeginDrag(PointerEventData e)
        {
            start = e.pressPosition;
            vertical = Mathf.Abs(e.delta.y) > Mathf.Abs(e.delta.x) * 0.8f;
        }

        public void OnDrag(PointerEventData e) { }

        public void OnEndDrag(PointerEventData e)
        {
            var d = e.position - start;
            if (!vertical && Mathf.Abs(d.y) < Mathf.Abs(d.x)) return;
            if (Mathf.Abs(d.y) < Screen.height * 0.06f) return;
            Swiped?.Invoke(d.y > 0f ? 1 : -1);
        }
    }
}
