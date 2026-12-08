using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Core.Session;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class NameAssignerTests
    {
        static LevelDefinition L002 => LevelParser.Parse(TestFixtures.L002).Level;

        [Test]
        public void Assign_UsesPoolAndIsUnique()
        {
            var lv = L002;
            var names = NameAssigner.Assign(lv, new System.Random(7));
            Assert.AreEqual(lv.Actors.Count, names.Count);
            Assert.AreEqual(names.Count, names.Values.Distinct().Count());
            foreach (var a in lv.Actors)
            {
                var pool = a.NamePool == NamePool.Male ? NamePools.Male : a.NamePool == NamePool.Female ? NamePools.Female : NamePools.Neutral;
                CollectionAssert.Contains(pool, names[a.Id], a.Id);
            }
        }

        [Test]
        public void Assign_IsDeterministicPerSeed()
        {
            CollectionAssert.AreEqual(NameAssigner.Assign(L002, new System.Random(3)), NameAssigner.Assign(L002, new System.Random(3)));
        }

        [Test]
        public void Resolve_ReplacesKnownTokensOnly()
        {
            var names = new Dictionary<string, string> { { "M01", "Leo" }, { "F02", "Mia" } };
            Assert.AreEqual("Leo saw Mia and {X9}.", TextResolver.Resolve("{M01} saw {F02} and {X9}.", names));
            Assert.AreEqual("", TextResolver.Resolve(null, names));
        }
    }
}
