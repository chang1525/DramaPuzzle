namespace DramaPuzzle.Core.Levels
{
    /// <summary>
    /// Board logic 1080×1610 (gốc trên-trái, y xuống) ↔ anchoredPosition của RectTransform anchor/pivot giữa board (GDD §3.3).
    /// </summary>
    public static class BoardCoordinates
    {
        public const float Width = 1080f;
        public const float Height = 1610f;

        public static (float ax, float ay) ToAnchored(BoardPoint p, float boardW, float boardH)
        {
            return ((p.X / Width - 0.5f) * boardW, (0.5f - p.Y / Height) * boardH);
        }

        public static BoardPoint FromAnchored(float ax, float ay, float boardW, float boardH)
        {
            return new BoardPoint((ax / boardW + 0.5f) * Width, (0.5f - ay / boardH) * Height);
        }
    }
}
