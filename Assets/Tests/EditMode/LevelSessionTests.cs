using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Core.Session;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class LevelSessionTests
    {
        static LevelDefinition Parse(string json)
        {
            var r = LevelParser.Parse(json);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Issues));
            return r.Level;
        }

        static LevelDefinition L001 => Parse(TestFixtures.L001);
        static LevelDefinition L002 => Parse(TestFixtures.L002);

        // M01 (100,100), M02 (500,500), M03 (900,900); F01 (900,1500) phản ứng khi M01 đặt; clue tuỳ biến.
        static LevelDefinition Mini(string clues)
        {
            string M(string id, int x, string reactions = "") =>
                "{\"id\":\"" + id + "\",\"type\":\"MOVABLE\",\"namePool\":\"MALE\",\"correctPosition\":{\"x\":" + x + ",\"y\":" + x + "},\"assets\":{\"initial\":\"" + id + "_TRAY\"}" + reactions + "}";
            var json = "{\"schemaVersion\":\"drama-level-runtime-2.3\",\"level\":{\"id\":\"L900\",\"number\":900,\"version\":\"1.0\",\"dramaHook\":\"h\"}," +
                       "\"scene\":{\"backgroundAssetId\":\"BG01\",\"coordinateSpace\":{\"width\":1080,\"height\":1610,\"anchor\":\"CENTER_CENTER\"}}," +
                       "\"characters\":[" + M("M01", 100) + "," + M("M02", 500) + "," + M("M03", 900) + "," +
                       "{\"id\":\"F01\",\"type\":\"FIXED\",\"namePool\":\"FEMALE\",\"position\":{\"x\":900,\"y\":1500},\"assets\":{\"initial\":\"F01_BASE\"}," +
                       "\"reactionEvents\":[{\"whenPlaced\":[\"M01\"],\"steps\":[{\"assetId\":\"F01_R01\",\"duration\":0.6}],\"endAssetId\":\"F01_R01\"}]}]," +
                       "\"clues\":[" + clues + "]," +
                       "\"dramaReveal\":{\"text\":\"r\",\"parentClueId\":null,\"revealWhenPlaced\":[\"M01\"]}," +
                       "\"ending\":{\"imageAssetId\":\"ENDING01\",\"endingText\":\"e\",\"cta\":\"GO\"}}";
            return Parse(json);
        }

        static string Clue(string id, string parent, params string[] ids) =>
            "{\"id\":\"" + id + "\",\"parentId\":" + (parent == null ? "null" : "\"" + parent + "\"") + ",\"text\":\"t\",\"startState\":\"" + (parent == null ? "ACTIVE" : "LOCKED") + "\",\"completeWhenPlaced\":[" + string.Join(",", ids.Select(i => "\"" + i + "\"")) + "]}";

        static LevelSession New(LevelDefinition lv, LevelLayout layout = null) => new LevelSession(lv, layout, NameAssigner.Assign(lv, new System.Random(1)));
        static BoardPoint Slot(LevelDefinition lv, string id) => lv.FindActor(id).Position;
        static bool Has<T>(IEnumerable<SessionEvent> evs, System.Func<T, bool> pred = null) where T : SessionEvent => evs.OfType<T>().Any(e => pred == null || pred(e));

        // ---------------- QA02
        [Test]
        public void Drop_Correct_LocksActor()
        {
            var lv = L001; var s = New(lv);
            var o = s.Drop("M01", Slot(lv, "M01"));
            Assert.AreEqual(DropResult.Correct, o.Result);
            Assert.IsTrue(s.IsPlaced("M01"));
            Assert.AreEqual(2, s.Lives);
            Assert.IsTrue(Has<PlacementCorrect>(o.Events, e => e.ActorId == "M01"));
            CollectionAssert.DoesNotContain(s.TrayActorIds.ToList(), "M01");
            Assert.AreEqual(DropResult.Ignored, s.Drop("M01", Slot(lv, "M01")).Result, "đã đặt thì không kéo lại");
        }

        [Test]
        public void Drop_Wrong_LosesOneLife_ReturnsToTray()
        {
            var lv = L001; var s = New(lv);
            var o = s.Drop("M01", Slot(lv, "M02"));
            Assert.AreEqual(DropResult.Wrong, o.Result);
            Assert.AreEqual("M02", o.TargetSlot);
            Assert.AreEqual(1, s.Lives);
            Assert.IsFalse(s.IsPlaced("M01"));
            Assert.IsTrue(Has<LivesChanged>(o.Events, e => e.Lives == 1));
            CollectionAssert.Contains(s.TrayActorIds.ToList(), "M01");
        }

        [Test]
        public void Drop_FarAway_IsMiss_NoLifeLost()
        {
            var lv = L001; var s = New(lv);
            var p = Slot(lv, "M01");
            var o = s.Drop("M01", new BoardPoint(p.X, p.Y - 121));
            Assert.AreEqual(DropResult.Miss, o.Result);
            Assert.AreEqual(2, s.Lives);
            Assert.AreEqual(DropResult.Correct, s.Drop("M01", new BoardPoint(p.X, p.Y - 119)).Result, "trong 120 vẫn tính");
        }

        [Test]
        public void Drop_FixedOrUnknown_Ignored()
        {
            var s = New(L001);
            Assert.AreEqual(DropResult.Ignored, s.Drop("F01", new BoardPoint(450, 470)).Result);
            Assert.AreEqual(DropResult.Ignored, s.Drop("M99", new BoardPoint(450, 470)).Result);
        }

        [Test]
        public void Drop_UsesLayoutPositions()
        {
            var lv = L001;
            var layout = new LevelLayout { LevelId = "L001" };
            layout.Positions["M01"] = new BoardPoint(600, 300);
            var s = New(lv, layout);
            Assert.AreEqual(DropResult.Miss, s.Drop("M01", Slot(lv, "M01")).Result);
            Assert.AreEqual(DropResult.Correct, s.Drop("M01", new BoardPoint(600, 300)).Result);
        }

        [Test]
        public void TwoWrong_OutOfLives_ThenContinueKeepsProgress()
        {
            var lv = L001; var s = New(lv);
            s.Drop("M01", Slot(lv, "M01"));
            s.Drop("M02", new BoardPoint(10, 10)); // hụt — không tính
            var w1 = s.Drop("M02", Slot(lv, "M02")); // đúng thì thắng, nên dùng level 3 Movable thay thế bên dưới
            Assert.AreEqual(DropResult.Correct, w1.Result);

            var m = Mini(Clue("CL01", null, "M01"));
            var t = New(m);
            t.Drop("M01", Slot(m, "M01"));
            t.Drop("M02", Slot(m, "M03"));
            var o = t.Drop("M03", Slot(m, "M02"));
            Assert.AreEqual(0, t.Lives);
            Assert.AreEqual(SessionState.OutOfLives, t.State);
            Assert.IsTrue(Has<OutOfLives>(o.Events));
            Assert.AreEqual(DropResult.Ignored, t.Drop("M02", Slot(m, "M02")).Result);

            var c = t.Continue();
            Assert.AreEqual(2, t.Lives);
            Assert.AreEqual(SessionState.Active, t.State);
            Assert.IsTrue(t.IsPlaced("M01"));
            Assert.IsTrue(Has<LivesChanged>(c, e => e.Lives == 2));
            CollectionAssert.IsEmpty(new LevelSession(m, null, null).Continue(), "Continue khi chưa hết tim không làm gì");
        }

        // ---------------- QA05 + thắng theo đủ Movable
        [Test]
        public void PlacingAllMovables_StartsMainRevealOnce_AndLocks()
        {
            var lv = L001; var s = New(lv); // revealWhenPlaced chỉ có M02
            var first = s.Drop("M02", Slot(lv, "M02"));
            Assert.IsFalse(Has<MainRevealStarted>(first.Events), "chưa đủ Movable thì chưa thắng");
            var last = s.Drop("M01", Slot(lv, "M01"));
            Assert.AreEqual(1, last.Events.OfType<MainRevealStarted>().Count());
            Assert.AreEqual(SessionState.MainReveal, s.State);
            Assert.IsTrue(s.IsWon);
        }

        // ---------------- QA03
        [Test]
        public void ChildClue_PrereqPlacedEarly_CompletesWhenParentDone()
        {
            var m = Mini(Clue("CL01", null, "M01") + "," + Clue("CL02", "CL01", "M02"));
            var s = New(m);
            Assert.AreEqual(ClueState.Locked, s.GetClueState("CL02"));
            s.Drop("M02", Slot(m, "M02"));
            Assert.AreEqual(ClueState.Locked, s.GetClueState("CL02"), "con chưa mở khi cha chưa xong");
            var o = s.Drop("M01", Slot(m, "M01"));
            Assert.AreEqual(ClueState.Completed, s.GetClueState("CL01"));
            Assert.AreEqual(ClueState.Completed, s.GetClueState("CL02"));
            Assert.IsTrue(Has<ClueActivated>(o.Events, e => e.ClueId == "CL02"));
            Assert.IsTrue(Has<ClueCompleted>(o.Events, e => e.ClueId == "CL02"));
        }

        // ---------------- QA04
        [Test]
        public void Reaction_OnTrayActor_FiresOncePerAttempt()
        {
            var lv = L002; var s = New(lv); // M02 (còn trong khay) phản ứng khi M04 đặt
            var o = s.Drop("M04", Slot(lv, "M04"));
            Assert.IsTrue(Has<ReactionStarted>(o.Events, e => e.ActorId == "M02" && e.EventIndex == 0));
            Assert.IsTrue(Has<ReactionStarted>(o.Events, e => e.ActorId == "F01"));
            var again = s.Drop("M01", Slot(lv, "M01"));
            Assert.IsFalse(Has<ReactionStarted>(again.Events, e => e.ActorId == "M02"), "không chạy lại");
            Assert.AreEqual("M02_R01", s.CurrentAssetOf("M02"));
            Assert.AreEqual("M01_TRAY", s.CurrentAssetOf("M01"));
        }

        [Test]
        public void Reaction_TwoEventsSameActor_EachOnce_LastWins()
        {
            var lv = L001; var s = New(lv); // F01: #0 khi M01, #1 khi M02
            var a = s.Drop("M01", Slot(lv, "M01"));
            Assert.IsTrue(Has<ReactionStarted>(a.Events, e => e.ActorId == "F01" && e.EventIndex == 0));
            Assert.AreEqual("F01_R01", s.CurrentAssetOf("F01"));
            var b = s.Drop("M02", Slot(lv, "M02"));
            Assert.IsTrue(Has<ReactionStarted>(b.Events, e => e.ActorId == "F01" && e.EventIndex == 1));
            Assert.AreEqual("F01_R02", s.CurrentAssetOf("F01"));
        }

        // ---------------- QA07
        [Test]
        public void CharacterHelp_PlacesSlotOwner()
        {
            var lv = L001; var s = New(lv);
            var h = s.UseCharacterHelp("M02");
            Assert.IsTrue(h.Success);
            Assert.IsTrue(s.IsPlaced("M02"));
            Assert.IsTrue(Has<PlacementCorrect>(h.Events, e => e.ActorId == "M02" && e.ByHelp));
            Assert.IsFalse(s.UseCharacterHelp("M02").Success, "slot đã khoá");
            Assert.IsFalse(s.UseCharacterHelp("F01").Success, "không phải slot");
            Assert.AreEqual(2, s.Lives);
        }

        [Test]
        public void NoteHelp_PlacesMissingBatch_AndWinsOnce()
        {
            var m = Mini(Clue("CL01", null, "M01", "M02", "M03"));
            var s = New(m);
            s.Drop("M01", Slot(m, "M01"));
            var h = s.UseNoteHelp("CL01");
            Assert.IsTrue(h.Success);
            Assert.IsTrue(s.IsPlaced("M02") && s.IsPlaced("M03"));
            Assert.AreEqual(ClueState.Completed, s.GetClueState("CL01"));
            Assert.AreEqual(1, h.Events.OfType<MainRevealStarted>().Count());
            Assert.AreEqual(1, h.Events.OfType<ClueCompleted>().Count(e => e.ClueId == "CL01"));
        }

        [Test]
        public void NoteHelp_InvalidTargets_Fail()
        {
            var m = Mini(Clue("CL01", null, "M01") + "," + Clue("CL02", "CL01", "M02"));
            var s = New(m);
            Assert.IsFalse(s.UseNoteHelp("CL02").Success, "clue còn khoá");
            Assert.IsFalse(s.UseNoteHelp("CL99").Success);
            s.Drop("M01", Slot(m, "M01"));
            Assert.IsFalse(s.UseNoteHelp("CL01").Success, "clue đã xong");
            CollectionAssert.IsEmpty(s.UseNoteHelp("CL01").Events);
        }

        // ---------------- QA15
        [Test]
        public void Snapshot_RestoresProgress_WithoutReplayingReactions()
        {
            var lv = L001; var s = New(lv);
            s.Drop("M01", Slot(lv, "M01"));
            s.Drop("M02", new BoardPoint(290, 875)); // sai? slot M01 đã khoá → gần nhất là M02? kiểm bên dưới
            var json = SnapshotSerializer.ToJson(s.ToSnapshot());
            var snap = SnapshotSerializer.FromJson(json);
            var r = LevelSession.Restore(lv, null, snap);
            Assert.AreEqual(s.Lives, r.Lives);
            Assert.IsTrue(r.IsPlaced("M01"));
            Assert.AreEqual(ClueState.Completed, r.GetClueState("CL01"));
            Assert.AreEqual("F01_R01", r.CurrentAssetOf("F01"));
            CollectionAssert.AreEqual(s.Names, r.Names);
            var next = r.Drop("M02", Slot(lv, "M02"));
            Assert.IsFalse(Has<ReactionStarted>(next.Events, e => e.ActorId == "F01" && e.EventIndex == 0), "không phát lại reaction cũ");
            Assert.IsTrue(Has<ReactionStarted>(next.Events, e => e.ActorId == "F01" && e.EventIndex == 1));
        }

        [Test]
        public void Snapshot_WrongLevelId_Throws()
        {
            var s = New(L001);
            Assert.Throws<System.ArgumentException>(() => LevelSession.Restore(L002, null, s.ToSnapshot()));
        }
    }
}
