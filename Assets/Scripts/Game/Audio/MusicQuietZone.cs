using UnityEngine;

namespace DramaPuzzle.Game.Audio
{
    /// <summary>Gắn lên một màn/lớp UI: khi nó đang hiện thì nhạc nền nhỏ lại để tiếng hiệu ứng nổi lên.</summary>
    public sealed class MusicQuietZone : MonoBehaviour
    {
        void OnEnable() => AudioManager.Quiet(true);
        void OnDisable() => AudioManager.Quiet(false);
    }
}
