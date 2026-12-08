using DramaPuzzle.Game.Audio;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>
    /// Notification and dim layers above the gameplay screen during the entry timeline.
    /// </summary>
    public sealed class EnterBanner : MonoBehaviour
    {
        TextMeshProUGUI title;
        bool notified;

        internal RectTransform Dim { get; private set; }
        internal RectTransform Banner { get; private set; }

        public static EnterBanner Build(Transform parent)
        {
            var root = Ui.Stretch("Enter Banner", parent);
            var b = root.gameObject.AddComponent<EnterBanner>();
            b.Create(root);
            return b;
        }

        void Create(RectTransform root)
        {
            Dim = Ui.Stretch("Overlay - Dim (fade)", root);
            var dimImage = Dim.gameObject.AddComponent<Image>();
            dimImage.color = Palette.Overlay;
            dimImage.raycastTarget = false;
            Banner = Ui.CenterRect("Notification Banner", root, 540f, 115f, 960f, 150f);
            Ui.Box("Background", Banner, 0, 0, 960, 150, Palette.White, 44f, 5f);
            Ui.Box("App Icon", Banner, 28, 27, 96, 96, Palette.Hot, 28f, 5f);
            Ui.Text("Icon Mark", Banner, "!", 68, 36.5f, 40, TextStyles.Bold, 64, Palette.White, 0f, 1f);
            title = Ui.Text("Title", Banner, "EP.01 · New drama!", 150, 26, 780, TextStyles.Bold, 42, Palette.Ink, 0f, 1f);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            var msg = Ui.Text("Message", Banner, "Fresh gossip just dropped. Check your notes!", 150, 80, 780, TextStyles.SemiBold, 34, Palette.Hex(0x7A605C), 0f, 1f);
            msg.textWrappingMode = TextWrappingModes.NoWrap;
            Hide();
        }

        internal void Prepare(int episode)
        {
            title.text = $"EP.{episode:00} · New drama!";
            notified = false;
            Dim.gameObject.SetActive(false);
            gameObject.SetActive(true);
        }

        internal void ShowDim() => Dim.gameObject.SetActive(true);

        internal void Notify(float time)
        {
            if (notified || time < 0.2f) return;
            notified = true;
            AudioManager.Play(Sfx.Notification);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
