using DramaPuzzle.Core.Levels;
using DramaPuzzle.Game.Content;
using UnityEngine;

namespace DramaPuzzle.Game.Board
{
    /// <summary>
    /// Chơi thử từ Level Workbench. P0: khi Play chỉ dựng board như lúc bắt đầu lượt (Fixed trên board, Movable ẩn).
    /// Gameplay thật (khay, kéo thả) nối vào ở P2.
    /// </summary>
    public sealed class WorkbenchPlayTest : MonoBehaviour
    {
        public LevelPackage package;
        public BoardView board;

        void Start()
        {
            if (package == null || board == null || package.levelJson == null) return;
            var parsed = LevelParser.Parse(package.levelJson.text);
            if (parsed.Level == null)
            {
                Debug.LogError($"[PlayTest] {package.levelId} lỗi dữ liệu: {string.Join("; ", parsed.Issues)}");
                return;
            }
            var layout = package.layoutJson != null ? LayoutSerializer.FromJson(package.layoutJson.text) : null;
            board.Show(parsed.Level, layout, package, null, showMovablesAtSlots: false);
            Debug.Log($"[PlayTest] Đã dựng {package.levelId}");
        }
    }
}
