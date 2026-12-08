using System;
using System.Linq;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Core.Session;
using DramaPuzzle.Game.Services;

namespace DramaPuzzle.Game.Gameplay
{
    public sealed partial class GameplayScreen
    {
        internal GameTracking Tracking { get; set; }
        internal Func<bool> TrackingModalOpen { get; set; }
        internal (string key, object value)[] TrackingContext { get; private set; }
        internal bool ParsedLevelForTracking { get; private set; }
        internal string TrackingAttemptId { get; private set; }
        AttemptMetrics metrics;
        string trackedSeriesId;
        bool trackedEnd;

        internal void Track(string name, params (string key, object value)[] data) =>
            Tracking?.Record(name, TrackingContext, data);

        void TrackAttempt(StartResult result, string source, string seriesId, bool restored)
        {
            if (Tracking == null || wallet.Profile.Attempt == null) return;
            var attempt = wallet.Profile.Attempt;
            bool resumed = result == StartResult.Resumed;
            metrics = attempt.Metrics ?? (attempt.Metrics = new AttemptMetrics { Partial = resumed });
            if (resumed && !restored) metrics.Partial = true;
            trackedEnd = false;
            TrackingAttemptId = attempt.AttemptId;
            trackedSeriesId = seriesId;
            TrackingContext = new (string, object)[]
            {
                ("attempt_id", attempt.AttemptId), ("level_id", level.Id), ("level_version", level.Version),
                ("level_number", Episode), ("difficulty", package.difficulty), ("series_id", seriesId),
                ("entry_type", attempt.Entry), ("is_replay", wallet.Profile.Completed.Contains(level.Id)),
            };
            Track(resumed ? "level_resume" : "level_start", ("entry_source", source), ("restored", resumed ? (object)restored : null),
                ("character_count", level.Movables.Count()), ("placed_count", PlacedCount()),
                ("lives_left", session.Lives), ("partial_metrics", metrics.Partial));
        }

        int PlacedCount() => level.Movables.Count(m => session.IsPlaced(m.Id));
        long ElapsedMs => (long)((metrics?.ActiveSeconds ?? 0) * 1000);

        void TrackReady()
        {
            if (metrics == null || metrics.Ready) return;
            metrics.Ready = true;
            Track("level_screen_ready");
            PersistAttempt();
        }

        void TrackFirstDrag()
        {
            if (metrics == null || metrics.FirstDrag) return;
            metrics.FirstDrag = true;
            Track("first_drag", ("active_elapsed_ms", ElapsedMs));
            PersistAttempt();
        }

        void TrackDrop(string actor, DropOutcome outcome)
        {
            if (metrics == null || outcome.Result == DropResult.Ignored) return;
            metrics.Drops++;
            if (outcome.Result == DropResult.Miss) metrics.Misses++;
            if (outcome.Result == DropResult.Wrong) metrics.Wrong++;
            if (outcome.Result == DropResult.Correct) metrics.Correct++;
            Track(outcome.Result == DropResult.Miss ? "placement_cancel" : "placement_result",
                ("character_id", actor), ("target_owner_id", outcome.TargetSlot), ("result", outcome.Result),
                ("move_no", metrics.Drops), ("placed_count", PlacedCount()), ("wrong_count", metrics.Wrong),
                ("lives_left", session.Lives), ("active_elapsed_ms", ElapsedMs),
                ("combo", outcome.Result == DropResult.Correct ? (object)combo.Count : null));
            if (outcome.Result == DropResult.Correct && !metrics.FirstCorrect)
            {
                metrics.FirstCorrect = true;
                Track("first_correct", ("character_id", actor), ("active_elapsed_ms", ElapsedMs));
            }
            if (outcome.Events.Any(e => e is OutOfLives)) TrackNoLives();
            TrackDomainEvents(outcome.Events);
        }

        void TrackDomainEvents(System.Collections.Generic.IReadOnlyList<SessionEvent> events)
        {
            foreach (var entry in events)
                switch (entry)
                {
                    case ClueActivated active:
                        Track("clue_unlocked", ("clue_id", active.ClueId), ("placed_count", PlacedCount()));
                        break;
                    case ClueCompleted completed:
                        Track("clue_completed", ("clue_id", completed.ClueId), ("placed_count", PlacedCount()));
                        break;
                    case ReactionStarted reaction:
                        Track("reaction_triggered", ("character_id", reaction.ActorId), ("reaction_index", reaction.EventIndex));
                        break;
                }
        }

        void TrackNoLives() => Track("level_no_lives", ("placed_count", PlacedCount()), ("active_elapsed_ms", ElapsedMs));

        internal void TrackEnd(string result, string reason)
        {
            if (metrics == null || trackedEnd || session == null) return;
            trackedEnd = true;
            var profile = wallet.Profile;
            Track("level_end", ("result", result), ("reason", reason), ("active_elapsed_ms", ElapsedMs),
                ("correct_count", metrics.Correct), ("wrong_count", metrics.Wrong), ("miss_count", metrics.Misses),
                ("help_count", metrics.Helps), ("continue_count", metrics.Continues), ("placed_count", PlacedCount()),
                ("lives_left", session.Lives), ("gold_balance", profile.Gold), ("ticket_balance", profile.Tickets),
                ("character_help_balance", profile.CharacterHints), ("note_help_balance", profile.NoteHints),
                ("partial_metrics", metrics.Partial));
        }

        internal void TrackCheckpoint(string phase)
        {
            if (metrics == null || trackedEnd || session == null) return;
            if (phase == "background") PersistAttempt();
            Track("level_checkpoint", ("phase", phase), ("placed_count", PlacedCount()),
                ("lives_left", session.Lives), ("active_elapsed_ms", ElapsedMs));
        }
    }
}
