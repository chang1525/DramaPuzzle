using System;
using System.Collections;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>
    /// Settings (Figma 337:2 + 8 biến thể 458:5…516): MUSIC / SOUND / VIBRATION bật tắt, lưu vào profile.
    /// Toggle OFF = nền lilac + chữ OFF xám, ON = nền lime + chữ ON trắng, núm trượt sang phải. Toạ độ khung 870×734 tại (130, 791).
    /// </summary>
    public sealed class SettingsPopup : PopupBase
    {
        sealed class Toggle
        {
            public RoundedBox bg; public RectTransform knob; public TextMeshProUGUI on, off; public bool value; public Coroutine anim;
        }

        readonly Toggle[] toggles = new Toggle[3];
        PlayerProfile profile;
        Action onChanged, onClose;

        public static SettingsPopup Build(Transform parent, GameplayArt art, FlowArt flow)
        {
            var go = new GameObject("Popup - Settings", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<SettingsPopup>();
            p.CreateUi(art, flow);
            go.SetActive(false);
            return p;
        }

        void CreateUi(GameplayArt art, FlowArt flow)
        {
            BuildFrame(130, 791, 870, 734);
            var c = Content;
            Ui.Box("Art - Panel", c, 0, 64, 820, 670, Palette.Cream, 56f, 6f);
            Header(c, 189.5f, 441, Palette.Lavender, "SETTINGS");
            CloseButton(c, 750, 24, art, () => onClose?.Invoke());
            Ui.Box("Art - Settings Inset", c, 50, 184, 720, 500, Palette.White, 44f, 5f);

            var rows = new (string label, Sprite icon, float iconX, float iconY, float y0, float labelTop)[]
            {
                ("MUSIC", flow.setMusic, 89.88f, 229f, 229f, 243.5f),
                ("SOUND", flow.setSound, 88f, 389f, 381f, 398.5f),
                ("VIBRATION", flow.setVibrate, 88f, 539.6f, 539f, 553.5f),
            };
            for (int i = 0; i < 3; i++)
            {
                var r = rows[i];
                Ui.Img("Icon", c, r.iconX, r.iconY, r.icon);
                Ui.Text("Label", c, r.label, 196, r.labelTop, 290, TextStyles.Bold, 56, Palette.Ink, 0f, 1.1f).textWrappingMode = TextWrappingModes.NoWrap;
                var t = new Toggle();
                t.bg = Ui.Box("Toggle", c, 491, r.y0, 230, 100, Palette.Lilac, 50f, 5f);
                t.knob = Ui.Img("Knob", c, 504, r.y0 + 13, flow.setKnob).rectTransform;
                t.off = Ui.Text("OFF", c, "OFF", 591, r.y0 + 30, 110, TextStyles.Bold, 40, Palette.NotEnough, 0f, 1f);
                t.on = Ui.Text("ON", c, "ON", 519, r.y0 + 30, 80, TextStyles.Bold, 40, Palette.White, 3.6f, 1f);
                t.off.textWrappingMode = t.on.textWrappingMode = TextWrappingModes.NoWrap;
                int idx = i;
                Hit(c, 491, r.y0, 230, 100, () => Flip(idx), false);
                toggles[i] = t;
            }
            Ui.Box("Divider", c, 90, 351, 640, 4, Palette.Hex(0xD8C5EF), 2f);
            Ui.Box("Divider", c, 90, 506, 640, 4, Palette.Hex(0xD8C5EF), 2f);
        }

        public void Show(PlayerProfile p, Action changed, Action close)
        {
            profile = p; onChanged = changed; onClose = close;
            Apply(0, p.Music, false); Apply(1, p.Sound, false); Apply(2, p.Vibration, false);
            Open();
        }

        void Flip(int i)
        {
            bool v = !toggles[i].value;
            if (i == 0) profile.Music = v; else if (i == 1) profile.Sound = v; else profile.Vibration = v;
            Apply(i, v, true);
            DramaPuzzle.Game.Audio.AudioManager.Play(v ? DramaPuzzle.Game.Audio.Sfx.ToggleOn : DramaPuzzle.Game.Audio.Sfx.ToggleOff);
            onChanged?.Invoke();
            if (i == 2 && v) DramaPuzzle.Game.Audio.Haptics.Light(); // rung thử khi vừa bật
        }

        void Apply(int i, bool on, bool animate)
        {
            var t = toggles[i];
            t.value = on;
            t.bg.Fill = on ? Palette.Lime : Palette.Lilac;
            t.on.gameObject.SetActive(on);
            t.off.gameObject.SetActive(!on);
            float to = on ? 143f : 13f;
            if (t.anim != null) StopCoroutine(t.anim);
            if (animate && gameObject.activeInHierarchy) t.anim = StartCoroutine(Slide(t.knob, to));
            else t.knob.anchoredPosition = new Vector2(491f + to, t.knob.anchoredPosition.y);
        }

        IEnumerator Slide(RectTransform knob, float to)
        {
            float from = knob.anchoredPosition.x - 491f;
            yield return Tween.Run(0.18f, k => knob.anchoredPosition = new Vector2(491f + Mathf.LerpUnclamped(from, to, k), knob.anchoredPosition.y), Tween.OutBack);
        }
    }
}
