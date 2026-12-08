using DramaPuzzle.Game.Board;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DramaPuzzle.EditorTools.Workbench
{
    /// <summary>
    /// Trong scene Level Workbench: bấm giữ chuột trái lên nhân vật rồi kéo là di chuyển luôn
    /// (không cần chọn Move tool, không bị chọn nhầm Canvas). Ctrl+Z để hoàn tác.
    /// </summary>
    [InitializeOnLoad]
    static class WorkbenchSceneDrag
    {
        static ActorView dragging;
        static Vector2 grabOffset;
        static int undoGroup;
        static readonly int Hash = "DramaPuzzleWorkbenchDrag".GetHashCode();

        static WorkbenchSceneDrag() { SceneView.duringSceneGui += OnSceneGUI; }

        static void OnSceneGUI(SceneView view)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var board = Object.FindFirstObjectByType<BoardView>();
            if (board == null || board.gameObject.scene.path != WorkbenchSceneController.ScenePath || board.ActorLayer == null) return;

            var e = Event.current;
            int id = GUIUtility.GetControlID(Hash, FocusType.Passive);
            switch (e.GetTypeForControl(id))
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(id);
                    break;

                case EventType.MouseDown:
                    if (e.button != 0 || e.alt) break;
                    if (!TryLocalPoint(board, e.mousePosition, out var down)) break;
                    var hit = TopActorAt(board, down);
                    if (hit == null) break;
                    // Chọn + dời gộp thành MỘT bước Undo: Ctrl+Z một lần là nhân vật về chỗ cũ.
                    undoGroup = Undo.GetCurrentGroup();
                    Selection.activeGameObject = hit.gameObject;
                    Undo.RecordObject(hit.Rect, "Di chuyển nhân vật");
                    dragging = hit;
                    grabOffset = hit.Rect.anchoredPosition - down;
                    GUIUtility.hotControl = id;
                    e.Use();
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id || dragging == null) break;
                    if (TryLocalPoint(board, e.mousePosition, out var p))
                    {
                        var half = board.ActorLayer.rect.size * 0.5f;
                        var target = p + grabOffset;
                        target.x = Mathf.Clamp(target.x, -half.x, half.x);
                        target.y = Mathf.Clamp(target.y, -half.y, half.y);
                        Undo.RecordObject(dragging.Rect, "Di chuyển nhân vật");
                        dragging.Rect.anchoredPosition = target;
                    }
                    e.Use();
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    if (dragging != null)
                    {
                        Undo.CollapseUndoOperations(undoGroup);
                        EditorSceneManager.MarkSceneDirty(dragging.gameObject.scene);
                    }
                    dragging = null;
                    e.Use();
                    break;

                case EventType.Repaint:
                    var sel = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<ActorView>() : null;
                    if (sel != null)
                    {
                        var bp = board.BoardPositionOf(sel);
                        Handles.Label(sel.transform.position, $"{sel.ActorId}  ({bp.X:0}, {bp.Y:0})", EditorStyles.whiteBoldLabel);
                    }
                    break;
            }
        }

        /// <summary>Điểm chuột → toạ độ cục bộ của lớp nhân vật (cùng hệ với anchoredPosition).</summary>
        static bool TryLocalPoint(BoardView board, Vector2 mouse, out Vector2 local)
        {
            var layer = board.ActorLayer;
            var ray = HandleUtility.GUIPointToWorldRay(mouse);
            var plane = new Plane(layer.forward, layer.position);
            if (!plane.Raycast(ray, out var dist)) { local = default; return false; }
            local = layer.InverseTransformPoint(ray.GetPoint(dist));
            return true;
        }

        static ActorView TopActorAt(BoardView board, Vector2 local)
        {
            var layer = board.ActorLayer;
            for (int i = layer.childCount - 1; i >= 0; i--) // con sau vẽ trên cùng
            {
                var a = layer.GetChild(i).GetComponent<ActorView>();
                if (a == null) continue;
                var world = layer.TransformPoint(local);
                var inActor = (Vector2)a.Rect.InverseTransformPoint(world);
                if (a.Rect.rect.Contains(inActor)) return a;
            }
            return null;
        }
    }
}
