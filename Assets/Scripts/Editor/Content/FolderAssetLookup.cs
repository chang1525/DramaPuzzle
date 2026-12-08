using System;
using System.IO;
using System.Linq;
using DramaPuzzle.Core.Levels;

namespace DramaPuzzle.EditorTools.Content
{
    /// <summary>Tra art của MỘT level trên đĩa; tên file không phân biệt hoa/thường.</summary>
    public sealed class FolderAssetLookup : IAssetLookup
    {
        readonly string folder;

        public FolderAssetLookup(string levelFolder) { folder = levelFolder; }

        public string FindPng(string subDir, string nameWithoutExt)
        {
            var dir = Path.Combine(folder, subDir);
            if (!Directory.Exists(dir) || string.IsNullOrEmpty(nameWithoutExt)) return null;
            return Directory.GetFiles(dir, "*.png").FirstOrDefault(f =>
                string.Equals(Path.GetFileNameWithoutExtension(f), nameWithoutExt, StringComparison.OrdinalIgnoreCase));
        }

        public string[] EndingFiles()
        {
            var dir = Path.Combine(folder, ContentPaths.EndingDir);
            return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.png").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray() : new string[0];
        }

        public bool HasCharacterSprite(string actorId, string assetId) => FindPng(Path.Combine(ContentPaths.CharactersDir, actorId), assetId) != null;
        public bool HasBackground(string assetId) => FindPng(ContentPaths.BackgroundDir, assetId) != null;
        public int EndingImageCount => EndingFiles().Length;
        public bool HasEndingNamed(string assetId) => FindPng(ContentPaths.EndingDir, assetId) != null;
    }
}
