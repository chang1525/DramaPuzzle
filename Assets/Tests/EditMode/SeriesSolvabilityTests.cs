using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Core.Session;
using DramaPuzzle.Game.Content;
using NUnit.Framework;
using UnityEditor;

namespace DramaPuzzle.Tests
{
    /// <summary>
    /// Solver dữ liệu thật (GĐ4 · D): mọi level trong catalog chính + Series (và L009 dự phòng) phải giải được bằng GameSession,
    /// đáp án duy nhất (thả actor vào slot của actor khác = sai), và mỗi clue có nghĩa (nhắc actor có thật, điều kiện hoàn thành
    /// chỉ gồm Movable, clue con có cha, cuối lượt mọi clue Completed).
    /// </summary>
    public sealed class SeriesSolvabilityTests
    {
        static readonly string[] Ids = { "L001", "L002", "L003", "L005", "L016", "L006", "L007", "L015", "L008", "L012", "L011", "L014", "L009" };

        static LevelPackage Package(string id)
        {
            foreach (var path in new[] { "Assets/Content/Levels/LevelCatalog.asset", "Assets/Content/Levels/SeriesCatalog.asset" })
            {
                var cat = AssetDatabase.LoadAssetAtPath<LevelCatalog>(path);
                var e = cat != null ? cat.entries.Find(x => x.levelId == id) : null;
                if (e != null && e.package != null) return e.package;
            }
            return AssetDatabase.LoadAssetAtPath<LevelPackage>($"Assets/Content/Levels/{id}/{id}.package.asset");
        }

        static (LevelDefinition lv, LevelLayout layout) Load(string id)
        {
            var pkg = Package(id);
            Assert.IsNotNull(pkg, $"{id}: không có package");
            var r = LevelParser.Parse(pkg.levelJson.text);
            Assert.IsFalse(r.HasErrors, $"{id}: " + string.Join("\n", r.Issues));
            var layout = pkg.layoutJson != null ? LayoutSerializer.FromJson(pkg.layoutJson.text) : null;
            return (r.Level, layout);
        }

        static LevelSession NewSession(LevelDefinition lv, LevelLayout layout) =>
            new LevelSession(lv, layout, NameAssigner.Assign(lv, new System.Random(7)));

        [TestCaseSource(nameof(Ids))]
        public void SolvesWithAnswerKey(string id)
        {
            var (lv, layout) = Load(id);
            var s = NewSession(lv, layout);
            foreach (var m in lv.Movables)
            {
                var o = s.Drop(m.Id, s.SlotOf(m.Id));
                Assert.AreEqual(DropResult.Correct, o.Result, $"{id}: {m.Id} thả đúng slot nhưng ra {o.Result} (slot {o.TargetSlot})");
            }
            Assert.IsTrue(s.IsWon, $"{id}: đủ Movable nhưng chưa thắng");
            foreach (var c in lv.Clues)
                Assert.AreEqual(ClueState.Completed, s.GetClueState(c.Id), $"{id}: clue {c.Id} không hoàn thành khi thắng");
        }

        [TestCaseSource(nameof(Ids))]
        public void AnswerIsUnique(string id)
        {
            var (lv, layout) = Load(id);
            var probe = NewSession(lv, layout);
            foreach (var a in lv.Movables)
                foreach (var b in lv.Movables)
                {
                    if (a.Id == b.Id) continue;
                    var s = NewSession(lv, layout);
                    var o = s.Drop(a.Id, probe.SlotOf(b.Id));
                    Assert.AreNotEqual(DropResult.Correct, o.Result, $"{id}: {a.Id} thả vào slot của {b.Id} lại được tính đúng (trùng slot)");
                }
        }

        [TestCaseSource(nameof(Ids))]
        public void EveryClueIsMeaningful(string id)
        {
            var (lv, _) = Load(id);
            var actors = new HashSet<string>(lv.Actors.Select(a => a.Id));
            var movables = new HashSet<string>(lv.Movables.Select(a => a.Id));
            var clues = new HashSet<string>(lv.Clues.Select(c => c.Id));
            Assert.Greater(lv.Clues.Count, 0, $"{id}: không có clue");
            foreach (var c in lv.Clues)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.Text), $"{id}: clue {c.Id} rỗng");
                foreach (Match m in Regex.Matches(c.Text, @"\{([MF]\d{2})\}"))
                    Assert.IsTrue(actors.Contains(m.Groups[1].Value), $"{id}: clue {c.Id} nhắc {m.Value} không có trong level");
                Assert.Greater(c.CompleteWhenPlaced.Count, 0, $"{id}: clue {c.Id} không có điều kiện hoàn thành");
                foreach (var a in c.CompleteWhenPlaced)
                    Assert.IsTrue(movables.Contains(a), $"{id}: clue {c.Id} chờ {a} nhưng {a} không phải Movable");
                if (!string.IsNullOrEmpty(c.ParentId))
                    Assert.IsTrue(clues.Contains(c.ParentId), $"{id}: clue {c.Id} có cha {c.ParentId} không tồn tại");
            }
            Assert.IsTrue(lv.Clues.Any(c => c.StartsActive || string.IsNullOrEmpty(c.ParentId)), $"{id}: không clue nào mở từ đầu");
        }
    }
}
