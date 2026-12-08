using UnityEngine;
using UnityEngine.InputSystem;

namespace DramaPuzzle.Game.Audio
{
    /// <summary>
    /// Bảng debug âm thanh (phím F9): hiện thông số FMOD Studio đang chạy — parameter của nhạc
    /// (Intensity / Gameplay / LowLives / Popup), âm lượng bus Music (ducking), kênh đang phát, CPU — để demo cho thầy.
    /// </summary>
    public sealed class AudioDebugOverlay : MonoBehaviour
    {
        bool show;
        GUIStyle label, box;

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame) show = !show;
        }

        void OnGUI()
        {
            if (!show || AudioManager.Instance == null) return;
            float k = Screen.width / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 30, richText = true, normal = { textColor = Color.white } };
                box = new GUIStyle(GUI.skin.box);
            }
            var s = AudioManager.Instance.Snapshot();
            string txt =
                "<b>FMOD Studio · Audio debug</b>  (phím F9)\n" +
                $"Nhạc: <b>{s.track}</b>   bus:/Music {(s.musicOn ? "ON" : "<color=#ff6b6b>MUTE</color>")}   bus:/SFX+UI {(s.soundOn ? "ON" : "<color=#ff6b6b>MUTE</color>")}\n" +
                $"Parameter: Intensity <b>{s.intensity:0.00}</b>  Gameplay {s.gameplay:0.0}  LowLives {s.lowLives:0.0}  Popup {s.popup:0.0}\n" +
                $"Bus Music volume {s.busMusicVol:0.00} (ducking)   popup mở: {s.popupDepth}\n" +
                $"Kênh đang phát {s.channelsPlaying}   Event đã nạp {s.loadedSfx}   CPU DSP {s.cpuDsp:0.0}% stream {s.cpuStream:0.0}%";
            GUI.Box(new Rect(20, 20, 1040, 230), GUIContent.none, box);
            GUI.Label(new Rect(36, 28, 1010, 220), txt, label);
        }
    }
}
