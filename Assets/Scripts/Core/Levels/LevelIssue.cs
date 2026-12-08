using System.Collections.Generic;
using System.Linq;

namespace DramaPuzzle.Core.Levels
{
    public enum IssueSeverity { Error, Warning }

    public sealed class LevelIssue
    {
        public IssueSeverity Severity { get; }
        public string Code { get; }
        /// <summary>Đường dẫn trong JSON, vd characters[2].reactionEvents[0].steps[1].duration</summary>
        public string Path { get; }
        public string Message { get; }

        public LevelIssue(IssueSeverity severity, string code, string path, string message)
        {
            Severity = severity; Code = code; Path = path; Message = message;
        }

        public static LevelIssue Error(string code, string path, string message) => new LevelIssue(IssueSeverity.Error, code, path, message);
        public static LevelIssue Warning(string code, string path, string message) => new LevelIssue(IssueSeverity.Warning, code, path, message);

        public override string ToString() => $"[{Severity}] {Code} @ {Path}: {Message}";
    }

    public sealed class ParseResult
    {
        public LevelDefinition Level { get; internal set; }
        public List<LevelIssue> Issues { get; } = new List<LevelIssue>();
        public bool HasErrors => Issues.Any(i => i.Severity == IssueSeverity.Error);
    }
}
