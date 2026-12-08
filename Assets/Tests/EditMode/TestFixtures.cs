using System.IO;
using UnityEngine;

namespace DramaPuzzle.Tests
{
    internal static class TestFixtures
    {
        public static string Read(string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.dataPath, "Tests/Fixtures", fileName));
        }

        public static string L001 => Read("L001_v1.1.level.json");
        public static string L002 => Read("L002_v1.0.level.json");
    }
}
