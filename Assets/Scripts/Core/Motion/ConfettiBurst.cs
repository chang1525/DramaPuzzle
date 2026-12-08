using System;
using System.Collections.Generic;

namespace DramaPuzzle.Core.Motion
{
    public enum BurstShape { Rect, Star, Ellipse }

    /// <summary>Mảnh mẫu lấy từ pool pháo giấy Feel 03 (637:2): kích thước gốc + màu nền/viền (sRGB 0..1).</summary>
    public readonly struct BurstSource
    {
        public readonly BurstShape Shape;
        public readonly double W, H;
        public readonly uint Fill, Stroke;
        public BurstSource(BurstShape s, double w, double h, uint fill, uint stroke) { Shape = s; W = w; H = h; Fill = fill; Stroke = stroke; }
    }

    /// <summary>Cấu hình một đợt pháo (§8.5.1 thường / §8.5.1a combo 3+), y hệt script Figma Feel 01.</summary>
    public sealed class BurstConfig
    {
        public string Name;
        public BurstShape[] Kinds;
        public double A0, A1, Sp0, Sp1, Hx, Scale, Life0, Life1;
        public bool Combo;
        /// <summary>Seed Park–Miller và mốc t0 (giây Figma) của lượt minh hoạ trong Feel 01.</summary>
        public int Seed;
        public double T0;
        /// <summary>Vị trí bắt đầu trong pool (Rect/Star/Ellipse) — Figma chạy kidx liên tục qua 3 lượt.</summary>
        public int KidxRect, KidxStar, KidxEllipse;
    }

    /// <summary>Một mảnh: hình + màu + 2 bản (back: bay lên sau lưng; front: rơi xuống trước mặt).
    /// Track dùng giờ Figma tuyệt đối (giống Feel 01), toạ độ px tương đối điểm phun, Y hướng xuống, xoay độ ngược chiều kim đồng hồ.</summary>
    public sealed class BurstPiece
    {
        public BurstShape Shape;
        public double W, H, StrokeWeight, Radius, Rot0;
        public double[] Fill, Stroke;
        public bool Deep;
        public double Start, Split, End;
        public MotionLayer Back, Front;
    }

    /// <summary>
    /// §8.5.1 pháo giấy sau lưng — sinh lại đúng thuật toán đã dựng trong Figma (Feel 01 612:6): cùng RNG Park–Miller, cùng thứ tự gọi rnd(),
    /// cùng pool màu, cùng làm tròn keyframe (giờ 3 chữ số, giá trị 2 chữ số), lấy mẫu 0.05 s nội suy tuyến tính.
    /// Vật lý: cản không khí k + vận tốc rơi giới hạn vt; sau đỉnh đung đưa ngang; xoay tắt dần + xoay đều.
    /// </summary>
    public static class ConfettiBurst
    {
        public const double EmitterFraction = 0.32, Dt = 0.05, StrokeWeight = 1.6, CornerRadius = 2;
        public const int StarPoints = 5; public const double StarInner = 0.45;

        const BurstShape R = BurstShape.Rect, S = BurstShape.Star, E = BurstShape.Ellipse;

        /// <summary>Pool theo thứ tự con của Feel 03, mỗi màu lấy lần xuất hiện đầu.</summary>
        public static readonly BurstSource[] Rects =
        {
            new BurstSource(R, 17.087, 31.801, 0xA8E6E2, 0x79A6A3), new BurstSource(R, 19.385, 30.262, 0xB8F2D0, 0x84AE96),
            new BurstSource(R, 12.439, 26.386, 0xFF9EC0, 0xB8728A), new BurstSource(R, 15.254, 23.843, 0xD4F5A8, 0x99B079),
            new BurstSource(R, 19.082, 32.893, 0xE8C8FF, 0xA790B8), new BurstSource(R, 19.2, 24.258, 0xFFB3D1, 0xB88196),
            new BurstSource(R, 16.972, 30.819, 0xB5E8FF, 0x82A7B8), new BurstSource(R, 15.433, 22.904, 0xC9B6FF, 0x9183B8),
            new BurstSource(R, 19.795, 23.829, 0xFFF1A8, 0xB8AE79), new BurstSource(R, 13.852, 32.786, 0xFFC9A8, 0xB89179),
        };
        public static readonly BurstSource[] Stars = { new BurstSource(S, 22.949, 22.949, 0xFFF1A8, 0xB8AE79) };
        public static readonly BurstSource[] Ellipses =
        {
            new BurstSource(E, 14.912, 14.912, 0xFFC9A8, 0xB89179), new BurstSource(E, 13.985, 13.985, 0xA8E6E2, 0x79A6A3),
            new BurstSource(E, 10.296, 10.296, 0xD4F5A8, 0x99B079), new BurstSource(E, 15.667, 15.667, 0xB5E8FF, 0x82A7B8),
            new BurstSource(E, 16.336, 16.336, 0xFFF1A8, 0xB8AE79),
        };

