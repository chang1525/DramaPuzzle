using System;
using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Levels;

namespace DramaPuzzle.Core.Session
{
    /// <summary>
    /// Một lượt chơi level (GDD §2.1–2.7). Mọi đặt đúng — tay hay Help — đi qua CommitPlacement.
    /// Không có thời gian thực: reaction chỉ ghi nhận "đã kích hoạt"; view tự chạy step theo duration.
    /// </summary>
    public sealed class LevelSession
    {
        public const int MaxLives = 2;

        readonly LevelDefinition level;
        readonly LevelLayout layout;
        readonly float missDistance;
        readonly Dictionary<string, string> names;
        readonly HashSet<string> placed = new HashSet<string>();
        readonly Dictionary<string, ClueState> clues = new Dictionary<string, ClueState>();
        readonly List<string> firedReactions = new List<string>(); // theo thứ tự kích hoạt
        readonly Dictionary<string, string> currentAsset = new Dictionary<string, string>();

        public LevelDefinition Level => level;
        public int Lives { get; private set; } = MaxLives;
        public SessionState State { get; private set; } = SessionState.Active;
        public IReadOnlyDictionary<string, string> Names => names;
        public bool IsWon => level.Movables.All(m => placed.Contains(m.Id));
        public IEnumerable<string> TrayActorIds => level.Movables.Where(m => !placed.Contains(m.Id)).Select(m => m.Id).OrderBy(id => id, StringComparer.Ordinal);

        public LevelSession(LevelDefinition level, LevelLayout layout, IReadOnlyDictionary<string, string> names, float missDistance = 120f)
        {
            this.level = level ?? throw new ArgumentNullException(nameof(level));
            this.layout = layout;
            this.missDistance = missDistance;
            this.names = names != null ? new Dictionary<string, string>(names.ToDictionary(k => k.Key, v => v.Value)) : new Dictionary<string, string>();
            foreach (var c in level.Clues) clues[c.Id] = c.ParentId == null ? ClueState.Active : ClueState.Locked;
        }

        public bool IsPlaced(string actorId) => placed.Contains(actorId);
        public ClueState GetClueState(string clueId) => clues.TryGetValue(clueId, out var s) ? s : ClueState.Locked;
        public string CurrentAssetOf(string actorId) => currentAsset.TryGetValue(actorId, out var a) ? a : level.FindActor(actorId)?.InitialAssetId;
        public string Resolve(string text) => TextResolver.Resolve(text, names);
        public BoardPoint SlotOf(string movableId) => LayoutApplier.PositionOf(level.FindActor(movableId), layout);

        // ---------------- Thả nhân vật
        public DropOutcome Drop(string actorId, BoardPoint point)
        {
            var events = new List<SessionEvent>();
            var actor = level.FindActor(actorId);
            if (State != SessionState.Active || actor == null || actor.Type != ActorType.Movable || placed.Contains(actorId))
                return new DropOutcome(DropResult.Ignored, null, events);

            string nearest = null;
            float best = float.MaxValue;
            foreach (var m in level.Movables)
            {
                if (placed.Contains(m.Id)) continue;
                var s = SlotOf(m.Id);
                var d = (float)Math.Sqrt((s.X - point.X) * (s.X - point.X) + (s.Y - point.Y) * (s.Y - point.Y));
                if (d < best) { best = d; nearest = m.Id; } // hoà → giữ thứ tự JSON
            }

            if (nearest == null || best > missDistance)
            {
                events.Add(new DropMissed(actorId));
                return new DropOutcome(DropResult.Miss, null, events);
            }

            if (nearest == actorId)
            {
                CommitPlacement(new[] { actorId }, false, events);
                return new DropOutcome(DropResult.Correct, nearest, events);
            }

            Lives = Math.Max(0, Lives - 1);
            events.Add(new PlacementWrong(actorId, nearest));
            events.Add(new LivesChanged(Lives));
            if (Lives == 0)
            {
                State = SessionState.OutOfLives;
                events.Add(new OutOfLives());
            }
            return new DropOutcome(DropResult.Wrong, nearest, events);
        }

        /// <summary>Continue thành công (Gold/Rewarded do economy xử lý): hồi đủ 2 tim, giữ tiến trình.</summary>
        public IReadOnlyList<SessionEvent> Continue()
        {
            var events = new List<SessionEvent>();
            if (State != SessionState.OutOfLives) return events;
            Lives = MaxLives;
            State = SessionState.Active;
            events.Add(new LivesChanged(Lives));
            return events;
        }

        // ---------------- Help (GDD §5.3) — session không trừ lượt
        public HelpOutcome UseCharacterHelp(string slotActorId)
        {
            var events = new List<SessionEvent>();
            var a = level.FindActor(slotActorId);
            if (State != SessionState.Active || a == null || a.Type != ActorType.Movable || placed.Contains(slotActorId))
                return new HelpOutcome(false, events);
            CommitPlacement(new[] { slotActorId }, true, events);
            return new HelpOutcome(true, events);
        }

