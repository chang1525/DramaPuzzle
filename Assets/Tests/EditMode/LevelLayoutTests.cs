using System.Linq;
using DramaPuzzle.Core.Levels;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class LevelLayoutTests
    {
        static LevelDefinition L001 => LevelParser.Parse(TestFixtures.L001).Level;

        [Test]
        public void Apply_OverridesOnlyListedActors()
        {
            var layout = new LevelLayout { LevelId = "L001" };
            layout.Positions["M01"] = new BoardPoint(300, 900);
            var lv = L001;
            var m01 = LayoutApplier.PositionOf(lv.FindActor("M01"), layout);
            var m02 = LayoutApplier.PositionOf(lv.FindActor("M02"), layout);
            Assert.AreEqual(300f, m01.X); Assert.AreEqual(900f, m01.Y);
            Assert.AreEqual(888.632f, m02.X, 1e-4); Assert.AreEqual(1057.512f, m02.Y, 1e-4);
        }

        [Test]
        public void Apply_NullLayoutUsesLevelPositions()
        {
            var p = LayoutApplier.PositionOf(L001.FindActor("F01"), null);
            Assert.AreEqual(450f, p.X); Assert.AreEqual(470f, p.Y);
            Assert.AreEqual(1f, LayoutApplier.ScaleOf(L001.FindActor("F01"), null));
        }

        [Test]
        public void Serializer_RoundTrip()
        {
            var layout = new LevelLayout { LevelId = "L001", CharacterScale = 1.25f, EndingFile = "ENDING02.png" };
            layout.Positions["M01"] = new BoardPoint(300.5f, 900.25f);
            layout.ActorScale["F02"] = 0.9f;
            var back = LayoutSerializer.FromJson(LayoutSerializer.ToJson(layout));
            Assert.AreEqual(1, back.FormatVersion);
            Assert.AreEqual("L001", back.LevelId);
            Assert.AreEqual(1.25f, back.CharacterScale, 1e-6);
            Assert.AreEqual("ENDING02.png", back.EndingFile);
            Assert.AreEqual(300.5f, back.Positions["M01"].X, 1e-6);
            Assert.AreEqual(900.25f, back.Positions["M01"].Y, 1e-6);
            Assert.AreEqual(0.9f, back.ActorScale["F02"], 1e-6);
        }

        [Test]
        public void Serializer_EmptyEndingIsNull()
        {
            var back = LayoutSerializer.FromJson(LayoutSerializer.ToJson(new LevelLayout { LevelId = "L002" }));
            Assert.IsNull(back.EndingFile);
            Assert.AreEqual(0, back.Positions.Count);
            Assert.AreEqual(1f, back.CharacterScale);
        }

        [Test]
        public void Check_UnknownIdIsWarning()
        {
            var layout = new LevelLayout { LevelId = "L001" };
            layout.Positions["M09"] = new BoardPoint(1, 1);
            var issues = LayoutApplier.Check(L001, layout);
            Assert.AreEqual(1, issues.Count);
            Assert.AreEqual("LAYOUT_UNKNOWN_ID", issues[0].Code);
            Assert.AreEqual(IssueSeverity.Warning, issues[0].Severity);
        }

        [Test]
        public void Check_OutOfBoardIsError()
        {
            var layout = new LevelLayout { LevelId = "L001" };
            layout.Positions["M01"] = new BoardPoint(-5, 100);
            Assert.IsTrue(LayoutApplier.Check(L001, layout).Any(i => i.Code == "POSITION_OUT_OF_BOARD" && i.Severity == IssueSeverity.Error));
        }

        [Test]
        public void Scale_Multiplies()
        {
            var layout = new LevelLayout { LevelId = "L001", CharacterScale = 1.2f };
            layout.ActorScale["M01"] = 0.5f;
            Assert.AreEqual(0.6f, LayoutApplier.ScaleOf(L001.FindActor("M01"), layout), 1e-6);
            Assert.AreEqual(1.2f, LayoutApplier.ScaleOf(L001.FindActor("M02"), layout), 1e-6);
        }
    }
}
