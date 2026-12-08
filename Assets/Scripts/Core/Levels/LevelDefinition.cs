using System.Collections.Generic;
using System.Linq;

namespace DramaPuzzle.Core.Levels
{
    public enum ActorType { Movable, Fixed }
    public enum NamePool { Male, Female, Neutral }
    public enum Difficulty { Normal, Medium, Hard, SuperHard }

    /// <summary>Toạ độ board logic 1080×1610, gốc trên-trái, y hướng xuống, là tâm nhân vật.</summary>
    public readonly struct BoardPoint
    {
        public readonly float X;
        public readonly float Y;
        public BoardPoint(float x, float y) { X = x; Y = y; }
        public override string ToString() => $"({X}, {Y})";
    }

    public sealed class ReactionStep
    {
        public string AssetId { get; }
        public float Duration { get; }
        public ReactionStep(string assetId, float duration) { AssetId = assetId; Duration = duration; }
    }

    public sealed class ReactionEvent
    {
        public int Index { get; }
        public IReadOnlyList<string> WhenPlaced { get; }
        public IReadOnlyList<ReactionStep> Steps { get; }
        public string EndAssetId { get; }

        public ReactionEvent(int index, IReadOnlyList<string> whenPlaced, IReadOnlyList<ReactionStep> steps, string endAssetId)
        {
            Index = index; WhenPlaced = whenPlaced; Steps = steps; EndAssetId = endAssetId;
        }
    }

    public sealed class ActorDef
    {
        public string Id { get; }
        public ActorType Type { get; }
        public NamePool NamePool { get; }
        /// <summary>correctPosition với Movable, position với Fixed.</summary>
        public BoardPoint Position { get; }
        public string InitialAssetId { get; }
        public IReadOnlyList<ReactionEvent> Reactions { get; }

        public ActorDef(string id, ActorType type, NamePool namePool, BoardPoint position, string initialAssetId, IReadOnlyList<ReactionEvent> reactions)
        {
            Id = id; Type = type; NamePool = namePool; Position = position; InitialAssetId = initialAssetId; Reactions = reactions;
        }
    }

    public sealed class ClueDef
    {
        public string Id { get; }
        public string ParentId { get; }
        public string Text { get; }
        public bool StartsActive { get; }
        public IReadOnlyList<string> CompleteWhenPlaced { get; }

        public ClueDef(string id, string parentId, string text, bool startsActive, IReadOnlyList<string> completeWhenPlaced)
        {
            Id = id; ParentId = parentId; Text = text; StartsActive = startsActive; CompleteWhenPlaced = completeWhenPlaced;
        }
    }

    public sealed class LevelDefinition
    {
        public string SchemaVersion { get; internal set; }
        public string Id { get; internal set; }
        public int? Number { get; internal set; }
        public string Version { get; internal set; }
        public string DramaHook { get; internal set; }
        public string BackgroundAssetId { get; internal set; }
        public IReadOnlyList<string> StaticAssetIds { get; internal set; }
        public IReadOnlyList<ActorDef> Actors { get; internal set; }
        public IReadOnlyList<ClueDef> Clues { get; internal set; }
        public string RevealText { get; internal set; }
        public IReadOnlyList<string> RevealWhenPlaced { get; internal set; }
        public string EndingImageAssetId { get; internal set; }
        public string EndingText { get; internal set; }
        public string EndingCta { get; internal set; }

        public IEnumerable<ActorDef> Movables => Actors.Where(a => a.Type == ActorType.Movable);

        public ActorDef FindActor(string id)
        {
            for (int i = 0; i < Actors.Count; i++)
                if (Actors[i].Id == id) return Actors[i];
            return null;
        }

        public ClueDef FindClue(string id)
        {
            for (int i = 0; i < Clues.Count; i++)
                if (Clues[i].Id == id) return Clues[i];
            return null;
        }
    }

    public static class DifficultyMapper
    {
        /// <summary>Nhãn Tool (editor.json level.difficultyTarget) → nhóm reward GDD §5.2.</summary>
        public static bool TryFromTool(string label, out Difficulty difficulty)
        {
            switch (label)
            {
                case "EASY": difficulty = Difficulty.Normal; return true;
                case "MEDIUM": difficulty = Difficulty.Medium; return true;
                case "HARD": difficulty = Difficulty.Hard; return true;
                case "SUPER_HARD": difficulty = Difficulty.SuperHard; return true;
                default: difficulty = Difficulty.Normal; return false;
            }
        }
    }
}