        public HelpOutcome UseNoteHelp(string clueId)
        {
            var events = new List<SessionEvent>();
            var clue = level.FindClue(clueId);
            if (State != SessionState.Active || clue == null || GetClueState(clueId) != ClueState.Active)
                return new HelpOutcome(false, events);
            var missing = clue.CompleteWhenPlaced.Where(id => !placed.Contains(id)).Distinct().ToList();
            if (missing.Count == 0) return new HelpOutcome(false, events);
            CommitPlacement(missing, true, events);
            return new HelpOutcome(true, events);
        }

        // ---------------- Pipeline đặt đúng (GDD §2.7)
        void CommitPlacement(IEnumerable<string> actorIds, bool byHelp, List<SessionEvent> events)
        {
            foreach (var id in actorIds)
                if (placed.Add(id)) events.Add(new PlacementCorrect(id, byHelp));
            EvaluateClues(events);
            EvaluateReactions(events);
            if (State == SessionState.Active && IsWon)
            {
                State = SessionState.MainReveal;
                events.Add(new MainRevealStarted());
            }
        }

        void EvaluateClues(List<SessionEvent> events)
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var c in level.Clues)
                {
                    if (clues[c.Id] != ClueState.Active) continue;
                    if (c.CompleteWhenPlaced.Count == 0 || !c.CompleteWhenPlaced.All(placed.Contains)) continue;
                    clues[c.Id] = ClueState.Completed;
                    events?.Add(new ClueCompleted(c.Id));
                    foreach (var child in level.Clues.Where(k => k.ParentId == c.Id))
                        if (clues[child.Id] == ClueState.Locked)
                        {
                            clues[child.Id] = ClueState.Active;
                            events?.Add(new ClueActivated(child.Id));
                        }
                    changed = true;
                }
            }
        }

        void EvaluateReactions(List<SessionEvent> events)
        {
            foreach (var actor in level.Actors)
                foreach (var ev in actor.Reactions)
                {
                    var key = ReactionKey(actor.Id, ev.Index);
                    if (firedReactions.Contains(key)) continue;
                    if (ev.WhenPlaced.Count == 0 || !ev.WhenPlaced.All(placed.Contains)) continue;
                    firedReactions.Add(key);
                    ApplyReactionEnd(actor, ev);
                    events.Add(new ReactionStarted(actor.Id, ev.Index));
                }
        }

        void ApplyReactionEnd(ActorDef actor, ReactionEvent ev)
        {
            if (ev.Steps.Count > 0) currentAsset[actor.Id] = ev.Steps[ev.Steps.Count - 1].AssetId; // giữ pose step cuối
        }

        static string ReactionKey(string actorId, int index) => actorId + "#" + index;

        // ---------------- Lưu / khôi phục lượt (GDD §7.1)
        public SessionSnapshot ToSnapshot() => new SessionSnapshot
        {
            LevelId = level.Id,
            LevelVersion = level.Version,
            Lives = Lives,
            State = State,
            Placed = placed.OrderBy(x => x, StringComparer.Ordinal).ToList(),
            FiredReactions = new List<string>(firedReactions),
            Names = new Dictionary<string, string>(names),
        };

        public static LevelSession Restore(LevelDefinition level, LevelLayout layout, SessionSnapshot snap, float missDistance = 120f)
        {
            if (snap == null) throw new ArgumentNullException(nameof(snap));
            if (snap.LevelId != level.Id) throw new ArgumentException($"Snapshot của {snap.LevelId} không dùng được cho {level.Id}");
            var s = new LevelSession(level, layout, snap.Names, missDistance);
            foreach (var id in snap.Placed)
            {
                var a = level.FindActor(id);
                if (a != null && a.Type == ActorType.Movable) s.placed.Add(id);
            }
            s.EvaluateClues(null);
            foreach (var key in snap.FiredReactions)
            {
                var parts = key.Split('#');
                var actor = parts.Length == 2 ? level.FindActor(parts[0]) : null;
                if (actor == null || !int.TryParse(parts[1], out var idx) || idx < 0 || idx >= actor.Reactions.Count) continue;
                s.firedReactions.Add(key);
                s.ApplyReactionEnd(actor, actor.Reactions[idx]);
            }
            s.Lives = Math.Max(0, Math.Min(MaxLives, snap.Lives));
            s.State = s.IsWon ? SessionState.MainReveal : s.Lives == 0 ? SessionState.OutOfLives : snap.State == SessionState.MainReveal ? SessionState.Active : snap.State;
            return s;
        }
    }
}
