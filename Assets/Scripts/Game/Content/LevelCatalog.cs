using System;
using System.Collections.Generic;
using UnityEngine;

namespace DramaPuzzle.Game.Content
{
    [Serializable]
    public sealed class CatalogEntry
    {
        public string levelId;
        public LevelPackage package;
        /// <summary>Có nội dung chơi được ở bản này; false = hiện ở Main nhưng khoá, bấm không chơi được.</summary>
        public bool playable;
        /// <summary>Câu giới thiệu tập ở Main (tiếng Anh, tối đa 2 dòng ở Fredoka SemiBold 46 / 912px). Claude viết cho từng level (thiết kế §5.7).</summary>
        [TextArea(1, 3)] public string teaser;
        /// <summary>Hall of Shame (GDD §2.6): actor trên ảnh (theo ID, không theo tên), cờ "không ai hãm", câu tội danh/verdict (tiếng Anh, 1 dòng).</summary>
        [Header("Hall of Shame")] public string shameActorId;
        public bool shameInnocent;
        public string shameLine;
    }

    /// <summary>Thứ tự episode; EP.n = entries[n-1].</summary>
    public sealed class LevelCatalog : ScriptableObject
    {
        public List<CatalogEntry> entries = new List<CatalogEntry>();
    }
}
