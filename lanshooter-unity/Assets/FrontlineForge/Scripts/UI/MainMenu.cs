using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace FF
{
    /// <summary>
    /// Hoofdmenu (zelfde knoppen als de Godot-versie): Spelen, Multiplayer,
    /// Admin (met wachtwoord), Karakter, Instellingen, Afsluiten. Op de
    /// achtergrond staat je eigen soldaat in warm licht.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        Canvas _canvas;
        RectTransform _left, _panel;
        Text _message;
        Camera _cam;
        Transform _stage;
        CharacterRig _preview;
        float _spin = 200f;
        bool _adminUnlocked;

        public static MainMenu Create()
        {
            var go = new GameObject("Hoofdmenu");
            DontDestroyOnLoad(go);
            var m = go.AddComponent<MainMenu>();
            m.BuildStage();
            m._canvas = UiKit.CreateCanvas("MenuCanvas", 5);
            m._canvas.transform.SetParent(go.transform, false);
            return m;
        }

        // ------------------------------------------------------------ 3D-achtergrond

        void BuildStage()
        {
            _stage = new GameObject("Podium").transform;
            _stage.SetParent(transform, false);
            _stage.position = new Vector3(0, -500, 0);   // ver weg van maps

            var camGo = new GameObject("MenuCamera");
            camGo.transform.SetParent(_stage, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.07f, 0.06f, 0.055f);
            _cam.fieldOfView = 32f;
            camGo.transform.localPosition = new Vector3(0.95f, 1.3f, 4.6f);   // soldaat rechts in beeld, menu links
            camGo.transform.localRotation = Quaternion.Euler(4f, 180f, 0);
            camGo.AddComponent<AudioListener>();
            GraphicsQuality.ApplyCamera(_cam);

            var floor = new MeshGen();
            floor.Cyl(new Vector3(0, -0.05f, 0), 1.3f, 1.25f, 0.1f, 40);
            floor.Attach(_stage, "Vloer", MatLib.Get("planks"));
            var back = new MeshGen();
            back.Box(new Vector3(0, 2.5f, -2.5f), new Vector3(12, 6, 0.2f));
            back.Attach(_stage, "Muur", MatLib.Get("brick"));

            // Alleen het hoofdlicht werpt schaduw (een puntlicht kost 6 schaduwkaarten; 3 pasten niet in de atlas).
            AddLight(new Vector3(1.6f, 2.6f, 2.2f), new Color(1f, 0.78f, 0.52f), 6f, 8f, Settings.Quality > 0);    // warm hoofdlicht
            AddLight(new Vector3(-2.2f, 1.8f, 1.2f), new Color(0.45f, 0.55f, 0.75f), 2.2f, 7f); // koel randlicht
            AddLight(new Vector3(0f, 3f, -1.6f), new Color(1f, 0.7f, 0.45f), 3f, 5f);            // achter
            RefreshPreview();
        }

        void AddLight(Vector3 pos, Color c, float intensity, float range, bool shadow = false)
        {
            var l = new GameObject("Licht").AddComponent<Light>();
            l.transform.SetParent(_stage, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point;
            l.color = c; l.intensity = intensity; l.range = range;
            l.shadows = shadow ? LightShadows.Hard : LightShadows.None;
        }

        public void RefreshPreview(CharacterData data = null)
        {
            data = data ?? CharacterData.Decode(Settings.CharacterCode);
            if (_preview == null) _preview = CharacterRig.Create(_stage, data, Settings.LastWeapon);
            else _preview.Rebuild(data, Settings.LastWeapon);
            _preview.transform.localRotation = Quaternion.Euler(0, _spin, 0);
        }

        void Update()
        {
            if (_preview != null)
            {
                _spin += Time.deltaTime * 12f;
                _preview.transform.localRotation = Quaternion.Euler(0, _spin, 0);
                _preview.Pitch = Mathf.Sin(Time.time * 0.5f) * 6f;
            }
        }

        void OnEnable() { if (_cam != null) _cam.enabled = true; }
        void OnDisable() { if (_cam != null) _cam.enabled = false; }

        // ------------------------------------------------------------ schermen

        void Reset2D()
        {
            UiKit.Clear(_canvas.transform);
            var root = (RectTransform)_canvas.transform;
            var shade = UiKit.Rect(root, "schaduw", Vector2.zero, new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            UiKit.Panel(shade, new Color(0, 0, 0, 0.45f));
            _left = UiKit.Rect(root, "links", new Vector2(0, 0), new Vector2(0, 1), new Vector2(90, 80), new Vector2(720, -80));
            UiKit.VList(_left, 12);
            var title = UiKit.Label(_left, "FRONTLINE FORGE", 76, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);
            title.GetComponent<LayoutElement>().preferredHeight = 100;
            UiKit.Label(_left, "LAN-shooter · Unity-versie " + Settings.Version, 22, TextAnchor.MiddleLeft, UiKit.Muted);
            _message = UiKit.Label(_left, "", 22, TextAnchor.MiddleLeft, new Color(1f, 0.55f, 0.45f));
            _panel = UiKit.Rect(root, "paneel", new Vector2(0, 0), new Vector2(0, 1), new Vector2(90, 80), new Vector2(720, -330));
            UiKit.VList(_panel, 10);
        }

        public void ShowMain(string message)
        {
            Reset2D();
            _message.text = message ?? "";
            var play = UiKit.Button(_panel, "Spelen", ShowPlay, 70, 32);
            UiKit.Button(_panel, "Multiplayer", ShowMultiplayer, 70, 32);
            UiKit.Button(_panel, "Admin", ShowAdmin, 70, 32);
            UiKit.Button(_panel, "Karakter", ShowCharacter, 70, 32);
            UiKit.Button(_panel, "Instellingen", ShowSettings, 70, 32);
            UiKit.Button(_panel, "Afsluiten", () => App.I.Quit(), 70, 32);
            UiKit.Label(_panel, $"Speler: {Settings.PlayerName}", 22, TextAnchor.MiddleLeft, UiKit.Muted);
            UiKit.Select(play);
            RefreshPreview();
        }

        void ShowPlay()
        {
            Reset2D();
            UiKit.Label(_panel, "Spelen", 40, TextAnchor.MiddleLeft, UiKit.TextColor, FontStyle.Bold);
            int mapIdx = Mathf.Max(0, Array.IndexOf(MapRegistry.Ids, Settings.LastMap));
            Text desc = null;
            UiKit.Stepper(_panel, "Map", () => MapRegistry.NameOf(MapRegistry.Ids[mapIdx]), d =>
            {
                mapIdx = (mapIdx + d + MapRegistry.Ids.Length) % MapRegistry.Ids.Length;
                if (desc != null) desc.text = MapRegistry.DescriptionOf(MapRegistry.Ids[mapIdx]);
            }, 60);
            desc = UiKit.Label(_panel, MapRegistry.DescriptionOf(MapRegistry.Ids[mapIdx]), 20, TextAnchor.UpperLeft, UiKit.Muted);
            desc.GetComponent<LayoutElement>().preferredHeight = 60;
            int modeIdx = Mathf.Max(0, Array.IndexOf(Modes.Ids, Settings.LastMode));
            Text modeDesc = null;
            UiKit.Stepper(_panel, "Modus", () => Modes.NameOf(Modes.Ids[modeIdx]), d =>
            {
                modeIdx = (modeIdx + d + Modes.Ids.Length) % Modes.Ids.Length;
                if (modeDesc != null) modeDesc.text = Modes.DescriptionOf(Modes.Ids[modeIdx]);
            }, 60);
            modeDesc = UiKit.Label(_panel, Modes.DescriptionOf(Modes.Ids[modeIdx]), 20, TextAnchor.UpperLeft, UiKit.Muted);
            modeDesc.GetComponent<LayoutElement>().preferredHeight = 56;
            UiKit.Stepper(_panel, "Bots", () => Settings.SoloBots.ToString(), d => Settings.SoloBots += d, 60);
            var start = UiKit.Button(_panel, "Start", () =>
            {
                Settings.LastMap = MapRegistry.Ids[mapIdx];
                Settings.LastMode = Modes.Ids[modeIdx];
                Settings.Save();
                App.I.StartSolo(MapRegistry.Ids[mapIdx], Settings.SoloBots, Modes.Ids[modeIdx]);
            }, 70, 32);
            UiKit.Label(_panel, $"Je bent zelf de server. Vrienden kunnen meedoen via Multiplayer op {LocalIp()} (poort {Msg.DefaultPort}).", 20, TextAnchor.UpperLeft, UiKit.Muted)
                .GetComponent<LayoutElement>().preferredHeight = 56;
            UiKit.Button(_panel, "Terug", () => ShowMain(null), 56);
            UiKit.Select(start);
        }

        void ShowMultiplayer()
        {
            Reset2D();
            UiKit.Label(_panel, "Multiplayer", 40, TextAnchor.MiddleLeft, UiKit.TextColor, FontStyle.Bold);
            string addr = Settings.LastServer, port = Msg.DefaultPort.ToString();
            bool spectator = false;
            var a = UiKit.Input(_panel, "Server (IP)", addr, v => addr = v, 60);
            UiKit.Input(_panel, "Poort", port, v => port = v, 60);
            UiKit.Stepper(_panel, "Meedoen als", () => spectator ? "Spectator" : "Speler", d => spectator = !spectator, 60);
            UiKit.Button(_panel, "Verbinden", () =>
            {
                Settings.LastServer = addr; Settings.Save();
                App.I.StartJoin(addr, ParsePort(port), spectator, null);
            }, 70, 32);
            UiKit.Label(_panel, "Tip: de server op ZimaOS draait in Docker op poort 8832 (UDP).", 20, TextAnchor.MiddleLeft, UiKit.Muted);
            UiKit.Button(_panel, "Terug", () => ShowMain(null), 56);
            UiKit.Select(a);
        }

        void ShowSettings()
        {
            Reset2D();
            UiKit.Clear(_panel);
            SettingsPanel.Build(_canvas.transform, () => ShowMain(null));
        }

        void ShowCharacter()
        {
            Reset2D();
            UiKit.Clear(_panel);
            CharacterCreator.Build(_canvas.transform, this, () => ShowMain(null));
        }

        // ------------------------------------------------------------ admin

        const string HashKey = "ff.admin.hash", SaltKey = "ff.admin.salt";

        static string Hash(string pass, string salt)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(salt + "|" + pass)));
        }

        void ShowAdmin()
        {
            Reset2D();
            UiKit.Label(_panel, "Admin", 40, TextAnchor.MiddleLeft, UiKit.TextColor, FontStyle.Bold);
            bool hasPass = PlayerPrefs.HasKey(HashKey);
            if (_adminUnlocked) { ShowAdminConnect(); return; }
            if (!hasPass)
            {
                // Eerste keer: zelf een wachtwoord kiezen (alleen op deze pc, gehasht met zout).
                string p1 = "", p2 = "";
                UiKit.Label(_panel, "Kies een admin-wachtwoord voor deze computer.", 22, TextAnchor.MiddleLeft, UiKit.Muted);
                var f = UiKit.Input(_panel, "Wachtwoord", "", v => p1 = v, 60, true);
                UiKit.Input(_panel, "Nog een keer", "", v => p2 = v, 60, true);
                UiKit.Button(_panel, "Opslaan", () =>
                {
                    if (p1.Length < 4) { _message.text = "Minimaal 4 tekens."; return; }
                    if (p1 != p2) { _message.text = "De wachtwoorden zijn niet gelijk."; return; }
                    string salt = Guid.NewGuid().ToString("N");
                    PlayerPrefs.SetString(SaltKey, salt);
                    PlayerPrefs.SetString(HashKey, Hash(p1, salt));
                    PlayerPrefs.Save();
                    _adminUnlocked = true;
                    ShowAdmin();
                }, 64);
                UiKit.Button(_panel, "Terug", () => ShowMain(null), 56);
                UiKit.Select(f);
                return;
            }
            string pass = "";
            var field = UiKit.Input(_panel, "Wachtwoord", "", v => pass = v, 60, true);
            UiKit.Button(_panel, "Inloggen", () =>
            {
                if (Hash(pass, PlayerPrefs.GetString(SaltKey)) == PlayerPrefs.GetString(HashKey)) { _adminUnlocked = true; ShowAdmin(); }
                else _message.text = "Verkeerd wachtwoord.";
            }, 64);
            UiKit.Button(_panel, "Terug", () => ShowMain(null), 56);
            UiKit.Select(field);
        }

        void ShowAdminConnect()
        {
            string addr = Settings.LastServer, port = Msg.DefaultPort.ToString(), serverPass = "";
            UiKit.Label(_panel, "Beheer een server: teamnamen, spelers verplaatsen of kicken, map wisselen, bots, ronde herstarten.", 20, TextAnchor.UpperLeft, UiKit.Muted)
                .GetComponent<LayoutElement>().preferredHeight = 56;
            var a = UiKit.Input(_panel, "Server (IP)", addr, v => addr = v, 60);
            UiKit.Input(_panel, "Poort", port, v => port = v, 60);
            UiKit.Input(_panel, "Server-admin-wachtwoord", "", v => serverPass = v, 60, true);
            UiKit.Button(_panel, "Verbinden als admin", () =>
            {
                Settings.LastServer = addr; Settings.Save();
                App.I.StartJoin(addr, ParsePort(port), true, serverPass);
            }, 64);
            UiKit.Label(_panel, "Het server-wachtwoord zet je in Docker met LANSHOOTER_ADMIN_PASSWORD. Bij 'Spelen' ben je zelf admin (F2 in het spel).", 18, TextAnchor.UpperLeft, UiKit.Muted)
                .GetComponent<LayoutElement>().preferredHeight = 50;
            UiKit.Button(_panel, "Lokaal wachtwoord wissen", () =>
            {
                PlayerPrefs.DeleteKey(HashKey); PlayerPrefs.DeleteKey(SaltKey); _adminUnlocked = false; ShowAdmin();
            }, 50, 22);
            UiKit.Button(_panel, "Terug", () => ShowMain(null), 56);
            UiKit.Select(a);
        }

        static ushort ParsePort(string s) => ushort.TryParse(s, out var p) && p > 0 ? p : Msg.DefaultPort;

        static string LocalIp()
        {
            try
            {
                foreach (var ip in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()))
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(ip)) return ip.ToString();
            }
            catch (Exception) { }
            return "jouw IP-adres";
        }
    }
}
