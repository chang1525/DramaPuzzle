using System.Collections.Generic;
using System.IO;
using DramaPuzzle.Core.Json;
using DramaPuzzle.Core.Levels;
using UnityEditor;

namespace DramaPuzzle.EditorTools.Content
{
    public sealed class ImportReport
    {
        public string LevelId;
        public Difficulty? Difficulty;
        public readonly List<string> Copied = new List<string>();
        public readonly List<LevelIssue> Issues = new List<LevelIssue>();
    }

    /// <summary>
    /// Chép level.json + folder art của một level (cấu trúc Drive: Background/, Characters/&lt;ID&gt;/, Ending Image/)
    /// vào Assets/Content/Levels/&lt;ID&gt;/. Không bao giờ đụng tới &lt;ID&gt;.layout.json đã có.
    /// </summary>
    public static class LevelImporter
    {
        static readonly byte[] PngHeader = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        public static ImportReport Import(string levelJsonPath, string artLevelFolder, string editorJsonPath,
            string destRoot = ContentPaths.LevelsRoot, bool refresh = true)
        {
            var report = new ImportReport();
            var json = File.ReadAllText(levelJsonPath);
            var parsed = LevelParser.Parse(json);
            report.Issues.AddRange(parsed.Issues);
            report.LevelId = parsed.Level?.Id ?? ReadLevelIdLoose(json);
            if (string.IsNullOrEmpty(report.LevelId))
            {
                report.Issues.Add(LevelIssue.Error("FIELD_MISSING", "level.id", "Không đọc được level.id, không biết chép vào đâu"));
                return report;
            }

            var dest = ContentPaths.LevelFolder(report.LevelId, destRoot);
            Directory.CreateDirectory(dest);
            CopyFile(levelJsonPath, Path.Combine(dest, "level.json"), report);

            if (Directory.Exists(artLevelFolder))
            {
                var bgDst = Path.Combine(dest, ContentPaths.BackgroundDir);
                CopyImages(Path.Combine(artLevelFolder, ContentPaths.BackgroundDir), bgDst, report);
                RenameSingleBackground(bgDst, parsed.Level?.BackgroundAssetId, report);
                CopyImages(Path.Combine(artLevelFolder, ContentPaths.EndingDir), Path.Combine(dest, ContentPaths.EndingDir), report);
                var chars = Path.Combine(artLevelFolder, ContentPaths.CharactersDir);
                if (Directory.Exists(chars))
                    foreach (var actorDir in Directory.GetDirectories(chars))
                        CopyImages(actorDir, Path.Combine(dest, ContentPaths.CharactersDir, Path.GetFileName(actorDir)), report);
            }
            else report.Issues.Add(LevelIssue.Error("ART_FOLDER_MISSING", artLevelFolder ?? "", "Không thấy folder art của level"));

            if (!string.IsNullOrEmpty(editorJsonPath) && File.Exists(editorJsonPath))
            {
                var label = JsonReader.Parse(File.ReadAllText(editorJsonPath)).Get("level")?.Get("difficultyTarget")?.AsString;
                if (DifficultyMapper.TryFromTool(label, out var d))
                {
                    report.Difficulty = d;
                    File.WriteAllText(Path.Combine(dest, ContentPaths.DifficultyFile), d.ToString());
                }
                else report.Issues.Add(LevelIssue.Warning("DIFFICULTY_UNKNOWN", "editor.level.difficultyTarget", $"Nhãn độ khó '{label}' không map được"));
            }

            if (refresh) AssetDatabase.Refresh();
            return report;
        }

        /// <summary>
        /// Drive đặt tên file nền tuỳ ý (uuid, L005.png…) trong khi level.json ghi BG01. Folder chỉ có MỘT ảnh
        /// → đổi tên bản chép thành assetId để validator/AssetResolver tìm được; dữ liệu gốc không đổi.
        /// </summary>
        static void RenameSingleBackground(string bgDir, string assetId, ImportReport report)
        {
            if (string.IsNullOrEmpty(assetId) || !Directory.Exists(bgDir)) return;
            var files = Directory.GetFiles(bgDir, "*.png");
            if (files.Length != 1) return;
            var name = Path.GetFileNameWithoutExtension(files[0]);
            if (string.Equals(name, assetId, System.StringComparison.OrdinalIgnoreCase)) return;
            var target = Path.Combine(bgDir, assetId + ".png");
            File.Move(files[0], target);
            report.Copied.Remove(files[0]);
            report.Copied.Add(target);
            report.Issues.Add(LevelIssue.Warning("BG_RENAMED", "scene.backgroundAssetId", $"Nền '{name}.png' đổi tên thành '{assetId}.png' (folder chỉ có 1 ảnh)"));
        }

        static string ReadLevelIdLoose(string json)
        {
            try { return JsonReader.Parse(json).Get("level")?.Get("id")?.AsString; }
            catch (JsonFormatException) { return null; }
        }

        static void CopyImages(string srcDir, string dstDir, ImportReport report)
        {
            if (!Directory.Exists(srcDir)) return;
            foreach (var file in Directory.GetFiles(srcDir))
            {
                if (!IsPng(file)) continue;
                var name = Path.GetFileName(file);
                if (!name.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                    name = Path.GetFileNameWithoutExtension(name) + ".png";
                Directory.CreateDirectory(dstDir);
                CopyFile(file, Path.Combine(dstDir, name), report);
            }
        }

        static void CopyFile(string src, string dst, ImportReport report)
        {
            File.Copy(src, dst, true);
            report.Copied.Add(dst);
        }

        static bool IsPng(string path)
        {
            using (var fs = File.OpenRead(path))
            {
                if (fs.Length < PngHeader.Length) return false;
                for (int i = 0; i < PngHeader.Length; i++)
                    if (fs.ReadByte() != PngHeader[i]) return false;
                return true;
            }
        }
    }
}
