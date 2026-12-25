using UnityEngine;

namespace FF
{
    /// <summary>
    /// Startpunt van het hele spel. Er staat niks in de scene: alles wordt in
    /// code gemaakt. Op een dedicated server (Linux/Docker, -batchmode of
    /// -server) start meteen de server; anders het hoofdmenu.
    ///
    /// Serveropties (commandoregel of omgevingsvariabele, zie README):
    ///   -port 8832        LANSHOOTER_PORT
    ///   -map dagbesteding LANSHOOTER_MAP
    ///   -mode team        LANSHOOTER_MODE   (team, redding, vlag, zones, laatste of overdrive)
    ///   -bots 0           LANSHOOTER_BOTS
    ///   -name "..."       LANSHOOTER_NAME
    ///   -adminpass ...    LANSHOOTER_ADMIN_PASSWORD
    ///   -team1 / -team2   LANSHOOTER_TEAM1 / LANSHOOTER_TEAM2
    /// </summary>
    public class App : MonoBehaviour
    {
        public static App I { get; private set; }
        public static bool Headless => Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

        MainMenu _menu;
        ClientGame _client;
        ServerGame _server;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("FrontlineForge");
            DontDestroyOnLoad(go);
            I = go.AddComponent<App>();
        }

        void Start()
        {
            Application.runInBackground = true;
            Net.Create();
#if UNITY_SERVER
            bool dedicated = true;
#else
            bool dedicated = Headless || Settings.HasFlag("server");
#endif
            if (dedicated) StartDedicated();
            else
            {
                AudioListener.volume = Settings.Volume;
                GraphicsQuality.Apply();
                ShowMenu(null);
                if (AutoTest.Wanted) AutoTest.Run();
            }
        }

        void Update() => GameInput.Update();

        // ------------------------------------------------------------ server

        void StartDedicated()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            ushort port = (ushort)Settings.ArgInt("port", "LANSHOOTER_PORT", Msg.DefaultPort);
            string map = Settings.Arg("map", "LANSHOOTER_MAP", MapRegistry.DefaultMap);
            string mode = Settings.Arg("mode", "LANSHOOTER_MODE", Modes.Team).ToLowerInvariant();
            int bots = Settings.ArgInt("bots", "LANSHOOTER_BOTS", 0);
            Debug.Log($"[Server] {Settings.GameName} {Settings.Version} start: poort {port}, map {map}, modus {mode}, bots {bots}");
            if (!Net.I.StartServer(port))
            {
                Debug.LogError("[Server] Kon niet starten op poort " + port);
                Application.Quit(1);
                return;
            }
            _server = ServerGame.Create(map, true, bots, mode);
            _server.SetBots(bots);
        }

        // ------------------------------------------------------------ menu en spel

        public void ShowMenu(string message)
        {
            if (_client != null) { Destroy(_client.gameObject); _client = null; }
            if (_server != null) { Destroy(_server.gameObject); _server = null; }
            Net.I.Stop();
            World.Unload();
            Modes.Current = Modes.Team;
            GameInput.Blocked = false;
            GameInput.LockCursor(false);
            if (_menu == null) _menu = MainMenu.Create();
            _menu.gameObject.SetActive(true);
            _menu.ShowMain(message);
        }

        Net.ConnectInfo Me(bool spectator) => new Net.ConnectInfo
        {
            Name = Settings.PlayerName, Spectator = spectator, TeamNameWish = Settings.TeamNameWish,
            Character = Settings.CharacterCode, Version = Settings.Version,
        };

        /// <summary>"Spelen": zelf hosten. Vrienden kunnen meedoen via jouw IP en poort 8832.</summary>
        public void StartSolo(string map, int bots, string mode = Modes.Team)
        {
            HideMenu();
            // Volgorde: eerst server en client klaarzetten, dan het netwerk starten
            // (de host "verbindt" meteen met zichzelf).
            _client = ClientGame.Create(null);
            _server = ServerGame.Create(map, false, bots, mode);
            _server.SetBots(bots);
            if (!Net.I.StartHost(Msg.DefaultPort, Me(false)))
                ShowMenu("Kon het spel niet starten (is poort 8832 al in gebruik?).");
        }

        /// <summary>"Multiplayer": meedoen op een server.</summary>
        public void StartJoin(string address, ushort port, bool spectator, string adminPassword)
        {
            HideMenu();
            _client = ClientGame.Create(adminPassword);
            if (!Net.I.StartClient(address, port, Me(spectator)))
            {
                ShowMenu("Server niet gevonden: " + address);
            }
        }

        void HideMenu()
        {
            if (_menu != null) _menu.gameObject.SetActive(false);
        }

        public void Quit()
        {
            Settings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
