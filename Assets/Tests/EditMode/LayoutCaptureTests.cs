using System.Collections.Generic;
using DramaPuzzle.Core.Json;
using DramaPuzzle.Core.Levels;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class LayoutCaptureTests
    {
        static LevelDefinition L001 => LevelParser.Parse(TestFixtures.L001).Level;

        static Dictionary<string, BoardPoint> Original(LevelDefinition lv)
        {
            var d = new Dictionary<string, BoardPoint>();
            foreach (var a in lv.Actors) d[a.Id] = a.Position;
            return d;
        }

        [Test]
        public void Capture_OnlyMovedActorsAreStored()
        {
            var lv = L001;
            var current = Original(lv);
            current["M01"] = new BoardPoint(320, 880);
            current["F01"] = new BoardPoint(450.2f, 470.1f); // lệch < 0.5 → coi như không đổi
            var baseLayout = new LevelLayout { LevelId = "L001", CharacterScale = 1.1f, EndingFile = "X.png" };
            baseLayout.ActorScale["F02"] = 0.8f;

            var l = LayoutApplier.Capture(lv, baseLayout, current);

            Assert.AreEqual(1, l.Positions.Count);
            Assert.AreEqual(320f, l.Positions["M01"].X);
            Assert.AreEqual(1.1f, l.CharacterScale);
            Assert.AreEqual("X.png", l.EndingFile);
            Assert.AreEqual(0.8f, l.ActorScale["F02"]);
            Assert.AreEqual("L001", l.LevelId);
        }

        [Test]
        public void Capture_MovingBackRemovesOverride()
        {
            var lv = L001;
            var baseLayout = new LevelLayout { LevelId = "L001" };
            baseLayout.Positions["M01"] = new BoardPoint(10, 10);
            var l = LayoutApplier.Capture(lv, baseLayout, Original(lv));
            Assert.AreEqual(0, l.Positions.Count);
        }

        [Test]
        public void Capture_RoundsToThreeDecimals()
        {
            var lv = L001;
            var current = Original(lv);
            current["M02"] = new BoardPoint(700.123456f, 1000.98765f);
            var l = LayoutApplier.Capture(lv, null, current);
            Assert.AreEqual(700.123f, l.Positions["M02"].X, 1e-4);
            Assert.AreEqual(1000.988f, l.Positions["M02"].Y, 1e-4);
        }

        [Test]
        public void ExportJson_ReplacesPositionsOnly()
        {
            var layout = new LevelLayout { LevelId = "L001" };
            layout.Positions["M01"] = new BoardPoint(300, 900);
            layout.Positions["F02"] = new BoardPoint(700.5f, 1000);
            var outJson = LevelJsonExporter.WithLayoutPositions(TestFixtures.L001, layout);
            var root = JsonReader.Parse(outJson);
            var chars = root.Get("characters").Items;
            Assert.AreEqual(300, chars[0].Get("correctPosition").Get("x").AsNumber);
            Assert.AreEqual(888.632, chars[1].Get("correctPosition").Get("x").AsNumber, 1e-9);
            Assert.AreEqual(700.5, chars[3].Get("position").Get("x").AsNumber, 1e-9);
            Assert.AreEqual("{F02} is being criticized for stealing the charity donations.", root.Get("level").Get("dramaHook").AsString);
            Assert.IsFalse(LevelParser.Parse(outJson).HasErrors);
        }
    }
}
