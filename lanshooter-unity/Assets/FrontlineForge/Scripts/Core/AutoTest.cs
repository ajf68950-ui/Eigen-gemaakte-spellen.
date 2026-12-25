using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Zelf testen zonder te klikken:
    ///   FrontlineForge.exe -autoplay dagbesteding -mode overdrive -bots 7 -shots C:\map -seconds 60
    /// Start meteen een potje, doet mee, bewaart om de paar seconden een schermafbeelding,
    /// Met -houdingen erbij: test staan, hurken, liggen en leunen (zie HoudingTest).
    /// schrijft fps en stand in het logboek en sluit daarna af. Verandert geen instellingen.
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        public static bool Wanted => Settings.HasFlag("autoplay");

        public static void Run() => new GameObject("AutoTest").AddComponent<AutoTest>();

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            string map = Settings.Arg("autoplay", null, MapRegistry.DefaultMap), dir = Settings.Arg("shots", null, "");
            if (!MapRegistry.IsValid(map)) map = MapRegistry.DefaultMap;
            string mode = Settings.Arg("mode", null, Modes.Team);
            float end = Time.time + Settings.ArgInt("seconds", null, 60);
            if (dir != "") Directory.CreateDirectory(dir);
            App.I.StartSolo(map, Settings.ArgInt("bots", null, 7), mode);
            yield return new WaitForSeconds(3f);
            Shot(dir, "00-start");
            yield return new WaitForSeconds(1f);
            var g = ClientGame.I;
            if (g == null) { Debug.LogError("[Test] Geen spel gestart."); Application.Quit(1); yield break; }
            g.SendTeam(Msg.TeamAuto);
            yield return new WaitForSeconds(1f);
            if (!Modes.Arena) { g.SendLoadout(Weapons.Default); g.Hud.ClosePreMatch(); }
            if (Settings.HasFlag("houdingen")) { yield return HoudingTest.Run(g, dir); Debug.Log("[Test] Klaar."); Application.Quit(); yield break; }
            int n = 1, frames = Time.frameCount; float t = Time.time, worst = 0;
            while (Time.time < end)
            {
                float until = Time.time + 4f;
                while (Time.time < until) { worst = Mathf.Max(worst, Time.unscaledDeltaTime); yield return null; }
                float fps = (Time.frameCount - frames) / (Time.time - t);
                var top = string.Join(", ", g.Roster.Values.OrderByDescending(e => e.Kills).Take(4).Select(e => $"{e.Name} {e.Kills}/{e.Deaths}"));
                Debug.Log($"[Test] {fps:0} fps, traagste frame {worst * 1000f:0} ms, hp {g.Hp}, armor {g.Armor}, wapen {g.Player?.WeaponId ?? "dood"}. {top}");
                if (!Modes.Arena) Debug.Log($"[Test] Stand {g.TeamScores[0]}-{g.TeamScores[1]}. Doelen: " + string.Join(", ", g.Goals.Items.Select(i => $"{i.Kind} team {i.Team} {i.State} {i.Progress:0.0}")));
                frames = Time.frameCount; t = Time.time; worst = 0;
                Shot(dir, n++.ToString("00"));
            }
            Debug.Log("[Test] Klaar.");
            Application.Quit();
        }

        public static void Shot(string dir, string name)
        {
            if (dir != "") ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
        }
    }
}
