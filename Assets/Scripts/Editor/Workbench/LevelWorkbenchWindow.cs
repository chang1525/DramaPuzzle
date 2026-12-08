using System.Collections.Generic;
using System.IO;
using System.Linq;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.EditorTools.Content;
using DramaPuzzle.Game.Board;
using DramaPuzzle.Game.Content;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DramaPuzzle.EditorTools.Workbench
{
    /// <summary>
    /// Quy trình dùng lặp lại cho mọi level: Import → Kiểm tra → Dựng board → kéo nhân vật (Move tool) → Lưu layout → Chơi thử.
    /// </summary>
    public sealed class LevelWorkbenchWindow : EditorWindow
    {
        static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        [SerializeField] string importLevelJson = "";
        [SerializeField] string importArtFolder = "";
        [SerializeField] string importEditorJson = "";
        [SerializeField] bool importPlayable;
        [SerializeField] string selectedLevel = "";
        Vector2 scroll;
        BuildResult last;
        LevelLayout layout;

        [MenuItem("Drama Puzzle/Level Workbench")]
        public static void Open() => GetWindow<LevelWorkbenchWindow>("Level Workbench");

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawImport();
            EditorGUILayout.Space(8);
            DrawLevelPicker();
            if (!string.IsNullOrEmpty(selectedLevel))
            {
                EditorGUILayout.Space(8);
                DrawBoardTools();
                EditorGUILayout.Space(8);
                DrawIssues();
            }
            EditorGUILayout.EndScrollView();
        }

        // ---------- 1. Import
        void DrawImport()
        {
            EditorGUILayout.LabelField("1. Import level", EditorStyles.boldLabel);
            importLevelJson = PathField("level.json", importLevelJson, false, "json");
            importArtFolder = PathField("Folder art level", importArtFolder, true, null);
            importEditorJson = PathField("editor.json (tuỳ chọn)", importEditorJson, false, "json");
            importPlayable = EditorGUILayout.Toggle("Chơi được ở bản này", importPlayable);
            using (new EditorGUI.DisabledScope(!File.Exists(importLevelJson) || !Directory.Exists(importArtFolder)))
                if (GUILayout.Button("Import"))
                {
                    var report = LevelImporter.Import(importLevelJson, importArtFolder, string.IsNullOrEmpty(importEditorJson) ? null : importEditorJson);
                    if (!string.IsNullOrEmpty(report.LevelId))
                    {
                        selectedLevel = report.LevelId;
                        Rebuild();
                        if (last?.Package != null) LevelPackageBuilder.AddOrUpdateCatalog(last.Package, importPlayable);
                    }
                    Debug.Log($"[Workbench] Import {report.LevelId}: {report.Copied.Count} file, {report.Issues.Count} vấn đề");
                }
        }

        static string PathField(string label, string value, bool folder, string ext)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                value = EditorGUILayout.TextField(label, value);
                if (GUILayout.Button("…", GUILayout.Width(28)))
                {
                    var start = string.IsNullOrEmpty(value) ? Path.Combine(RepoRoot, "Levels") : Path.GetDirectoryName(value);
                    var picked = folder ? EditorUtility.OpenFolderPanel(label, start, "") : EditorUtility.OpenFilePanel(label, start, ext);
                    if (!string.IsNullOrEmpty(picked)) value = picked;
                }
            }
            return value;
        }

        // ---------- 2. Chọn level
        void DrawLevelPicker()
        {
            EditorGUILayout.LabelField("2. Level trong project", EditorStyles.boldLabel);
            var ids = Directory.Exists(ContentPaths.LevelsRoot)
                ? Directory.GetDirectories(ContentPaths.LevelsRoot).Select(Path.GetFileName)
                    .Where(id => File.Exists(ContentPaths.LevelJson(id))).OrderBy(x => x).ToArray()
                : new string[0];
            if (ids.Length == 0) { EditorGUILayout.HelpBox("Chưa có level nào. Import ở mục 1.", MessageType.Info); return; }
            int idx = Mathf.Max(0, System.Array.IndexOf(ids, selectedLevel));
            int next = EditorGUILayout.Popup("Level", idx, ids);
            if (ids[next] != selectedLevel || last == null)
            {
                bool changed = ids[next] != selectedLevel;
                selectedLevel = ids[next];
                Rebuild();
                // Đổi level → board đổi theo, tránh lưu vị trí của level này vào level khác.
                if (changed && Object.FindFirstObjectByType<BoardView>() != null) EditorApplication.delayCall += () => BuildBoard();
            }
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(ContentPaths.CatalogAsset);
            var entry = catalog != null ? catalog.entries.FirstOrDefault(e => e.levelId == selectedLevel) : null;
            if (entry != null)
            {
                var playable = EditorGUILayout.Toggle("Chơi được ở bản này", entry.playable);
                if (playable != entry.playable) { entry.playable = playable; EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets(); }
            }
        }

        // ---------- 3. Board
        void DrawBoardTools()
        {
            EditorGUILayout.LabelField("3. Board", EditorStyles.boldLabel);
            if (last?.Level == null) { EditorGUILayout.HelpBox("Level lỗi dữ liệu, xem danh sách vấn đề.", MessageType.Error); return; }

            if (GUILayout.Button("Dựng board trong Scene")) BuildBoard();

            EditorGUI.BeginChangeCheck();
            var scale = EditorGUILayout.Slider("Tỉ lệ nhân vật (cả level)", layout.CharacterScale, 0.5f, 2f);
            if (EditorGUI.EndChangeCheck()) { layout.CharacterScale = scale; BuildBoard(keepPositions: true); }

            DrawEndingPicker();
            DrawReactionPreview();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Lưu layout")) SaveLayout();
                if (GUILayout.Button("Xoá layout (về level.json)")) ResetLayout();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Xuất level.json đã chỉnh")) ExportJson();
                if (GUILayout.Button("Chơi thử ▶")) PlayTest();
            }
            EditorGUILayout.HelpBox("Trong tab Scene: bấm giữ chuột trái lên nhân vật rồi kéo (hiện toạ độ board khi kéo). Ctrl+Z để hoàn tác. Xong bấm Lưu layout — chỉ nhân vật bị dời mới được ghi.", MessageType.None);
        }

        void DrawEndingPicker()
        {
            var lookup = new FolderAssetLookup(ContentPaths.LevelFolder(selectedLevel));
            var files = lookup.EndingFiles().Select(Path.GetFileName).ToArray();
            if (files.Length <= 1) return;
            var options = new[] { "(tự chọn)" }.Concat(files).ToArray();
            int cur = layout.EndingFile == null ? 0 : System.Array.IndexOf(options, layout.EndingFile);
            int next = EditorGUILayout.Popup("Ảnh ending", Mathf.Max(0, cur), options);
            if (next != Mathf.Max(0, cur)) layout.EndingFile = next == 0 ? null : options[next];
        }

        void DrawReactionPreview()
        {
            var view = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<ActorView>() : null;
            if (view == null || last?.Package == null) return;
            var assets = last.Package.sprites.Where(s => s.actorId == view.ActorId).ToList();
            EditorGUILayout.LabelField($"Xem thử sprite của {view.ActorId}");
            using (new EditorGUILayout.HorizontalScope())
                foreach (var a in assets)
                    if (GUILayout.Button(a.assetId)) view.SetSprite(a.sprite);
        }

        // ---------- 4. Vấn đề
        void DrawIssues()
        {
            EditorGUILayout.LabelField("4. Kiểm tra dữ liệu", EditorStyles.boldLabel);
            if (last == null) return;
            if (last.Issues.Count == 0) EditorGUILayout.HelpBox("Không có lỗi.", MessageType.Info);
            foreach (var i in last.Issues)
                EditorGUILayout.HelpBox($"{i.Code} — {i.Path}\n{i.Message}", i.Severity == IssueSeverity.Error ? MessageType.Error : MessageType.Warning);
            if (GUILayout.Button("Kiểm tra lại")) Rebuild();
        }

        // ---------- Hành động
        void Rebuild()
        {
            last = LevelPackageBuilder.Build(selectedLevel);
            layout = last.Layout ?? new LevelLayout { LevelId = selectedLevel };
            Repaint();
        }

        void BuildBoard(bool keepPositions = false)
        {
            if (last?.Level == null) return;
            var existing = Object.FindFirstObjectByType<BoardView>();
            LevelLayout shown = layout;
            if (keepPositions && existing != null && existing.Actors.Any())
            {
                Dictionary<string, BoardPoint> current = existing.Actors.ToDictionary(a => a.ActorId, existing.BoardPositionOf);
                shown = LayoutApplier.Capture(last.Level, layout, current);
            }
            var result = WorkbenchSceneController.ShowLevel(selectedLevel, shown);
            if (result != null) last = result;
            SceneView.lastActiveSceneView?.FrameSelected();
        }

        void SaveLayout()
        {
            var board = Object.FindFirstObjectByType<BoardView>();
            if (board == null || !board.Actors.Any()) { ShowNotification(new GUIContent("Chưa dựng board")); return; }
            if (board.ShownLevelId != selectedLevel)
            {
                EditorUtility.DisplayDialog("Không lưu", $"Board trong Scene đang hiện {board.ShownLevelId ?? "level khác"}, nhưng cửa sổ đang chọn {selectedLevel}. Bấm \"Dựng board trong Scene\" để hiện đúng level rồi xếp lại.", "OK");
                return;
            }
            var current = board.Actors.ToDictionary(a => a.ActorId, board.BoardPositionOf);
            layout = LayoutApplier.Capture(last.Level, layout, current);
            File.WriteAllText(ContentPaths.LayoutJson(selectedLevel), LayoutSerializer.ToJson(layout));
            AssetDatabase.Refresh();
            Rebuild();
            ShowNotification(new GUIContent($"Đã lưu: {layout.Positions.Count} nhân vật được dời"));
        }

        void ResetLayout()
        {
            var path = ContentPaths.LayoutJson(selectedLevel);
            if (File.Exists(path) && EditorUtility.DisplayDialog("Xoá layout", $"Xoá {path}? Vị trí sẽ về đúng level.json.", "Xoá", "Huỷ"))
            {
                AssetDatabase.DeleteAsset(path);
                Rebuild();
                BuildBoard();
            }
        }

        void ExportJson()
        {
            var outDir = Path.Combine(RepoRoot, "Levels/level_json_edited");
            Directory.CreateDirectory(outDir);
            var outPath = Path.Combine(outDir, $"{selectedLevel}.level.json");
            File.WriteAllText(outPath, LevelJsonExporter.WithLayoutPositions(File.ReadAllText(ContentPaths.LevelJson(selectedLevel)), layout));
            EditorUtility.RevealInFinder(outPath);
        }

        void PlayTest()
        {
            BuildBoard();
            var board = Object.FindFirstObjectByType<BoardView>();
            if (board == null) return;
            board.Clear();
            EditorSceneManager.SaveScene(board.gameObject.scene);
            EditorApplication.isPlaying = true;
        }
    }
}
