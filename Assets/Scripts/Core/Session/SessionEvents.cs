using System.Collections.Generic;

namespace DramaPuzzle.Core.Session
{
    public enum DropResult { Ignored, Miss, Wrong, Correct }
    public enum SessionState { Active, MainReveal, OutOfLives }
    public enum ClueState { Locked, Active, Completed }

    /// <summary>Sự kiện domain để UI/audio phản hồi (GDD §9). Domain state là nguồn thật.</summary>
    public abstract class SessionEvent { }

    public sealed class PlacementCorrect : SessionEvent
    {
        public string ActorId { get; } public bool ByHelp { get; }
        public PlacementCorrect(string actorId, bool byHelp) { ActorId = actorId; ByHelp = byHelp; }
    }

    public sealed class PlacementWrong : SessionEvent
    {
        public string ActorId { get; } public string SlotActorId { get; }
        public PlacementWrong(string actorId, string slotActorId) { ActorId = actorId; SlotActorId = slotActorId; }
    }

    public sealed class DropMissed : SessionEvent
    {
        public string ActorId { get; }
        public DropMissed(string actorId) { ActorId = actorId; }
    }

    public sealed class LivesChanged : SessionEvent
    {
        public int Lives { get; }
        public LivesChanged(int lives) { Lives = lives; }
    }

    public sealed class OutOfLives : SessionEvent { }

    public sealed class ClueActivated : SessionEvent
    {
        public string ClueId { get; }
        public ClueActivated(string clueId) { ClueId = clueId; }
    }

    public sealed class ClueCompleted : SessionEvent
    {
        public string ClueId { get; }
        public ClueCompleted(string clueId) { ClueId = clueId; }
    }

    public sealed class ReactionStarted : SessionEvent
    {
        public string ActorId { get; } public int EventIndex { get; }
        public ReactionStarted(string actorId, int eventIndex) { ActorId = actorId; EventIndex = eventIndex; }
    }

    /// <summary>Đủ mọi Movable: Win đã được ghi nhận, khoá kéo thả, chạy Main Reveal (GDD §2.3).</summary>
    public sealed class MainRevealStarted : SessionEvent { }

    public sealed class DropOutcome
    {
        public DropResult Result { get; }
        /// <summary>ID Movable của slot gần nhất (null nếu hụt/bỏ qua).</summary>
        public string TargetSlot { get; }
        public IReadOnlyList<SessionEvent> Events { get; }
        public DropOutcome(DropResult result, string targetSlot, IReadOnlyList<SessionEvent> events) { Result = result; TargetSlot = targetSlot; Events = events; }
    }

    public sealed class HelpOutcome
    {
        public bool Success { get; }
        public IReadOnlyList<SessionEvent> Events { get; }
        public HelpOutcome(bool success, IReadOnlyList<SessionEvent> events) { Success = success; Events = events; }
    }
}
