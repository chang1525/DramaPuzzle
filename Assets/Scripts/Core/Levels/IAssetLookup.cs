namespace DramaPuzzle.Core.Levels
{
    /// <summary>Hỏi xem art của level có đủ không (resolve theo level + ID, không lẫn giữa level).</summary>
    public interface IAssetLookup
    {
        bool HasCharacterSprite(string actorId, string assetId);
        bool HasBackground(string assetId);
        /// <summary>Số ảnh trong folder "Ending Image" của level.</summary>
        int EndingImageCount { get; }
        bool HasEndingNamed(string assetId);
    }
}
