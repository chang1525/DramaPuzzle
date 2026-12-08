using System.IO;
using DramaPuzzle.Game.Save;
using UnityEditor;
using UnityEngine;

namespace DramaPuzzle.Editor.Game
{
    /// <summary>Menu dev: xoá save để chơi lại từ đầu (150 Gold, 5 vé, mở Level 1) — dùng trước buổi demo.</summary>
    public static class ProfileMenu
    {
        [MenuItem("Drama Puzzle/Reset Profile (xoá save)")]
        public static void Reset()
        {
            var path = Path.Combine(Application.persistentDataPath, ProfileStore.FileName);
            if (!File.Exists(path)) { Debug.Log("[Profile] Chưa có file save: " + path); return; }
            if (!EditorUtility.DisplayDialog("Reset Profile", "Xoá save tại:\n" + path + "\n(bản sao lưu .bak được giữ lại)", "Xoá", "Huỷ")) return;
            File.Copy(path, path + ".bak", true);
            File.Delete(path);
            Debug.Log("[Profile] Đã xoá save (bản sao lưu: " + path + ".bak)");
        }
    }
}
