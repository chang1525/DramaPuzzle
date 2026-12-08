using System;
using System.Collections.Generic;

namespace DramaPuzzle.Core.Motion
{
    /// <summary>
    /// Motion nhận xu (Figma section "09 · Nhận xu": 695:2 nhận ít, 695:437 nhận nhiều). Sinh lại đúng thuật toán đã dựng
    /// keyframe trên Figma (Park–Miller, làm tròn 3 số), kèm phản hồi ô xu kiểu C · Jelly.
    /// Toạ độ px Figma, Y hướng xuống, góc dương = ngược chiều kim đồng hồ.
    /// </summary>
    public sealed class CoinClaimMotion
    {
        public const int LetItGoSeed = 17, ExposeSeed = 29;

        public sealed class Coin
        {
            public MotionTrack Opacity, X, Y, Scale, Rotation;
        }

        public sealed class Sparkle
        {
            /// <summary>Lệch tâm so với tâm icon xu ở HUD; cạnh hộp sao.</summary>
            public double OffsetX, OffsetY, Size;
            public MotionTrack Opacity, Scale, Rotation;
        }

        public int CoinCount { get; private set; }
        public double Duration { get; private set; }
        public Coin[] Coins { get; private set; }
        public Sparkle[] Sparkles { get; private set; }
        /// <summary>Scale nút vừa bấm.</summary>
        public MotionTrack Button { get; private set; }
        public MotionTrack IconScale { get; private set; }
        public MotionTrack PillScale { get; private set; }
        public MotionTrack PillRotation { get; private set; }

        double[] hits;
        MotionTrack[] textScales;
        int startGold, amount;

        public static int CountFor(int gold) => Math.Max(6, Math.Min(16, (int)Math.Floor(gold * 0.3 + 0.5)));

        /// <summary>Số đang hiện ở ô xu tại t và scale của con số đó.</summary>
        public int Balance(double t, out double textScale)
        {
            int k = -1;
            while (k + 1 < hits.Length && t >= hits[k + 1]) k++;
            if (k < 0) { textScale = 1; return startGold; }
            textScale = textScales[k].Sample(t);
            return (int)Math.Floor(startGold + (double)amount * (k + 1) / CoinCount + 0.5);
        }

