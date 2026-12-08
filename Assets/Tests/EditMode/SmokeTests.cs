using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class SmokeTests
    {
        [Test]
        public void CoreAssemblyLoads()
        {
            Assert.AreEqual("0.1", DramaPuzzle.Core.CoreInfo.Version);
        }
    }
}
