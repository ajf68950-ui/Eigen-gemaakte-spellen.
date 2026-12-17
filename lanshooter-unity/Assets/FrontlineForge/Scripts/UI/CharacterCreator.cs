using System;
using UnityEngine;
using UnityEngine.UI;

namespace FF
{
    /// <summary>Karaktermaker: alle keuzes met pijltjes, live voorbeeld rechts.</summary>
    public static class CharacterCreator
    {
        public static void Build(Transform parent, MainMenu menu, Action onClose)
        {
            var data = CharacterData.Decode(Settings.CharacterCode);
            var box = UiKit.Rect(parent, "Karakter", new Vector2(0, 0), new Vector2(0, 1), new Vector2(90, 60), new Vector2(820, -60));
            UiKit.Panel(box, UiKit.PanelColor);
            UiKit.VList(box, 4, 24);
            UiKit.Label(box, "Karakter", 44, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);

            var values = new Text[CharacterData.Options.Length];
            for (int i = 0; i < CharacterData.Options.Length; i++)
            {
                int idx = i;
                var opt = CharacterData.Options[i];
                values[i] = UiKit.Stepper(box, opt.Label, () => opt.Names[data.Values[idx]], d =>
                {
                    int n = opt.Names.Length;
                    data.Values[idx] = (data.Values[idx] + d + n) % n;
                    menu.RefreshPreview(data);
                }, 46);
            }
            UiKit.Stepper(box, "Camera in het spel", () => Settings.ThirdPerson ? "3e persoon" : "1e persoon", d => Settings.ThirdPerson = !Settings.ThirdPerson, 46);

            var row = UiKit.Row(box, 60, 10);
            UiKit.Button(row, "Willekeurig", () =>
            {
                data = CharacterData.Randomized();
                for (int i = 0; i < values.Length; i++) values[i].text = CharacterData.Options[i].Names[data.Values[i]];
                menu.RefreshPreview(data);
            }, 60, 26);
            var save = UiKit.Button(row, "Opslaan", () =>
            {
                Settings.CharacterCode = data.Encode();
                Settings.Save();
                onClose?.Invoke();
            }, 60, 26);
            UiKit.Button(row, "Terug", () => { menu.RefreshPreview(); onClose?.Invoke(); }, 60, 26);
            UiKit.Select(save);
        }
    }
}
