using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DramaPuzzle.Core.Levels;

namespace DramaPuzzle.Core.Session
{
    /// <summary>Bốc tên ngẫu nhiên theo namePool, không trùng trong level (giống "đảo tên" của Level Tool).</summary>
    public static class NameAssigner
    {
        public static Dictionary<string, string> Assign(LevelDefinition level, Random random)
        {
            var map = new Dictionary<string, string>();
            var used = new HashSet<string>();
            foreach (var a in level.Actors.OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                var pool = PoolOf(a.NamePool).Where(n => !used.Contains(n)).ToList();
                string name;
                if (pool.Count > 0) name = pool[random.Next(pool.Count)];
                else
                {
                    // Kho cạn (rất hiếm): giống Tool, thêm hậu tố số.
                    var baseName = PoolOf(a.NamePool)[0];
                    int i = 2;
                    while (used.Contains($"{baseName} {i}")) i++;
                    name = $"{baseName} {i}";
                }
                used.Add(name);
                map[a.Id] = name;
            }
            return map;
        }

        static string[] PoolOf(NamePool p) => p == NamePool.Male ? NamePools.Male : p == NamePool.Female ? NamePools.Female : NamePools.Neutral;
    }

    public static class TextResolver
    {
        static readonly Regex Token = new Regex(@"\{([^{}]+)\}");

        /// <summary>Thay {M01}/{F02} bằng tên hiển thị; token không có trong map giữ nguyên.</summary>
        public static string Resolve(string text, IReadOnlyDictionary<string, string> names)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return Token.Replace(text, m => names != null && names.TryGetValue(m.Groups[1].Value, out var n) ? n : m.Value);
        }
    }
}
