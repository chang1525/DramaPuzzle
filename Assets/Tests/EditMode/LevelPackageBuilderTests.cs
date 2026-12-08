using System.IO;
using System.Linq;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.EditorTools.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DramaPuzzle.Tests
{
    public class LevelPackageBuilderTests
    {
        static readonly string Repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        [OneTimeSetUp]
        public void ImportRealLevels()
        {
            var art = Path.Combine(Repo, "Levels/Art-20261130T071838Z-1-001/Art");
            LevelImporter.Import(Path.Combine(Repo, "Levels/level_json/L001_v1.1.level.json"), Path.Combine(art, "L001"), Path.Combine(Repo, "Levels/editor_json/L001_v1.1.editor.json"));
            LevelImporter.Import(Path.Combine(Repo, "Levels/level_json/L002_v1.0.level.json"), Path.Combine(art, "L002"), Path.Combine(Repo, "Levels/editor_json/L002_v1.0.editor.json"));
        }

        [Test]
        public void Build_L001_ResolvesSpritesPerLevel()
        {
            var r = LevelPackageBuilder.Build("L001");
            Assert.IsNotNull(r.Package, string.Join("\n", r.Issues));
            var s = r.Package.GetSprite("M01", "M01_TRAY");
            Assert.IsNotNull(s);
            StringAssert.Contains("/L001/", AssetDatabase.GetAssetPath(s));
            Assert.IsNotNull(r.Package.background);
            Assert.IsNotNull(r.Package.levelJson);
            Assert.AreEqual(Difficulty.Normal, r.Package.difficulty);
            Assert.IsTrue(r.Package.difficultyKnown);
            Assert.IsNull(r.Package.GetSprite("M01", "NOPE"));
        }

        [Test]
        public void Build_SameAssetIdDifferentLevels_NotMixed()
        {
            var a = LevelPackageBuilder.Build("L001").Package.GetSprite("M01", "M01_TRAY");
            var b = LevelPackageBuilder.Build("L002").Package.GetSprite("M01", "M01_TRAY");
            Assert.AreNotEqual(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b));
            StringAssert.Contains("/L002/", AssetDatabase.GetAssetPath(b));
        }

        [Test]
        public void Build_L002_EndingByFolder()
        {
            var r = LevelPackageBuilder.Build("L002");
            Assert.IsFalse(r.Issues.Any(i => i.Severity == IssueSeverity.Error), string.Join("\n", r.Issues));
            StringAssert.EndsWith("ENDING02.png", AssetDatabase.GetAssetPath(r.Package.ending));
            Assert.IsTrue(r.Issues.Any(i => i.Code == "REVEAL_NOT_ALL_MOVABLES"));
        }

        [Test]
        public void Catalog_OrderedAndPlayableFlag()
        {
            var p2 = LevelPackageBuilder.Build("L002").Package;
            var p1 = LevelPackageBuilder.Build("L001").Package;
            LevelPackageBuilder.AddOrUpdateCatalog(p2, true);
            LevelPackageBuilder.AddOrUpdateCatalog(p1, true);
            var cat = AssetDatabase.LoadAssetAtPath<DramaPuzzle.Game.Content.LevelCatalog>(ContentPaths.CatalogAsset);
            var ids = cat.entries.Select(e => e.levelId).ToList();
            Assert.Less(ids.IndexOf("L001"), ids.IndexOf("L002"));
            Assert.AreEqual(1, ids.Count(i => i == "L001"));
            Assert.IsTrue(cat.entries.First(e => e.levelId == "L001").playable);
            Assert.AreSame(p1, cat.entries.First(e => e.levelId == "L001").package);
        }
    }
}
