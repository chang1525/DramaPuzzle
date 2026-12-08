using UnityEditor;

namespace DramaPuzzle.EditorTools.Content
{
    /// <summary>Mọi ảnh trong Assets/Content/Levels tự thành Sprite, pivot giữa, giữ nguyên chất lượng.</summary>
    public sealed class LevelSpritePostprocessor : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ContentPaths.LevelsRoot + "/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePivot = new UnityEngine.Vector2(0.5f, 0.5f);
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.Uncompressed; // nén ở mốc build Android
            ti.spritePixelsPerUnit = 100;
        }
    }
}