        /// <param name="toX">Tâm icon xu ở HUD trừ tâm icon xu trên nút.</param>
        public static CoinClaimMotion Generate(int gold, int startGold, int seed, double toX, double toY)
        {
            int n = CountFor(gold);
            double u = Math.Max(0, Math.Min(1, (n - 6) / 6.0));
            double rMin = 110 + 40 * u, rMax = 190 + 110 * u, wob = 5 + 2 * u;
            long state = seed;
            Func<double> rnd = () => { state = state * 16807 % 2147483647; return (state - 1) / 2147483646.0; };

            var m = new CoinClaimMotion { CoinCount = n, startGold = startGold, amount = gold, Coins = new Coin[n] };
            double emit = 0.22 / (n - 1);
            var tB = new double[n]; var tP = new double[n]; var tL = new double[n];
            for (int i = 0; i < n; i++) { tB[i] = 0.08 + i * emit; tP[i] = tB[i] + 0.22; tL[i] = tP[i] + 0.4 + i * 0.03; }
            double last = tL[n - 1];

            for (int i = 0; i < n; i++)
            {
                double slot = -168 + 156.0 / (n - 1) * i;
                double ang = (slot + (rnd() - 0.5) * (156.0 / (n - 1)) * 0.8) * Math.PI / 180;
                double rad = rMin + rnd() * (rMax - rMin);
                double dx = Math.Cos(ang) * rad, dy = Math.Sin(ang) * rad * 0.85 - 30;
                double rot0 = (rnd() - 0.5) * 60;
                m.Coins[i] = new Coin
                {
                    Opacity = new Keys().K(0, 0).K(tB[i], 1, "H").K(tL[i], 1).K(tL[i] + 0.01, 0, "H").Track("OPACITY"),
                    X = new Keys().K(tB[i], 0).K(tP[i], dx, "C:0.2,0.65,0.45,1").K(tL[i], toX, "C:0.3,0.45,0.55,1").Track("TRANSLATION_X"),
                    Y = new Keys().K(tB[i], 0).K(tP[i], dy, "C:0.2,0.65,0.45,1").K(tL[i], toY, "C:0.4,0.15,0.7,0.95").Track("TRANSLATION_Y"),
                    Scale = new Keys().K(tB[i], 0.35).K(tP[i], 1.05, "C:0.2,0.8,0.4,1.2").K(tL[i], 0.72, "I").Track("SCALE_XY"),
                    Rotation = new Keys().K(tB[i], rot0).K(tP[i], rot0 * 0.4, "O").K(tL[i], 0, "IO").Track("ROTATION"),
                };
            }

            m.hits = new double[n];
            m.textScales = new MotionTrack[n];
            for (int k = 0; k < n; k++)
            {
                m.hits[k] = R3(tL[k]);
                m.textScales[k] = k == n - 1
                    ? new Keys().K(tL[k], 1.3).K(tL[k] + 0.16, 0.94, "O").K(tL[k] + 0.3, 1, "IO").Track("SCALE_XY")
                    : new Keys().K(tL[k], 1.25).K(tL[k] + 0.1, 1, "O").Track("SCALE_XY");
            }

            m.Button = new Keys().K(0, 1).K(0.07, 0.9, "O").K(0.18, 1.05, "O").K(0.28, 1, "IO").Track("SCALE_XY");

            var icon = new Keys().K(tL[0] - 0.01, 1);
            var rot = new Keys().K(tL[0] - 0.01, 0);
            for (int k = 0; k < n - 1; k++)
            {
                icon.K(tL[k], 1.2, "O").K((tL[k] + tL[k + 1]) / 2, 1.06, "IO");
                rot.K(tL[k], k % 2 == 1 ? 2 : -2, "O");
            }
            m.IconScale = icon.K(last, 1.32, "O").K(last + 0.13, 0.9, "IO").K(last + 0.27, 1.05, "IO").K(last + 0.4, 1, "IO").Track("SCALE_XY");
            m.PillRotation = rot.K(last, -wob, "O").K(last + 0.1, wob * 0.75, "IO").K(last + 0.2, -wob * 0.5, "IO")
                .K(last + 0.3, wob * 0.25, "IO").K(last + 0.4, -wob * 0.1, "IO").K(last + 0.5, 0, "IO").Track("ROTATION");
            m.PillScale = new Keys().K(tL[0] - 0.01, 1).K(tL[0] + 0.05, 1.04, "O").K(last, 1.06, "IO")
                .K(last + 0.1, 1.12, "O").K(last + 0.5, 1, "IO").Track("SCALE_XY");

            var defs = new[] { new[] { 62.0, -46, 34, 0 }, new[] { -46.0, -38, 24, 0.05 }, new[] { 46.0, 50, 20, 0.1 } };
            m.Sparkles = new Sparkle[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                double t0 = last + defs[i][3];
                m.Sparkles[i] = new Sparkle
                {
                    OffsetX = defs[i][0], OffsetY = defs[i][1], Size = defs[i][2],
                    Opacity = new Keys().K(t0, 0).K(t0 + 0.04, 1, "H").K(t0 + 0.35, 1).K(t0 + 0.5, 0, "O").Track("OPACITY"),
                    Scale = new Keys().K(t0, 0.1).K(t0 + 0.18, 1.25, "OB").K(t0 + 0.5, 0.2, "I").Track("SCALE_XY"),
                    Rotation = new Keys().K(t0, 0).K(t0 + 0.5, -50, "O").Track("ROTATION"),
                };
            }

            m.Duration = Math.Ceiling(R3((last + 0.75) * 10)) / 10;
            return m;
        }

        static double R3(double v) => Math.Floor(v * 1000 + 0.5) / 1000;

        sealed class Keys
        {
            readonly List<double> t = new List<double>(), v = new List<double>();
            readonly List<string> e = new List<string>();

            public Keys K(double time, double value, string ease = null)
            {
                t.Add(R3(time)); v.Add(R3(value)); e.Add(ease);
                return this;
            }

            public MotionTrack Track(string field) => new MotionTrack(field, t, v, e);
        }
    }
}
