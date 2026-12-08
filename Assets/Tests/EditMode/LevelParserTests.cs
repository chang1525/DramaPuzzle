using System.Linq;
using DramaPuzzle.Core.Levels;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class LevelParserTests
    {
        [Test]
        public void Parse_L001_Full()
        {
            var r = LevelParser.Parse(TestFixtures.L001);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Issues.Select(i => i.Code + " " + i.Path)));
            Assert.AreEqual(0, r.Issues.Count);
            var lv = r.Level;
            Assert.AreEqual("L001", lv.Id);
            Assert.AreEqual(1, lv.Number);
            Assert.AreEqual(2, lv.Movables.Count());
            var m01 = lv.FindActor("M01");
            Assert.AreEqual(ActorType.Movable, m01.Type);
            Assert.AreEqual(NamePool.Male, m01.NamePool);
            Assert.AreEqual(290f, m01.Position.X);
            Assert.AreEqual(875f, m01.Position.Y);
            Assert.AreEqual("M01_TRAY", m01.InitialAssetId);
            var f01 = lv.FindActor("F01");
            Assert.AreEqual(ActorType.Fixed, f01.Type);
            Assert.AreEqual(2, f01.Reactions.Count);
            Assert.AreEqual(1, f01.Reactions[1].Index);
            Assert.AreEqual(0.7f, f01.Reactions[1].Steps[0].Duration, 1e-6);
            var cl01 = lv.Clues[0];
            Assert.AreEqual("CL01", cl01.Id);
            Assert.IsNull(cl01.ParentId);
            Assert.IsTrue(cl01.StartsActive);
            CollectionAssert.AreEqual(new[] { "M01" }, cl01.CompleteWhenPlaced);
            Assert.AreEqual("EXPOSE HER", lv.EndingCta);
            Assert.AreEqual("BG01", lv.BackgroundAssetId);
            Assert.IsNull(lv.FindActor("M99"));
        }

        [Test]
        public void Parse_L002_ReactionMultiStep()
        {
            var lv = LevelParser.Parse(TestFixtures.L002).Level;
            var f03 = lv.FindActor("F03");
            CollectionAssert.AreEqual(new[] { "F03_R01", "F03_R02" }, f03.Reactions[0].Steps.Select(s => s.AssetId));
            Assert.AreEqual("F03_R02", f03.Reactions[0].EndAssetId);
            CollectionAssert.AreEqual(new[] { "M04" }, lv.RevealWhenPlaced);
            Assert.AreEqual(4, lv.Movables.Count());
        }

        [Test]
        public void Parse_MissingCharacters_ReportsPath()
        {
            var r = LevelParser.Parse("{\"schemaVersion\":\"drama-level-runtime-2.3\",\"level\":{\"id\":\"L099\"},\"clues\":[]}");
            Assert.IsTrue(r.HasErrors);
            Assert.IsNull(r.Level);
            Assert.IsTrue(r.Issues.Any(i => i.Code == "FIELD_MISSING" && i.Path == "characters" && i.Severity == IssueSeverity.Error));
        }

        [Test]
        public void Parse_WrongType_ReportsPath()
        {
            var json = TestFixtures.L001.Replace("\"x\": 290", "\"x\": \"290\"");
            var r = LevelParser.Parse(json);
            Assert.IsTrue(r.Issues.Any(i => i.Code == "FIELD_TYPE" && i.Path == "characters[0].correctPosition.x"));
        }

        [Test]
        public void Parse_BrokenJson_ReportsJsonError()
        {
            var r = LevelParser.Parse("{ \"level\": ");
            Assert.IsTrue(r.HasErrors);
            Assert.AreEqual("JSON_SYNTAX", r.Issues[0].Code);
        }

        [Test]
        public void DifficultyMapper_MapsToolLabels()
        {
            Assert.IsTrue(DifficultyMapper.TryFromTool("EASY", out var d)); Assert.AreEqual(Difficulty.Normal, d);
            Assert.IsTrue(DifficultyMapper.TryFromTool("MEDIUM", out d)); Assert.AreEqual(Difficulty.Medium, d);
            Assert.IsTrue(DifficultyMapper.TryFromTool("HARD", out d)); Assert.AreEqual(Difficulty.Hard, d);
            Assert.IsTrue(DifficultyMapper.TryFromTool("SUPER_HARD", out d)); Assert.AreEqual(Difficulty.SuperHard, d);
            Assert.IsFalse(DifficultyMapper.TryFromTool("foo", out _));
        }
    }
}