        static readonly BurstShape[] KN = { R, R, S, R, E, R, S, R, E, R, R, S, E, R };
        static readonly BurstShape[] KC = { R, S, R, R, E, R, S, R, R, E, R, S, R, R, E, R, S, R, R, E, R, S, R, R };

        /// <summary>Combo 1 — lượt 1 Feel 01 (Alex, seed 11).</summary>
        public static readonly BurstConfig Normal1 = Normal("normal-1", 11, 0.9, 0, 0, 0);
        /// <summary>Combo 2 — lượt 2 Feel 01 (Sophia Swing, seed 47; pool chạy tiếp sau 14 mảnh lượt 1).</summary>
        public static readonly BurstConfig Normal2 = Normal("normal-2", 47, 1.9, 8, 3, 3);
        /// <summary>Combo 3+ — lượt 3 Feel 01 (Sophia Table, seed 29).</summary>
        public static readonly BurstConfig Combo = new BurstConfig
        {
            Name = "combo", Kinds = KC, A0 = -158, A1 = -22, Sp0 = 900, Sp1 = 1800, Hx = 1.05, Scale = 1.08, Life0 = 1.6, Life1 = 1.78,
            Combo = true, Seed = 29, T0 = 2.95, KidxRect = 16, KidxStar = 6, KidxEllipse = 6,
        };

        static BurstConfig Normal(string name, int seed, double t0, int r, int s, int e) => new BurstConfig
        {
            Name = name, Kinds = KN, A0 = -145, A1 = -35, Sp0 = 850, Sp1 = 1650, Hx = 0.9, Scale = 0.9, Life0 = 1.55, Life1 = 1.8,
            Combo = false, Seed = seed, T0 = t0, KidxRect = r, KidxStar = s, KidxEllipse = e,
        };

        /// <summary>Pháo theo số combo (§8.5.1a): 1 → thường lượt 1, 2 → thường lượt 2, ≥3 → combo.</summary>
        public static BurstConfig ForCombo(int combo) => combo >= 3 ? Combo : combo == 2 ? Normal2 : Normal1;

        sealed class Rng
        {
            long s;
            public Rng(int seed) { s = seed; }
            public double Next() { s = s * 16807 % 2147483647; return (s - 1) / 2147483646.0; }
        }

        static double Lerp(double a, double b, double t) => a + (b - a) * t;
        /// <summary>Number.prototype.toFixed (làm tròn nửa ra xa 0).</summary>
        static double Fix(double v, int digits) => Math.Round(v, digits, MidpointRounding.AwayFromZero);

        static void Pos(double vx0, double vy0, double k, double vt, double t, out double x, out double y)
        {
            double e = 1 - Math.Exp(-k * t);
            x = vx0 / k * e;
            y = vt * t + (vy0 - vt) / k * e;
        }

