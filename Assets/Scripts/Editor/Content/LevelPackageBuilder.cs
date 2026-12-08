using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Game.Content;
using UnityEditor;
using UnityEngine;

namespace DramaPuzzle.EditorTools.Content
{
    public sealed class BuildResult
    {
        public LevelPackage Package;
        public LevelDefinition Level;
        public LevelLayout Layout;
        public readonly List<LevelIssue> Issues = new List<LevelIssue>();
        public bool HasErrors => Issues.Any(i => i.Severity == IssueSeverity.Error);
    }

    /// <summary>Đọc folder level trong project → kiểm tra → tạo/cập nhật &lt;ID&gt;.package.asset.</summary>
    public static class LevelPackageBuilder
    {
        public static BuildResult Build(string levelId, string root = ContentPaths.LevelsRoot)
        {
            var result = new BuildResult();
            var folder = ContentPaths.LevelFolder(levelId, root);
            var jsonPath = ContentPaths.LevelJson(levelId, root);
            if (!File.Exists(jsonPath))
            {
                result.Issues.Add(LevelIssue.Error("LEVEL_JSON_MISSING", jsonPath, "Chưa có level.json, hãy Import trước"));
                return result;
            }

            var parsed = LevelParser.Parse(File.ReadAllText(jsonPath));
            result.Issues.AddRange(parsed.Issues);
            if (parsed.Level == null) return result;
            result.Level = parsed.Level;

            var lookup = new FolderAssetLookup(folder);
            result.Issues.AddRange(LevelValidator.Validate(parsed.Level, lookup));

            var layoutPath = ContentPaths.LayoutJson(levelId, root);
            if (File.Exists(layoutPath))
            {
                result.Layout = LayoutSerializer.FromJson(File.ReadAllText(layoutPath));
                result.Issues.AddRange(LayoutApplier.Check(parsed.Level, result.Layout));
            }

            AssetDatabase.Refresh();
            var packagePath = ContentPaths.PackageAsset(levelId, root);
            var pkg = AssetDatabase.LoadAssetAtPath<LevelPackage>(packagePath);
            bool isNew = pkg == null;
            if (isNew) pkg = ScriptableObject.CreateInstance<LevelPackage>();

            pkg.levelId = levelId;
            pkg.levelJson = AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath);
            pkg.layoutJson = File.Exists(layoutPath) ? AssetDatabase.LoadAssetAtPath<TextAsset>(layoutPath) : null;

            var diffPath = Path.Combine(folder, ContentPaths.DifficultyFile);
            pkg.difficultyKnown = File.Exists(diffPath) && Enum.TryParse(File.ReadAllText(diffPath).Trim(), out pkg.difficulty);
            if (!pkg.difficultyKnown)
                result.Issues.Add(LevelIssue.Warning("DIFFICULTY_UNKNOWN", "difficulty", "Chưa có độ khó (import kèm editor.json); tạm coi Normal"));

            pkg.background = LoadSprite(lookup.FindPng(ContentPaths.BackgroundDir, parsed.Level.BackgroundAssetId));
            pkg.ending = LoadSprite(ResolveEnding(lookup, parsed.Level, result.Layout, result.Issues));

            pkg.sprites.Clear();
            var charsDir = Path.Combine(folder, ContentPaths.CharactersDir);
            foreach (var actor in parsed.Level.Actors)
            {
                var dir = Path.Combine(charsDir, actor.Id);
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir, "*.png").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    var sprite = LoadSprite(file);
                    if (sprite != null)
                        pkg.sprites.Add(new ActorSprite
                        {
                            actorId = actor.Id,
                            assetId = Path.GetFileNameWithoutExtension(file),
                            sprite = sprite,
                            nameplate = ReadNameplate(file)
                        });
                }
            }

            if (isNew) AssetDatabase.CreateAsset(pkg, packagePath);
            EditorUtility.SetDirty(pkg);
            AssetDatabase.SaveAssets();
            result.Package = pkg;
            return result;
        }

        /// <summary>Luật ending (user chốt 30/11/2026): ảnh trong folder Ending Image của level là ending, không cần đúng tên.</summary>
        static string ResolveEnding(FolderAssetLookup lookup, LevelDefinition level, LevelLayout layout, List<LevelIssue> issues)
        {
            var files = lookup.EndingFiles();
            if (layout?.EndingFile != null)
            {
                var chosen = files.FirstOrDefault(f => string.Equals(Path.GetFileName(f), layout.EndingFile, StringComparison.OrdinalIgnoreCase));
                if (chosen != null) return chosen;
                issues.Add(LevelIssue.Warning("LAYOUT_ENDING_MISSING", "layout.endingFile", $"Không còn ảnh '{layout.EndingFile}' trong Ending Image"));
            }
            if (files.Length == 1) return files[0];
            return lookup.FindPng(ContentPaths.EndingDir, level.EndingImageAssetId); // null nếu 0 hoặc mơ hồ
        }

        static Sprite LoadSprite(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAssetAtPath<Sprite>(path.Replace('\\', '/'));
        }

        // Đọc phần nền trắng liền mạch của ô tên ở đáy PNG, trước khi Unity nén texture.
        public static Rect ReadNameplate(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path))) return default;
                int width = texture.width, height = texture.height;
                var pixels = texture.GetPixels32();
                int bottom = -1, top = -1, left = 0, widest = 0;
                for (int row = 0; row < Mathf.Min(height / 3, 90); row++)
                {
                    var (start, length) = LongestWhiteRun(pixels, row * width, width);
                    if (length < 35)
                    {
                        if (bottom >= 0) break;
                        continue;
                    }
                    if (bottom < 0) bottom = row;
                    top = row;
                    if (length > widest) { widest = length; left = start; }
                }

                return top - bottom >= 12
                    ? new Rect((float)left / width, (float)bottom / height, (float)widest / width, (float)(top - bottom + 1) / height)
                    : default;
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        static (int start, int length) LongestWhiteRun(Color32[] pixels, int rowStart, int width)
        {
            int start = -1, bestStart = 0, bestLength = 0;
            for (int x = 0; x <= width; x++)
            {
                Color32 pixel = x < width ? pixels[rowStart + x] : default;
                if (pixel.a >= 230 && pixel.r >= 247 && pixel.g >= 247 && pixel.b >= 247)
                {
                    if (start < 0) start = x;
                    continue;
                }
                if (start < 0) continue;
                if (x - start > bestLength) { bestStart = start; bestLength = x - start; }
                start = -1;
            }
            return (bestStart, bestLength);
        }

        public static void AddOrUpdateCatalog(LevelPackage package, bool playable)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(ContentPaths.CatalogAsset);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<LevelCatalog>();
                AssetDatabase.CreateAsset(catalog, ContentPaths.CatalogAsset);
            }
            var entry = catalog.entries.FirstOrDefault(e => e.levelId == package.levelId);
            if (entry == null) catalog.entries.Add(entry = new CatalogEntry { levelId = package.levelId });
            entry.package = package;
            entry.playable = playable;
            catalog.entries.Sort((a, b) => string.CompareOrdinal(a.levelId, b.levelId));
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }
    }
}
