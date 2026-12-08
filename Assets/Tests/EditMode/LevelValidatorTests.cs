using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Levels;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class LevelValidatorTests
    {
        sealed class FakeAssets : IAssetLookup
        {
            public readonly HashSet<string> Missing = new HashSet<string>();
            public int Endings = 1;
            public string EndingName = "ENDING01";
            public bool HasCharacterSprite(string actorId, string assetId) => !Missing.Contains(assetId);
            public bool HasBackground(string assetId) => !Missing.Contains(assetId);
            public int EndingImageCount => Endings;
            public bool HasEndingNamed(string assetId) => assetId == EndingName;
        }

        static LevelDefinition Load(string json)
        {
            var r = LevelParser.Parse(json);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Issues));
            return r.Level;
        }

        // Level tối giản: M01 (slot 100,100) + F01, hai clue tuỳ biến.
        static string Mini(string clues, string m01X = "100", string duration = "0.6", string hook = "{F01} hook", string reveal = "[\"M01\"]")
        {
            return "{\"schemaVersion\":\"drama-level-runtime-2.3\",\"level\":{\"id\":\"L900\",\"number\":900,\"version\":\"1.0\",\"dramaHook\":\"" + hook + "\"}," +
                   "\"scene\":{\"backgroundAssetId\":\"BG01\",\"coordinateSpace\":{\"width\":1080,\"height\":1610,\"anchor\":\"CENTER_CENTER\"}}," +
                   "\"characters\":[" +
                   "{\"id\":\"M01\",\"type\":\"MOVABLE\",\"namePool\":\"MALE\",\"correctPosition\":{\"x\":" + m01X + ",\"y\":100},\"assets\":{\"initial\":\"M01_TRAY\"}," +
                   "\"reactionEvents\":[{\"whenPlaced\":[\"M01\"],\"steps\":[{\"assetId\":\"M01_R01\",\"duration\":" + duration + "}],\"endAssetId\":\"M01_R01\"}]}," +
                   "{\"id\":\"F01\",\"type\":\"FIXED\",\"namePool\":\"FEMALE\",\"position\":{\"x\":500,\"y\":500},\"assets\":{\"initial\":\"F01_BASE\"}}]," +
                   "\"clues\":[" + clues + "]," +
                   "\"dramaReveal\":{\"text\":\"r\",\"parentClueId\":null,\"revealWhenPlaced\":" + reveal + "}," +
                   "\"ending\":{\"imageAssetId\":\"ENDING01\",\"endingText\":\"e\",\"cta\":\"GO\"}}";
        }

        const string RootClue = "{\"id\":\"CL01\",\"parentId\":null,\"text\":\"{M01} root\",\"startState\":\"ACTIVE\",\"completeWhenPlaced\":[\"M01\"]}";

        static List<string> Codes(List<LevelIssue> issues) => issues.Select(i => i.Code).ToList();

        [Test]
        public void Validate_L001_OnlyRevealWarning()
        {
            var issues = LevelValidator.Validate(Load(TestFixtures.L001), new FakeAssets());
            Assert.AreEqual(1, issues.Count, string.Join("\n", issues));
            Assert.AreEqual("REVEAL_NOT_ALL_MOVABLES", issues[0].Code);
            Assert.AreEqual(IssueSeverity.Warning, issues[0].Severity);
        }

        [Test]
        public void Validate_Mini_Clean()
        {
            CollectionAssert.IsEmpty(LevelValidator.Validate(Load(Mini(RootClue)), new FakeAssets()));
        }

        [Test]
        public void Validate_DetectsCycle()
        {
            var clues = RootClue +
                ",{\"id\":\"CL02\",\"parentId\":\"CL03\",\"text\":\"a\",\"startState\":\"LOCKED\",\"completeWhenPlaced\":[\"M01\"]}" +
                ",{\"id\":\"CL03\",\"parentId\":\"CL02\",\"text\":\"b\",\"startState\":\"LOCKED\",\"completeWhenPlaced\":[\"M01\"]}";
            CollectionAssert.Contains(Codes(LevelValidator.Validate(Load(Mini(clues)), null)), "CLUE_CYCLE");
        }

        [Test]
        public void Validate_ParentMissing()
        {
            var clues = RootClue + ",{\"id\":\"CL02\",\"parentId\":\"CL09\",\"text\":\"a\",\"startState\":\"LOCKED\",\"completeWhenPlaced\":[\"M01\"]}";
            CollectionAssert.Contains(Codes(LevelValidator.Validate(Load(Mini(clues)), null)), "CLUE_PARENT_MISSING");
        }

        [Test]
        public void Validate_UnknownConditionAndToken()
        {
            var clues = "{\"id\":\"CL01\",\"parentId\":null,\"text\":\"{F07} lied\",\"startState\":\"ACTIVE\",\"completeWhenPlaced\":[\"M09\"]}";
            var issues = LevelValidator.Validate(Load(Mini(clues)), null);
            Assert.IsTrue(issues.Any(i => i.Code == "CONDITION_UNKNOWN_ID" && i.Path == "clues[0].completeWhenPlaced[0]"), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(i => i.Code == "TOKEN_UNKNOWN_ID" && i.Path == "clues[0].text"), string.Join("\n", issues));
        }

        [Test]
        public void Validate_ConditionOnFixedIsUnknown()
        {
            var clues = "{\"id\":\"CL01\",\"parentId\":null,\"text\":\"x\",\"startState\":\"ACTIVE\",\"completeWhenPlaced\":[\"F01\"]}";
            CollectionAssert.Contains(Codes(LevelValidator.Validate(Load(Mini(clues)), null)), "CONDITION_UNKNOWN_ID");
        }

        [Test]
        public void Validate_EmptyCondition()
        {
            var clues = "{\"id\":\"CL01\",\"parentId\":null,\"text\":\"x\",\"startState\":\"ACTIVE\",\"completeWhenPlaced\":[]}";
            CollectionAssert.Contains(Codes(LevelValidator.Validate(Load(Mini(clues)), null)), "CONDITION_EMPTY");
        }

        [Test]
        public void Validate_NoRootClue()
        {
            var clues = "{\"id\":\"CL01\",\"parentId\":\"CL02\",\"text\":\"x\",\"startState\":\"LOCKED\",\"completeWhenPlaced\":[\"M01\"]}," +
                        "{\"id\":\"CL02\",\"parentId\":\"CL01\",\"text\":\"x\",\"startState\":\"LOCKED\",\"completeWhenPlaced\":[\"M01\"]}";
            CollectionAssert.Contains(Codes(LevelValidator.Validate(Load(Mini(clues)), null)), "NO_ROOT_CLUE");
        }

        [Test]
        public void Validate_BadDurationAndPosition()
        {
            var issues = LevelValidator.Validate(Load(Mini(RootClue, m01X: "1200", duration: "0")), null);
            Assert.IsTrue(issues.Any(i => i.Code == "STEP_DURATION" && i.Path == "characters[0].reactionEvents[0].steps[0].duration"), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(i => i.Code == "POSITION_OUT_OF_BOARD" && i.Path == "characters[0].correctPosition"), string.Join("\n", issues));
        }

        [Test]
        public void Validate_MissingSprite()
        {
            var assets = new FakeAssets();
            assets.Missing.Add("F03_R02");
            var issues = LevelValidator.Validate(Load(TestFixtures.L002), assets);
            Assert.IsTrue(issues.Any(i => i.Code == "ASSET_MISSING" && i.Path == "characters[6].reactionEvents[0].steps[1].assetId"), string.Join("\n", issues));
        }

        [Test]
        public void Validate_MissingBackground()
        {
            var assets = new FakeAssets();
            assets.Missing.Add("BG01");
            var issues = LevelValidator.Validate(Load(Mini(RootClue)), assets);
            Assert.IsTrue(issues.Any(i => i.Code == "ASSET_MISSING" && i.Path == "scene.backgroundAssetId"));
        }

        [Test]
        public void Validate_Ending()
        {
            var lv = Load(Mini(RootClue));
            CollectionAssert.Contains(Codes(LevelValidator.Validate(lv, new FakeAssets { Endings = 0 })), "ENDING_MISSING");

            var ambiguous = LevelValidator.Validate(lv, new FakeAssets { Endings = 2, EndingName = "OTHER" });
            Assert.IsTrue(ambiguous.Any(i => i.Code == "ENDING_AMBIGUOUS" && i.Severity == IssueSeverity.Warning));

            CollectionAssert.IsEmpty(LevelValidator.Validate(lv, new FakeAssets { Endings = 1, EndingName = "ENDING02" }));
        }

        [Test]
        public void Validate_EndAssetMismatchIsWarning()
        {
            var json = Mini(RootClue).Replace("\"endAssetId\":\"M01_R01\"", "\"endAssetId\":\"M01_TRAY\"");
            var issues = LevelValidator.Validate(Load(json), null);
            Assert.IsTrue(issues.Any(i => i.Code == "END_ASSET_MISMATCH" && i.Severity == IssueSeverity.Warning));
        }

        [Test]
        public void Validate_IdFormatAndDuplicate()
        {
            var json = Mini(RootClue).Replace("\"id\":\"F01\"", "\"id\":\"M01\"");
            var codes = Codes(LevelValidator.Validate(Load(json), null));
            CollectionAssert.Contains(codes, "ID_DUPLICATE");
            CollectionAssert.Contains(codes, "ID_FORMAT"); // M01 nhưng type FIXED
        }

        [Test]
        public void Validate_WrongSchema()
        {
            var json = Mini(RootClue).Replace("drama-level-runtime-2.3", "drama-level-runtime-9");
            CollectionAssert.Contains(Codes(LevelValidator.Validate(Load(json), null)), "SCHEMA_VERSION");
        }
    }
}
