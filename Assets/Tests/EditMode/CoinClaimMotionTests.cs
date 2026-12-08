using DramaPuzzle.Core.Motion;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    /// <summary>Số liệu đọc trực tiếp từ keyframe Figma 695:2 (nhận 20) và 695:437 (nhận 40).</summary>
    public sealed class CoinClaimMotionTests
    {
        const double Tol = 0.0015;

        // coin: tB, tL, dx, dy (hết đà bung), rot0
        static readonly double[][] Small =
        {
            new[] { 0.08, 0.7, -128.887, -29.089, 20.717 }, new[] { 0.124, 0.774, -72.695, -105.264, 13.338 },
            new[] { 0.168, 0.848, -21.642, -158.962, 2.882 }, new[] { 0.212, 0.922, 64.841, -146.444, 19.805 },
            new[] { 0.256, 0.996, 95.533, -135.92, 24.531 }, new[] { 0.3, 1.07, 130.056, -80.048, -22.148 },
        };

        static readonly double[][] Large =
        {
            new[] { 0.08, 0.7, -270.53, -55.508, 24.753 }, new[] { 0.1, 0.75, -198.85, -104.98, -9.011 },
            new[] { 0.12, 0.8, -197.154, -164.854, 11.976 }, new[] { 0.14, 0.85, -107.967, -139.666, -26.216 },
            new[] { 0.16, 0.9, -65.533, -145.055, 3.023 }, new[] { 0.18, 0.95, -33.067, -214.446, -16.605 },
            new[] { 0.2, 1.0, 14.046, -276.861, -23.574 }, new[] { 0.22, 1.05, 71.03, -153.804, 28.96 },
            new[] { 0.24, 1.1, 112.653, -162.303, 10.019 }, new[] { 0.26, 1.15, 130.569, -108.01, -9.928 },
            new[] { 0.28, 1.2, 147.089, -94.597, 6.668 }, new[] { 0.3, 1.25, 196.457, -69.787, 1.128 },
        };

        static void Check(CoinClaimMotion m, double[][] figma, double toX, double toY)
        {
            Assert.AreEqual(figma.Length, m.CoinCount);
            for (int i = 0; i < figma.Length; i++)
            {
                var c = m.Coins[i]; var f = figma[i];
                Assert.AreEqual(f[0], c.X.StartTime, Tol, $"coin {i} tB");
                Assert.AreEqual(f[1], c.X.EndTime, Tol, $"coin {i} tL");
                Assert.AreEqual(f[2], c.X.ValueAt(1), Tol, $"coin {i} dx");
                Assert.AreEqual(f[3], c.Y.ValueAt(1), Tol, $"coin {i} dy");
                Assert.AreEqual(f[4], c.Rotation.ValueAt(0), Tol, $"coin {i} rot");
                Assert.AreEqual(toX, c.X.LastValue, Tol);
                Assert.AreEqual(toY, c.Y.LastValue, Tol);
            }
        }

        [Test]
        public void Nhan20_KhopFigma()
        {
            var m = CoinClaimMotion.Generate(20, 250, CoinClaimMotion.LetItGoSeed, -472.38, -1712.264);
            Check(m, Small, -472.38, -1712.264);
            Assert.AreEqual(1.9, m.Duration, Tol);
            Assert.AreEqual(250, m.Balance(0.69, out _));
            Assert.AreEqual(253, m.Balance(0.7, out double s)); Assert.AreEqual(1.25, s, Tol);
            Assert.AreEqual(257, m.Balance(0.775, out _));
            Assert.AreEqual(270, m.Balance(1.9, out s)); Assert.AreEqual(1, s, Tol);
            Assert.AreEqual(-5, m.PillRotation.Sample(1.07), Tol);
            Assert.AreEqual(1.32, m.IconScale.Sample(1.07), Tol);
        }

        [Test]
        public void Nhan40_KhopFigma()
        {
            var m = CoinClaimMotion.Generate(40, 250, CoinClaimMotion.ExposeSeed, -461.803, -1502.57);
            Check(m, Large, -461.803, -1502.57);
            Assert.AreEqual(2.0, m.Duration, Tol);
            Assert.AreEqual(290, m.Balance(2.0, out _));
            Assert.AreEqual(-7, m.PillRotation.Sample(1.25), Tol);
        }

        [TestCase(5, 6), TestCase(15, 6), TestCase(20, 6), TestCase(30, 9), TestCase(40, 12), TestCase(50, 15), TestCase(100, 16)]
        public void SoXuTheoTienThuong(int gold, int coins) => Assert.AreEqual(coins, CoinClaimMotion.CountFor(gold));
    }
}
