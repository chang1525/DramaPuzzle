#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace DramaPuzzle.Game.Dev
{
    /// <summary>
    /// Chuột ảo của Input System để kiểm thử tự động: gửi sự kiện nhấn/kéo/thả vào hàng đợi input
    /// (đi qua Pointer.current và InputSystemUIInputModule y như chuột thật, không gọi onClick.Invoke).
    /// Toạ độ truyền vào theo khung Figma 1080×2340 (gốc trên-trái).
    /// </summary>
    public sealed class VirtualMouseDriver : MonoBehaviour
    {
        public RectTransform designFrame;
        public Camera uiCamera;
        public bool Busy { get; private set; }
        Mouse mouse;

        void OnEnable()
        {
            mouse = InputSystem.AddDevice<Mouse>("DevVirtualMouse");
        }

        void OnDisable()
        {
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            mouse = null;
        }

        public Vector2 ToScreen(Vector2 figma)
        {
            var r = designFrame.rect;
            var local = new Vector3(r.xMin + figma.x, r.yMax - figma.y, 0f);
            return RectTransformUtility.WorldToScreenPoint(uiCamera, designFrame.TransformPoint(local));
        }

        void Send(Vector2 screen, bool down)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen, buttons = (ushort)(down ? 1 : 0) });
        }

        public void Drag(Vector2 fromFigma, Vector2 toFigma, int steps = 16, float hold = 0.05f)
        {
            if (!Busy) StartCoroutine(DragRoutine(fromFigma, toFigma, steps, hold));
        }

        public void Click(Vector2 figma)
        {
            if (!Busy) StartCoroutine(DragRoutine(figma, figma, 0, 0.05f));
        }

        IEnumerator DragRoutine(Vector2 a, Vector2 b, int steps, float hold)
        {
            Busy = true;
            mouse.MakeCurrent();
            var sa = ToScreen(a); var sb = ToScreen(b);
            Send(sa, false); yield return null; yield return null;
            Send(sa, true); yield return null; yield return null;
            yield return new WaitForSecondsRealtime(hold);
            if (steps > 0 && (sb - sa).sqrMagnitude > 400f)
            {
                // nhích ~13px đúng ngưỡng kéo (12px) trước, để điểm bắt đầu kéo sát điểm nhấn như chuột thật
                Send(sa + (sb - sa).normalized * 13f, true); yield return null; yield return null;
            }
            for (int i = 1; i <= steps; i++)
            {
                Send(Vector2.Lerp(sa, sb, i / (float)steps), true);
                yield return null;
            }
            Send(sb, true); yield return null;
            Send(sb, false); yield return null; yield return null;
            Busy = false;
        }
    }
}
#endif
