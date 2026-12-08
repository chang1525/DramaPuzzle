using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>Episode Locked (Figma 519:2), opened from a locked episode on Main.</summary>
    public sealed class EpisodeLockedPopup : PopupBase
    {
        const string UnlockMessage = "Complete the previous episode\nto unlock this one.";
        const string UnavailableMessage = "This episode isn’t\navailable yet.";

        TextMeshProUGUI message;

        public static EpisodeLockedPopup Build(Transform parent, GameplayArt art, FlowArt flow)
        {
            var root = Ui.Stretch("Popup - Episode Locked", parent);
            var popup = root.gameObject.AddComponent<EpisodeLockedPopup>();
            popup.CreateUi(art, flow);
            root.gameObject.SetActive(false);
            return popup;
        }

        void CreateUi(GameplayArt art, FlowArt flow)
        {
            BuildFrame(180f, 737.75f, 770f, 846f, closeOnDim: true);
            var panel = Ui.Box("Art - Panel", Content, 0f, 64f, 720f, 782f, Palette.Cream, 56f, 6f);
            panel.raycastTarget = true;
            Header(Content, 88f, 544f, Palette.Pink, "EPISODE LOCKED", 56f);
            CloseButton(Content, 650f, 24f, art, Close);
            Ui.Box("Shape - Item Slot", Content, 215f, 184f, 290f, 290f, Palette.Lilac, 52f, 5f);
            Ui.ImgCentered("Icon - Lock", Content, 360f, 329f, flow.soonLock);
            message = Ui.Text("Text - Unlock Requirement", Content, UnlockMessage, 360f, 514f, 720f,
                TextStyles.SemiBold, 46f, Palette.Ink, 0f, 1.25f, center: true);
            message.textWrappingMode = TextWrappingModes.NoWrap;

            var ok = Ui.Box("Button - OK", Content, 220f, 670f, 280f, 112f, Palette.Lime, 56f, 5f, 9f, 0.16f);
            IdlePulse.Attach(Tween.CenterPivot(ok.rectTransform).gameObject, IdlePulse.Primary); // GDD §8.4 motion chờ
            Ui.MakeButton(ok.gameObject, Close, tapSound: false);
            Ui.Text("Label", ok.transform, "OK", 140f, 27.5f, 200f, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
        }

        public void Show(bool hasPlayableLevel)
        {
            if (IsOpen) return;
            message.text = hasPlayableLevel ? UnlockMessage : UnavailableMessage;
            Open();
        }
    }
}
