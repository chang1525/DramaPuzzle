using DramaPuzzle.Core.Levels;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class BoardCoordinatesTests
    {
        [Test]
        public void ToAnchored_CenterIsZero()
        {
            var (ax, ay) = BoardCoordinates.ToAnchored(new BoardPoint(540, 805), 1080, 1610);
            Assert.AreEqual(0f, ax, 1e-4); Assert.AreEqual(0f, ay, 1e-4);
            (ax, ay) = BoardCoordinates.ToAnchored(new BoardPoint(0, 0), 1080, 1610);
            Assert.AreEqual(-540f, ax, 1e-4); Assert.AreEqual(805f, ay, 1e-4);
        }

        [Test]
        public void ToAnchored_ScalesWithBoardSize()
        {
            var (ax, ay) = BoardCoordinates.ToAnchored(new BoardPoint(1080, 1610), 540, 805);
            Assert.AreEqual(270f, ax, 1e-4); Assert.AreEqual(-402.5f, ay, 1e-4);
        }

        [Test]
        public void RoundTrip()
        {
            var p = new BoardPoint(888.632f, 1057.512f);
            var (ax, ay) = BoardCoordinates.ToAnchored(p, 1080, 1610);
            var back = BoardCoordinates.FromAnchored(ax, ay, 1080, 1610);
            Assert.AreEqual(p.X, back.X, 1e-3); Assert.AreEqual(p.Y, back.Y, 1e-3);
        }
    }
}
