using DramaPuzzle.Game.Board;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DramaPuzzle.EditorTools.Workbench
{
    /// <summary>Mở (hoặc tạo) scene Assets/Scenes/LevelWorkbench.unity có Canvas 1080×2340 và Board 1080×1610 ở đỉnh màn.</summary>
    public static class WorkbenchSceneController
    {
        public const string ScenePath = "Assets/Scenes/LevelWorkbench.unity";

        public static BoardView EnsureScene()
        {
            var active = SceneManager.GetActiveScene();
            if (active.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;
                if (System.IO.File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
                else CreateScene();
            }
            var board = Object.FindFirstObjectByType<BoardView>();
            if (board == null) board = CreateBoard();
            return board;
        }

        /// <summary>
        /// Mở scene TRƯỚC rồi mới build package: mở scene mới làm Unity dỡ asset khỏi bộ nhớ,
        /// nên package build trước đó sẽ trỏ tới sprite đã bị dỡ (hiện trống).
        /// </summary>
        public static DramaPuzzle.EditorTools.Content.BuildResult ShowLevel(string levelId, DramaPuzzle.Core.Levels.LevelLayout layoutOverride = null)
        {
            var board = EnsureScene();
            if (board == null) return null;
            var result = DramaPuzzle.EditorTools.Content.LevelPackageBuilder.Build(levelId);
            if (result.Level == null) { board.Clear(); return result; }
            board.Show(result.Level, layoutOverride ?? result.Layout, result.Package, null, showMovablesAtSlots: true);
            var pt = board.GetComponent<WorkbenchPlayTest>();
            if (pt != null) pt.package = result.Package;
            EditorSceneManager.MarkSceneDirty(board.gameObject.scene);
            FocusSceneView(board);
            return result;
        }

        /// <summary>Scene view 2D, nhìn trọn board, ẩn icon chữ "T" của TextMeshPro che nhân vật.</summary>
        static void FocusSceneView(BoardView board)
        {
            GizmoUtility.SetIconEnabled(typeof(TMPro.TextMeshProUGUI), false);
            var sv = SceneView.lastActiveSceneView;
            if (sv == null) return;
            sv.in2DMode = true;
            sv.drawGizmos = false; // ẩn icon/khung xanh che nhân vật; nhãn toạ độ khi kéo vẫn hiện
            var corners = new Vector3[4];
            board.Rect.GetWorldCorners(corners);
            var b = new Bounds(corners[0], Vector3.zero);
            foreach (var c in corners) b.Encapsulate(c);
            sv.Frame(b, false);
            sv.Repaint();
        }

        static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0xFF, 0xF7, 0xED, 0xFF);
            CreateBoard();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static BoardView CreateBoard()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            // Screen Space - Camera để ảnh chụp từ camera có UI (so pixel với Figma).
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 10f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 2340);
            scaler.matchWidthOrHeight = 0f;

            var boardGo = new GameObject("Board", typeof(RectTransform));
            boardGo.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)boardGo.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1080, 1610);
            var board = boardGo.AddComponent<BoardView>();

            var playTest = boardGo.AddComponent<WorkbenchPlayTest>();
            playTest.board = board;
            EditorSceneManager.MarkSceneDirty(boardGo.scene);
            return board;
        }
    }
}