        /// <summary>Sinh một đợt cho actor có hộp <paramref name="boxW"/>×<paramref name="boxH"/> px (điểm phun: tâm ngang, 32% chiều cao từ đỉnh).</summary>
        public static List<BurstPiece> Generate(BurstConfig c, double boxW, double boxH)
        {
            var rnd = new Rng(c.Seed);
            int kr = c.KidxRect, ks = c.KidxStar, ke = c.KidxEllipse;
            double halfW = boxW / 2 + 6, headTop = boxH * EmitterFraction + 6;
            int n = c.Kinds.Length;
            var bins = new int[n];
            for (int i = 0; i < n; i++) bins[i] = i;
            for (int i = n - 1; i > 0; i--) { int j = (int)Math.Floor(rnd.Next() * (i + 1)); int tmp = bins[i]; bins[i] = bins[j]; bins[j] = tmp; }

            var list = new List<BurstPiece>(n);
            for (int i = 0; i < n; i++)
            {
                var type = c.Kinds[i];
                BurstSource src = type == R ? Rects[kr++ % Rects.Length] : type == S ? Stars[ks++ % Stars.Length] : Ellipses[ke++ % Ellipses.Length];
                double k = type == R ? Lerp(3.4, 5.4, rnd.Next()) : Lerp(2.8, 4.0, rnd.Next());
                double vt = type == R ? Lerp(300, 480, rnd.Next()) : Lerp(460, 600, rnd.Next());
                double vx0 = 0, vy0 = 0, ta = 0; double? ts = null; int tries = 0;
                while (ts == null && tries < 12)
                {
                    tries++;
                    double ang = Lerp(c.A0, c.A1, (bins[i] + 0.15 + rnd.Next() * 0.7) / n) * Math.PI / 180;
                    double sp = Lerp(c.Sp0, c.Sp1, Math.Pow(rnd.Next(), 0.8));
                    vx0 = Math.Cos(ang) * sp * c.Hx; vy0 = Math.Sin(ang) * sp;
                    ta = Math.Log((vt - vy0) / vt) / k;
                    for (double t = 0.02; t <= ta + 0.05; t += 0.01)
                    {
                        Pos(vx0, vy0, k, vt, t, out double qx, out double qy);
                        if (qy < -headTop || Math.Abs(qx) > halfW) { ts = t + 0.02; break; }
                    }
                }
                double tsplit = ts ?? 0; // JS: st + null = st
                double st = c.T0 + rnd.Next() * 0.07;
                double ox = (rnd.Next() - 0.5) * 18, oy = (rnd.Next() - 0.5) * 12;
                double swayA = Lerp(6, 18, rnd.Next()) * (rnd.Next() < 0.5 ? -1 : 1), swayW = Lerp(7, 13, rnd.Next());
                double spin = type == E ? 0 : (rnd.Next() < 0.5 ? -1 : 1) * Lerp(300, 700, rnd.Next());
                double rot0 = (rnd.Next() - 0.5) * 120;
                double life = Lerp(c.Life0, c.Life1, rnd.Next());

                double fvx = vx0, fvy = vy0, fk = k, fvt = vt, fta = ta;
                void P(double t, out double x, out double y, out double r)
                {
                    Pos(fvx, fvy, fk, fvt, t, out x, out y);
                    double fall = Math.Max(0, t - fta);
                    x += ox + swayA * Math.Sin(swayW * fall) * Math.Min(1, fall / 0.3);
                    y += oy;
                    r = spin * (1 - Math.Exp(-2.2 * t)) / 2.2 + spin * 0.35 * t;
                }

                bool deep = c.Combo && type != S && i % 4 == 2;
                var fill = Rgb(src.Fill); var stroke = Rgb(src.Stroke);
                if (deep) { fill = Deep(fill); stroke = Darker(fill); }

                var piece = new BurstPiece
                {
                    Shape = type, W = src.W * c.Scale, H = src.H * c.Scale, StrokeWeight = StrokeWeight * c.Scale,
                    Radius = type == R ? CornerRadius * c.Scale : 0, Rot0 = rot0, Fill = fill, Stroke = stroke, Deep = deep,
                    Start = st, Split = st + tsplit, End = st + life,
                };
                string tag = c.Combo ? "FX - Burst Combo" : "FX - Burst";

                piece.Back = new MotionLayer { Id = $"{c.Name}:{i}:back", Name = tag + " · back" };
                Add(piece.Back, "OPACITY", new[] { 0, st, Fix(st + tsplit, 3) }, new[] { 0.0, 1, 0 }, new[] { null, "H", "H" });
                Sampled(piece.Back, st, 0, tsplit, P);
                Add(piece.Back, "SCALE_XY", new[] { st, Fix(st + 0.12, 3) }, new[] { 0.3, 1 }, new[] { null, "O" });

                piece.Front = new MotionLayer { Id = $"{c.Name}:{i}:front", Name = tag + " · front" };
                Add(piece.Front, "OPACITY", new[] { 0, Fix(st + tsplit, 3), Fix(st + life - 0.25, 3), Fix(st + life, 3) }, new[] { 0.0, 1, 1, 0 }, new[] { null, "H", "L", "I" });
                Sampled(piece.Front, st, tsplit, life, P);
                Add(piece.Front, "SCALE_XY", new[] { st, Fix(st + 0.12, 3) }, new[] { 0.3, 1 }, new[] { null, "O" });

                list.Add(piece);
            }
            return list;
        }

