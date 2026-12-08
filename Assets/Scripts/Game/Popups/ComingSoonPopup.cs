using System;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>Coming Soon (Figma 343:2): bấm các tab SOON ở thanh điều hướng. Khung 770×846 tại (180, 737,75).</summary>
    public sealed class ComingSoonPopup : PopupBase
    {
        Action onClose;

        public static ComingSoonPopup Build(Transform parent, GameplayArt art, FlowArt flow)
        {
            var go = new GameObject("Popup - Coming Soon", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<ComingSoonPopup>();
            p.CreateUi(art, flow);
            go.SetActive(false);
            return p;
        }

        void CreateUi(GameplayArt art, FlowArt flow)
        {
            BuildFrame(180, 737.75f, 770, 846);
            var c = Content;
            Ui.Box("Art - Panel", c, 0, 64, 720, 782, Palette.Cream, 56f, 6f);
            Header(c, 88, 544, Palette.Pink, "COMING SOON!", 56f);
            CloseButton(c, 650, 24, art, () => onClose?.Invoke());
            Ui.Box("Shape - Item Slot", c, 215, 184, 290, 290, Palette.Lilac, 52f, 5f);
            Ui.ImgCentered("Icon - Lock", c, 360, 340, flow.soonLock);
            var badge = Ui.CenterRect("Badge - Soon", c, 486.6f, 446.6f, 132, 112, -8f);
            Ui.Box("Background", badge, 0, 0, 132, 112, Palette.Hot, 30f, 6f);
            Ui.ImgCentered("Icon - Hourglass", c, 488.6f, 446.8f, flow.soonHourglass);
            Ui.Text("Text", c, "New drama is on the way!\nStay tuned for more.", 360, 514, 720, TextStyles.SemiBold, 46, Palette.Ink, 0f, 1.25f, center: true);
            var ok = Ui.Box("Button - OK", c, 220, 670, 280, 112, Palette.Lime, 56f, 5f, 9f, 0.16f);
            IdlePulse.Attach(Tween.CenterPivot(ok.rectTransform).gameObject, IdlePulse.Primary); // GDD §8.4 motion chờ
            Ui.MakeButton(ok.gameObject, () => onClose?.Invoke(), tapSound: false);
            Ui.Text("Label", ok.transform, "OK", 140, 27.5f, 200, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
        }

        public void Show(Action close) { onClose = close; Open(); }
    }
}
