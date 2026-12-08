using System;
using System.Collections.Generic;

namespace DramaPuzzle.Core.Motion
{
    /// <summary>
    /// Một track keyframe (một field của một layer). Ngữ nghĩa Figma: easing của keyframe i áp cho đoạn ĐI TỚI keyframe i;
    /// trước kf đầu giữ giá trị đầu, sau kf cuối giữ giá trị cuối. Keyframe trùng thời điểm: lấy cái sau cùng.
    /// </summary>
    public sealed class MotionTrack
    {
        readonly double[] times;
        readonly double[] values;
        readonly Func<double, double>[] eases;

        public string Field { get; }
        public int Count => times.Length;
        public double StartTime => times[0];
        public double EndTime => times[times.Length - 1];
        public double TimeAt(int i) => times[i];
        public double ValueAt(int i) => values[i];
        public double FirstValue => values[0];
        public double LastValue => values[values.Length - 1];

        public MotionTrack(string field, IList<double> t, IList<double> v, IList<string> easing)
        {
            if (t == null || v == null || t.Count == 0 || t.Count != v.Count) throw new ArgumentException("Track rỗng hoặc lệch số phần tử");
            Field = field;
            times = new double[t.Count]; values = new double[t.Count]; eases = new Func<double, double>[t.Count];
            for (int i = 0; i < t.Count; i++)
            {
                times[i] = t[i]; values[i] = v[i];
                eases[i] = MotionEasing.FromCode(easing != null && i < easing.Count ? easing[i] : null);
                if (i > 0 && times[i] < times[i - 1]) throw new ArgumentException($"Track {field}: thời gian không tăng dần tại {i}");
            }
        }

        MotionTrack(string field, double[] t, double[] v, Func<double, double>[] e) { Field = field; times = t; values = v; eases = e; }

        public double Sample(double t)
        {
            int n = times.Length;
            if (t <= times[0]) return values[0];
            if (t >= times[n - 1]) return values[n - 1];
            int i = 1;
            while (i < n && times[i] <= t) i++;
            // i: keyframe đầu tiên có time > t → keyframe trùng giờ lấy cái sau cùng
            if (i >= n) return values[n - 1];
            double t0 = times[i - 1], t1 = times[i];
            if (t1 - t0 < 1e-9) return values[i];
            double k = (t - t0) / (t1 - t0);
            return values[i - 1] + (values[i] - values[i - 1]) * eases[i](k);
        }

        /// <summary>Bản sao thay mọi giá trị bằng <paramref name="from"/> (giá trị khởi đầu Figma) bởi <paramref name="to"/> — dùng để
        /// chạy cùng đường cong nhưng xuất phát từ vị trí thật trong game (vd chỗ người chơi thả tay).</summary>
        public MotionTrack WithValueReplaced(double from, double to)
        {
            var v = (double[])values.Clone();
            for (int i = 0; i < v.Length; i++) if (Math.Abs(v[i] - from) < 1e-6) v[i] = to;
            return new MotionTrack(Field, times, v, eases);
        }
    }
}
