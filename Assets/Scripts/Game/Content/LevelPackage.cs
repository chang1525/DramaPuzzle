using System;
using System.Collections.Generic;
using DramaPuzzle.Core.Levels;
using UnityEngine;

namespace DramaPuzzle.Game.Content
{
    [Serializable]
    public struct ActorSprite
    {
        public string actorId;
        public string assetId;
        public Sprite sprite;
        public Rect nameplate;
    }

    /// <summary>Gói dữ liệu một level do Level Workbench sinh ra; sprite resolve theo level + actor + assetId.</summary>
    public sealed class LevelPackage : ScriptableObject
    {
        public string levelId;
        public Difficulty difficulty;
        public bool difficultyKnown;
        public TextAsset levelJson;
        public TextAsset layoutJson;
        public Sprite background;
        public Sprite ending;
        public List<ActorSprite> sprites = new List<ActorSprite>();

        public Sprite GetSprite(string actorId, string assetId)
        {
            for (int i = 0; i < sprites.Count; i++)
                if (sprites[i].actorId == actorId && string.Equals(sprites[i].assetId, assetId, StringComparison.OrdinalIgnoreCase))
                    return sprites[i].sprite;
            return null;
        }

        /// <summary>Ô tên theo tỷ lệ ảnh, gốc ở góc dưới trái của sprite.</summary>
        public Rect GetNameplate(string actorId, Sprite sprite)
        {
            for (int i = 0; i < sprites.Count; i++)
                if (sprites[i].actorId == actorId && sprites[i].sprite == sprite)
                    return sprites[i].nameplate;
            return default;
        }
    }
}