        delegate void PoseFn(double t, out double x, out double y, out double r);

        static void Sampled(MotionLayer l, double st, double t1, double t2, PoseFn p)
        {
            var times = new List<double>();
            for (double t = t1; t < t2 - 1e-6; t += Dt) times.Add(t);
            times.Add(t2);
            int n = times.Count;
            var tt = new double[n]; var xs = new double[n]; var ys = new double[n]; var rs = new double[n]; var ez = new string[n];
            for (int j = 0; j < n; j++)
            {
                p(times[j], out double x, out double y, out double r);
                tt[j] = Fix(st + times[j], 3); xs[j] = Fix(x, 2); ys[j] = Fix(y, 2); rs[j] = Fix(r, 2); ez[j] = j == 0 ? null : "L";
            }
            Add(l, "TRANSLATION_X", tt, xs, ez);
            Add(l, "TRANSLATION_Y", tt, ys, ez);
            Add(l, "ROTATION", tt, rs, ez);
        }

        static void Add(MotionLayer l, string field, double[] t, double[] v, string[] e) => l.Tracks[field] = new MotionTrack(field, t, v, e);

        // ------------------------------------------------------------------ Màu (port rgb2hsl/hsl2rgb của script Figma)
        public static double[] Rgb(uint hex) => new[] { ((hex >> 16) & 0xFF) / 255.0, ((hex >> 8) & 0xFF) / 255.0, (hex & 0xFF) / 255.0 };

        /// <summary>Mảnh đậm combo: S = min(1, S·0.5+0.55), L = max(0.5, L−0.26).</summary>
        public static double[] Deep(double[] c) { ToHsl(c, out double h, out double s, out double l); return FromHsl(h, Math.Min(1, s * 0.5 + 0.55), Math.Max(0.5, l - 0.26)); }
        /// <summary>Viền mảnh đậm: L × 0.72.</summary>
        public static double[] Darker(double[] c) { ToHsl(c, out double h, out double s, out double l); return FromHsl(h, s, l * 0.72); }

        static void ToHsl(double[] c, out double h, out double s, out double l)
        {
            double r = c[0], g = c[1], b = c[2];
            double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
            h = 0; s = 0; l = (mx + mn) / 2;
            if (mx != mn)
            {
                double d = mx - mn;
                s = l > 0.5 ? d / (2 - mx - mn) : d / (mx + mn);
                h = mx == r ? (g - b) / d + (g < b ? 6 : 0) : mx == g ? (b - r) / d + 2 : (r - g) / d + 4;
                h /= 6;
            }
        }

        static double[] FromHsl(double h, double s, double l)
        {
            double F(double n)
            {
                double k = (n + h * 12) % 12, a = s * Math.Min(l, 1 - l);
                return l - a * Math.Max(-1, Math.Min(k - 3, Math.Min(9 - k, 1)));
            }
            return new[] { F(0), F(8), F(4) };
        }
    }
}
