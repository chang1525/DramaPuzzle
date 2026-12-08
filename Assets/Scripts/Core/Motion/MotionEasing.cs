using System;
using System.Globalization;

namespace DramaPuzzle.Core.Motion
{
    /// <summary>
    /// Quy đổi mã easing trong motion_spec.json (xuất từ Figma) sang hàm số. Tự viết, không dùng thư viện tween.
    /// L linear · H hold · O EASE_OUT (0,0,.58,1) · I EASE_IN (.42,0,1,1) · IO EASE_IN_AND_OUT (.42,0,.58,1)
    /// · OB EASE_OUT_BACK (.45,1.45,.8,1) · C:x1,y1,x2,y2 cubic-bezier tuỳ chỉnh.
    /// </summary>
    public static class MotionEasing
    {
        public static readonly Func<double, double> Linear = k => k;
        /// <summary>Giữ giá trị cũ tới hết đoạn rồi nhảy (Figma HOLD).</summary>
        public static readonly Func<double, double> Hold = k => k >= 1.0 ? 1.0 : 0.0;
        public static readonly Func<double, double> EaseOut = Bezier(0, 0, 0.58, 1);
        public static readonly Func<double, double> EaseIn = Bezier(0.42, 0, 1, 1);
        public static readonly Func<double, double> EaseInOut = Bezier(0.42, 0, 0.58, 1);
        public static readonly Func<double, double> EaseOutBack = Bezier(0.45, 1.45, 0.8, 1);

        /// <summary>Trả hàm easing cho mã; mã lạ → linear (và <paramref name="known"/> = false).</summary>
        public static Func<double, double> FromCode(string code, out bool known)
        {
            known = true;
            switch (code)
            {
                case null: case "": case "L": return Linear;
                case "H": return Hold;
                case "O": return EaseOut;
                case "I": return EaseIn;
                case "IO": return EaseInOut;
                case "OB": return EaseOutBack;
            }
            if (code.StartsWith("C:", StringComparison.Ordinal))
            {
                var p = code.Substring(2).Split(',');
                if (p.Length == 4 && TryD(p[0], out var x1) && TryD(p[1], out var y1) && TryD(p[2], out var x2) && TryD(p[3], out var y2))
                    return Bezier(x1, y1, x2, y2);
            }
            known = false;
            return Linear;
        }

        public static Func<double, double> FromCode(string code) => FromCode(code, out _);

        static bool TryD(string s, out double v) => double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        /// <summary>cubic-bezier(x1,y1,x2,y2) như CSS/Figma: giải x(u)=k bằng Newton, rơi về chia đôi nếu đạo hàm nhỏ.</summary>
        public static Func<double, double> Bezier(double x1, double y1, double x2, double y2)
        {
            return k =>
            {
                if (k <= 0) return 0; if (k >= 1) return 1;
                double u = k;
                for (int i = 0; i < 8; i++)
                {
                    double x = Curve(u, x1, x2) - k;
                    double dx = Slope(u, x1, x2);
                    if (Math.Abs(x) < 1e-7) return Curve(u, y1, y2);
                    if (Math.Abs(dx) < 1e-6) break;
                    u -= x / dx;
                }
                double lo = 0, hi = 1; u = k;
                for (int i = 0; i < 40; i++)
                {
                    double x = Curve(u, x1, x2);
                    if (Math.Abs(x - k) < 1e-7) break;
                    if (x < k) lo = u; else hi = u;
                    u = (lo + hi) * 0.5;
                }
                return Curve(u, y1, y2);
            };
        }

        static double Curve(double u, double a, double b) => 3 * (1 - u) * (1 - u) * u * a + 3 * (1 - u) * u * u * b + u * u * u;
        static double Slope(double u, double a, double b) => 3 * (1 - u) * (1 - u) * a + 6 * (1 - u) * u * (b - a) + 3 * u * u * (1 - b);
    }
}
