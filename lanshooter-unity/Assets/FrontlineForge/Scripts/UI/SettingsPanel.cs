using System;
using UnityEngine;
using UnityEngine.UI;

namespace FF
{
    /// <summary>Instellingenscherm (hoofdmenu én in het spel).</summary>
    public static class SettingsPanel
    {
        public static RectTransform Build(Transform parent, Action onClose)
        {
            var box = UiKit.Centered(parent, "Instellingen", new Vector2(880, 1050));
            UiKit.Panel(box, UiKit.PanelColor);
            UiKit.VList(box, 8, 30);
            UiKit.Label(box, "Instellingen", 44, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);

            UiKit.Input(box, "Spelersnaam", Settings.PlayerName, v => Settings.PlayerName = v);
            UiKit.Input(box, "Eigen teamnaam (optioneel)", Settings.TeamNameWish, v => Settings.TeamNameWish = v);
            UiKit.Stepper(box, "Muisgevoeligheid", () => Settings.MouseSensitivity.ToString("0.0"), d => Settings.MouseSensitivity += d * 0.1f);
            UiKit.Stepper(box, "Controllergevoeligheid", () => Settings.PadSensitivity.ToString("0.0"), d => Settings.PadSensitivity += d * 0.1f);
            UiKit.Stepper(box, "Y-as omkeren", () => Settings.InvertY ? "Aan" : "Uit", d => Settings.InvertY = !Settings.InvertY);
            UiKit.Stepper(box, "Camera", () => Settings.ThirdPerson ? "3e persoon" : "1e persoon", d => Settings.ThirdPerson = !Settings.ThirdPerson);
            UiKit.Stepper(box, "Beeldhoek (FOV)", () => Mathf.RoundToInt(Settings.Fov).ToString(), d => Settings.Fov += d * 5f);
            UiKit.Stepper(box, "Grafische kwaliteit", () => GraphicsQuality.Names[Settings.Quality], d =>
            {
                Settings.Quality = (Settings.Quality + d + 3) % 3;
                GraphicsQuality.Apply();
                foreach (var cam in Camera.allCameras) GraphicsQuality.ApplyCamera(cam);
            });
            UiKit.Stepper(box, "Volledig scherm", () => Settings.Fullscreen ? "Aan" : "Uit", d =>
            {
                Settings.Fullscreen = !Settings.Fullscreen;
                GraphicsQuality.Apply();
            });
            UiKit.Stepper(box, "Volume", () => Mathf.RoundToInt(Settings.Volume * 100) + "%", d => Settings.Volume += d * 0.1f);
            UiKit.Stepper(box, "Minimap", () => MapView.CornerNames[Settings.MinimapCorner], d => Settings.MinimapCorner += d);
            UiKit.Stepper(box, "Minimap-grootte", () => MapView.SizeNames[Settings.MinimapSize], d => Settings.MinimapSize += d);
            UiKit.Stepper(box, "Minimap draait mee", () => Settings.MinimapRotate ? "Aan" : "Uit (noord boven)", d => Settings.MinimapRotate = !Settings.MinimapRotate);
            UiKit.Stepper(box, "FPS tonen (F3)", () => Settings.ShowFps ? "Aan" : "Uit", d => Settings.ShowFps = !Settings.ShowFps);
            UiKit.Label(box, "Besturing: WASD, muis, Shift sprint, spatie springen, Ctrl hurken, Z liggen, Q/E leunen, R herladen, V camera, Tab scores, M kaart, B team/wapen.\nController: sticks, RT schieten, LT richten, A springen, B tikken hurken, B vasthouden liggen, LB/RB leunen, X herladen, Y camera, d-pad omlaag kaart.", 20, TextAnchor.UpperLeft, UiKit.Muted).GetComponent<LayoutElement>().preferredHeight = 90;
            var back = UiKit.Button(box, "Opslaan en terug", () => { Settings.Save(); onClose?.Invoke(); });
            UiKit.Select(back);
            return box;
        }
    }
}
