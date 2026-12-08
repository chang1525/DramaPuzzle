namespace DramaPuzzle.Core.Session
{
    /// <summary>
    /// §8.5.1a combo đặt đúng liên tiếp: mỗi lần tự kéo thả đúng cách lần đúng trước ≤ <see cref="WindowSeconds"/> → combo +1.
    /// Đứt (về 0) khi đặt sai, hết cửa sổ, hoặc đặt bằng Hint. Đồng hồ chỉ chạy khi UI đang dùng được (caller lo pause/popup/quảng cáo/khoá animation).
    /// </summary>
    public sealed class ComboCounter
    {
        public const double WindowSeconds = 7.0;

        public int Count { get; private set; }
        /// <summary>Giây đã trôi (tính theo đồng hồ có pause) kể từ lần đặt đúng gần nhất.</summary>
        public double SinceLast { get; private set; }

        public void Tick(double dt)
        {
            if (Count == 0 || dt <= 0) return;
            SinceLast += dt;
            if (SinceLast > WindowSeconds) Break();
        }

        /// <summary>Người chơi tự đặt đúng: trả số combo của lượt này (1, 2, 3…).</summary>
        public int RegisterCorrect()
        {
            if (Count > 0 && SinceLast > WindowSeconds) Count = 0;
            Count++;
            SinceLast = 0;
            return Count;
        }

        public void Break() { Count = 0; SinceLast = 0; }
    }
}
