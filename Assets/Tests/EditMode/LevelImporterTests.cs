using System.IO;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.EditorTools.Content;
using NUnit.Framework;
using UnityEngine;

namespace DramaPuzzle.Tests
{
    public class LevelImporterTests
    {
        static readonly string Repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        static readonly string ArtRoot = Path.Combine(Repo, "Levels/Art-20261130T071838Z-1-001/Art");
        static string LevelJson(string f) => Path.Combine(Repo, "Levels/level_json", f);
        static string EditorJson(string f) => Path.Combine(Repo, "Levels/editor_json", f);

        // Thư mục tạm ngoài Assets để không kích hoạt import texture trong test.
        string dest;

        [SetUp] public void SetUp() { dest = Path.Combine(Path.GetTempPath(), "dp_import_test_" + System.Guid.NewGuid().ToString("N")); }
        [TearDown] public void TearDown() { if (Directory.Exists(dest)) Directory.Delete(dest, true); }

        [Test]
        public void Import_L001_CopiesEverything()
        {
            var r = LevelImporter.Import(LevelJson("L001_v1.1.level.json"), Path.Combine(ArtRoot, "L001"), EditorJson("L001_v1.1.editor.json"), dest, refresh: false);
            Assert.AreEqual("L001", r.LevelId);
            var root = Path.Combine(dest, "L001");
            Assert.IsTrue(File.Exists(Path.Combine(root, "level.json")));
            Assert.IsTrue(File.Exists(Path.Combine(root, "Background/BG01.png")));
            Assert.IsTrue(File.Exists(Path.Combine(root, "Characters/F01/F01_R02.png")));
            Assert.IsTrue(File.Exists(Path.Combine(root, "Ending Image/ENDING01.png")));
            Assert.AreEqual(Difficulty.Normal, r.Difficulty);
            Assert.AreEqual("Normal", File.ReadAllText(Path.Combine(root, "difficulty.txt")).Trim());
        }

        [Test]
        public void Import_KeepsExistingLayout()
        {
            var root = Path.Combine(dest, "L001");
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "L001.layout.json"), "KEEP");
            LevelImporter.Import(LevelJson("L001_v1.1.level.json"), Path.Combine(ArtRoot, "L001"), null, dest, refresh: false);
            Assert.AreEqual("KEEP", File.ReadAllText(Path.Combine(root, "L001.layout.json")));
        }

        [Test]
        public void Import_ExtensionlessPng()
        {
            var art = Path.Combine(dest, "_src");
            Directory.CreateDirectory(Path.Combine(art, "Background"));
            File.Copy(Path.Combine(ArtRoot, "L001/Background/BG01.png"), Path.Combine(art, "Background/BG01"));
            Directory.CreateDirectory(Path.Combine(art, "Characters/M01"));
            File.WriteAllText(Path.Combine(art, "Characters/M01/notes.txt"), "not an image");
            LevelImporter.Import(LevelJson("L001_v1.1.level.json"), art, null, Path.Combine(dest, "out"), refresh: false);
            Assert.IsTrue(File.Exists(Path.Combine(dest, "out/L001/Background/BG01.png")));
            Assert.IsFalse(File.Exists(Path.Combine(dest, "out/L001/Characters/M01/notes.txt")));
        }

        [Test]
        public void Import_NoEditorJson_DifficultyUnknown()
        {
            var r = LevelImporter.Import(LevelJson("L002_v1.0.level.json"), Path.Combine(ArtRoot, "L002"), null, dest, refresh: false);
            Assert.IsNull(r.Difficulty);
            Assert.IsTrue(File.Exists(Path.Combine(dest, "L002/Ending Image/ENDING02.png")));
        }
    }
}
