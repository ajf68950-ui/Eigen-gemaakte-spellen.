using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Alles aan de kant van de speler tijdens een potje: berichten van de
    /// server verwerken, eigen speler, andere spelers (avatars), spectator-
    /// camera, en de HUD bijwerken.
    /// </summary>
    public class ClientGame : MonoBehaviour
    {
        public class RosterEntry
        {
            public ulong Id; public string Name; public int Team; public string Weapon, Character; public bool Bot;
            public int Kills, Deaths, Headshots, DmgDealt, DmgTaken, Ping, Goals; public bool Alive;
        }

        public static ClientGame I { get; private set; }

        public readonly Dictionary<ulong, RosterEntry> Roster = new Dictionary<ulong, RosterEntry>();
        public readonly Dictionary<ulong, Avatar> Avatars = new Dictionary<ulong, Avatar>();
        public string[] TeamNames = { "Team 1", "Team 2" };
        public int[] TeamScores = new int[2];
        public ulong MyId { get; private set; } = ulong.MaxValue;
        public int MyTeam { get; private set; } = Msg.TeamNone;
        public bool Alive => Player != null;
        public int Hp { get; private set; }
        public string ServerName { get; private set; } = "";
        public string MapId { get; private set; } = "";
        public PlayerController Player { get; private set; }
        public Camera Cam { get; private set; }
        public Hud Hud { get; private set; }
        public string AdminPassword;
        public bool IsAdmin => Net.I.IsHost || !string.IsNullOrEmpty(AdminPassword);
        public string WantedWeapon = Settings.LastWeapon;

        // Ronde
        public bool RoundOver { get; private set; }
        public float RoundTimeLeft { get; private set; } = -1;
        public int Winner { get; private set; } = -1;
        public int ScoreLimit { get; private set; }
        public ulong WinnerId { get; private set; } = ulong.MaxValue;   // Overdrive

        // Overdrive
        public int Armor { get; private set; }
        public ArenaView World3D { get; private set; }
        public GoalView Goals { get; private set; }
        readonly float[] _powerUntil = new float[(int)Power.Count];
        public float PowerLeft(Power p) => Mathf.Max(0, _powerUntil[(int)p] - Time.time);
        public bool HasPower(Power p) => Modes.Arena && PowerLeft(p) > 0;
        PowerAura _myAura;
        float _roundSyncAt;

        // Dood / spectator
        public float RespawnAt { get; private set; }
        public string KilledBy { get; private set; } = "";
        ulong _followId;
        bool _freeCam = true;
        float _specYaw, _specPitch = 15f;
        Vector3 _specPos;

        float _serverTimeOffset;
        bool _haveTime;
        float _nextState;
        bool _welcomed;

        public static ClientGame Create(string adminPassword)
        {
            var go = new GameObject("ClientGame");
            var c = go.AddComponent<ClientGame>();
            c.AdminPassword = adminPassword;
            return c;
        }

        void Awake()
        {
            I = this;
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(transform, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.nearClipPlane = 0.03f;
            Cam.fieldOfView = Settings.Fov;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.55f, 0.62f, 0.7f);
            camGo.AddComponent<AudioListener>();
            GraphicsQuality.ApplyCamera(Cam);
            World3D = new GameObject("Overdrive").AddComponent<ArenaView>();
            Goals = GoalView.Create(this);
            Hud = Hud.Create(this);
            Hud.ShowStatus("Verbinden...");
        }

        void OnEnable()
        {
            Net.I.ClientReceived += OnMessage;
            Net.I.ClientDisconnected += OnDisconnected;
        }

        void OnDisable()
        {
            if (Net.I == null) return;
            Net.I.ClientReceived -= OnMessage;
            Net.I.ClientDisconnected -= OnDisconnected;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            foreach (var a in Avatars.Values) if (a != null) Destroy(a.gameObject);
            if (Player != null) Destroy(Player.gameObject);
            if (Hud != null) Destroy(Hud.gameObject);
            if (World3D != null) { World3D.Clear(); Destroy(World3D.gameObject); }
            if (Goals != null) Destroy(Goals.gameObject);
        }

        void OnDisconnected(string reason)
        {
            App.I.ShowMenu(reason);
        }

        public float ServerTime => Time.time + _serverTimeOffset;

        // ------------------------------------------------------------ berichten

        void OnMessage(PacketReader r)
        {
            switch (r.Type)
            {
                case Msg.SWelcome: OnWelcome(r); break;
                case Msg.SRoster: OnRoster(r); break;
                case Msg.SSnap: OnSnap(r); break;
                case Msg.SSpawn: OnSpawn(r); break;
                case Msg.SShot:
                {
                    ulong shooter = r.U64(); var origin = r.V3(); var end = r.V3(); bool hitPlayer = r.B(); string weapon = r.Str();
                    if (Avatars.TryGetValue(shooter, out var a)) a.ShowShot(origin, end, weapon, hitPlayer);
                    break;
                }
                case Msg.SHitMark:
                {
                    bool head = r.B(), killed = r.B(); int dmg = r.I();
                    Hud.HitMarker(head, killed);
                    Sfx.Play2D(head ? Sfx.Headshot : Sfx.Hit, 0.7f);
                    break;
                }
                case Msg.SHurt:
                {
                    Hp = r.U8(); var from = r.V3(); r.I();
                    Hud.Hurt(from);
                    Sfx.Play2D(Sfx.Hurt, 0.6f);
                    break;
                }
                case Msg.SKill: OnKill(r); break;
                case Msg.SAmmo:
                {
                    int mag = r.I(), reserve = r.I(); bool reloading = r.B(); string weapon = r.Str();
                    if (Player != null)
                    {
                        if (Player.WeaponId != weapon) Player.SetWeapon(weapon, mag, reserve);
                        Player.Mag = mag; Player.Reserve = reserve;
                        if (!reloading && Player.ReloadUntil > 0 && mag > 0) Player.ReloadUntil = 0;
                    }
                    break;
                }
                case Msg.SRound:
                {
                    bool over = r.B(); float left = r.F(); TeamScores[0] = r.I(); TeamScores[1] = r.I(); Winner = r.S8(); ScoreLimit = r.I(); WinnerId = r.U64();
                    if (over && !RoundOver) Hud.RoundEnded();
                    RoundOver = over; RoundTimeLeft = left; _roundSyncAt = Time.time;
                    break;
                }
                case Msg.SItems: World3D.ReadAll(r); break;
                case Msg.SItem: World3D.Read(r); break;
                case Msg.SItemGone: World3D.Remove(r.I()); break;
                case Msg.SArena: OnArena(r); break;
                case Msg.SPellets:
                {
                    ulong who = r.U64(); var from = r.V3(); var ends = new Vector3[r.U8()];
                    for (int i = 0; i < ends.Length; i++) ends[i] = r.V3();
                    if (Avatars.TryGetValue(who, out var a) && a != null) a.ShowPellets(from, ends);
                    break;
                }
                case Msg.SRocket:
                {
                    int id = r.I(); ulong who = r.U64(); var pos = r.V3(); var vel = r.V3();
                    Vector3? muzzle = null;
                    if (who == MyId) { if (Player != null) muzzle = Player.MuzzlePosition; }
                    else if (Avatars.TryGetValue(who, out var a) && a != null)
                    {
                        muzzle = a.Muzzle; a.ShowRocketFlash();
                        Sfx.Play(Sfx.Shot("rocket"), pos, 1f);
                    }
                    World3D.AddRocket(id, pos, vel, muzzle);
                    break;
                }
                case Msg.SBoom: { int id = r.I(); World3D.Boom(id, r.V3()); break; }
                case Msg.SPush: if (Player != null) Player.Push(r.V3()); break;
                case Msg.SPickup:
                {
                    var kind = (ItemKind)r.U8(); var def = Items.Get(kind);
                    Sfx.Play2D(def.Weapon != null ? Sfx.TakeWeapon : Sfx.Take, 0.5f);
                    if (def.Weapon != null && Player != null) Player.PickedWeapon(def.Weapon);
                    if (!Items.IsPower(kind)) Hud.PickedUp(def);
                    break;
                }
                case Msg.SAnnounce: OnAnnounce(r); break;
                case Msg.SGoals: Goals.Read(r); break;
                case Msg.SGoalNews: { int team = r.S8(); r.U64(); Hud.GoalNews(r.Str(), team); break; }
                case Msg.SText: Hud.Message(r.Str()); break;
                case Msg.STeamReply:
                {
                    bool ok = r.B(); int team = r.S8(); string msg = r.Str();
                    if (ok)
                    {
                        MyTeam = team;
                        if (team >= 0) { if (Modes.Arena) Hud.ClosePreMatch(); else Hud.OpenWeaponSelect(); }
                        else { Hud.ClosePreMatch(); KillLocalPlayer(); }
                    }
                    if (msg != "") Hud.Message(msg);
                    break;
                }
                case Msg.SAdminReply:
                {
                    bool ok = r.B(); string msg = r.Str(); r.Str(); r.I();
                    Hud.AdminReply(ok, msg);
                    break;
                }
            }
        }

        void OnWelcome(PacketReader r)
        {
            MyId = r.U64(); MapId = r.Str(); ServerName = r.Str();
            TeamNames[0] = r.Str(); TeamNames[1] = r.Str(); r.U8();
            Modes.Current = r.Str();
            World3D.Clear();
            Goals.Clear();
            Armor = 0; System.Array.Clear(_powerUntil, 0, _powerUntil.Length);
            Hud.ShowStatus("Map laden...");
            KillLocalPlayer();
            foreach (var a in Avatars.Values) if (a != null) Destroy(a.gameObject);
            Avatars.Clear();
            var map = World.LoadMap(MapId);
            Hud.MapLoaded();
            _specPos = map.SpectatorStart;
            _specYaw = 0; _specPitch = 15f;
            _freeCam = true;
            Hud.ShowStatus("");
            if (!_welcomed)
            {
                _welcomed = true;
                if (!string.IsNullOrEmpty(AdminPassword) && !Net.I.IsHost)
                {
                    // Ingelogd via het Admin-menu: als spectator meekijken met het adminpaneel open.
                    SendTeam(Msg.TeamSpectator);
                    SendAdmin("login", "", "");
                    Hud.OpenAdmin();
                }
                else if (MyTeam == Msg.TeamNone) Hud.OpenTeamSelect();
            }
        }

        void OnRoster(PacketReader r)
        {
            TeamNames[0] = r.Str(); TeamNames[1] = r.Str(); TeamScores[0] = r.I(); TeamScores[1] = r.I();
            int n = r.U8();
            var seen = new HashSet<ulong>();
            for (int i = 0; i < n; i++)
            {
                var e = new RosterEntry
                {
                    Id = r.U64(), Name = r.Str(), Team = r.S8(), Weapon = r.Str(), Character = r.Str(), Bot = r.B(),
                    Kills = r.I(), Deaths = r.I(), Headshots = r.I(), DmgDealt = r.I(), DmgTaken = r.I(), Ping = r.I(), Alive = r.B(), Goals = r.I(),
                };
                Roster[e.Id] = e;
                seen.Add(e.Id);
                if (e.Id == MyId)
                {
                    if (e.Team != MyTeam) { MyTeam = e.Team; if (e.Team < 0) KillLocalPlayer(); }
                    continue;
                }
                if (e.Team >= 0)
                {
                    if (!Avatars.TryGetValue(e.Id, out var av) || av == null)
                        Avatars[e.Id] = Avatar.Create(e.Id, e.Name, e.Team, e.Character, e.Weapon);
                    else av.UpdateInfo(e.Name, e.Team, e.Character, e.Weapon);
                }
                else RemoveAvatar(e.Id);
            }
            var gone = new List<ulong>();
            foreach (var id in Roster.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { Roster.Remove(id); RemoveAvatar(id); }
        }

        void RemoveAvatar(ulong id)
        {
            if (Avatars.TryGetValue(id, out var a)) { if (a != null) Destroy(a.gameObject); Avatars.Remove(id); }
        }

        void OnSnap(PacketReader r)
        {
            float st = r.F();
            float offset = st - Time.time;
            if (!_haveTime || Mathf.Abs(offset - _serverTimeOffset) > 1f) { _serverTimeOffset = offset; _haveTime = true; }
            else _serverTimeOffset = Mathf.Lerp(_serverTimeOffset, offset, 0.05f);
            int n = r.U8();
            for (int i = 0; i < n; i++)
            {
                ulong id = r.U64(); var pos = r.V3(); float yaw = r.Angle(), pitch = r.Angle(); int flags = r.U8(), hp = r.U8(), power = r.U8();
                var body = r.Body(yaw);
                if (id == MyId) { Hp = hp; continue; }
                if (Avatars.TryGetValue(id, out var a) && a != null) a.Push(st, pos, body, pitch, flags, hp, power);
            }
        }

        void OnSpawn(PacketReader r)
        {
            var pos = r.V3(); float yaw = r.F(); Hp = r.U8(); string weapon = r.Str(); int mag = r.I(), reserve = r.I();
            if (Player == null)
            {
                Player = PlayerController.Create(this, Cam, pos, yaw, CharacterData.Decode(Settings.CharacterCode), weapon);
                Hud.ClosePreMatch();
            }
            else Player.Teleport(pos, yaw);
            Player.SetWeapon(weapon, mag, reserve);
            KilledBy = "";
        }

        void OnArena(PacketReader r)
        {
            Hp = r.U8(); Armor = r.U8(); int seq = r.I(); string weapon = r.Str();
            for (int i = 0; i < _powerUntil.Length; i++) { float left = r.F(); _powerUntil[i] = left > 0 ? Time.time + left : 0; }
            var ammo = new Dictionary<string, int>();
            int n = r.U8();
            for (int i = 0; i < n; i++) { string w = r.Str(); ammo[w] = r.I(); }
            if (Player != null) Player.SetArena(ammo, weapon, seq);
        }

        void OnAnnounce(PacketReader r)
        {
            int sound = r.U8(); var def = Items.Get((ItemKind)r.U8()); ulong who = r.U64(); string text = r.Str();
            if (sound == 2 && who == MyId) text = $"{def.Name}: {def.Info}";
            Hud.Announce(sound, text, def.Color);
            switch (sound)
            {
                case 1: Sfx.Play2D(Sfx.PowerReady, 0.6f); break;
                case 2: Sfx.Play2D(Sfx.PowerTake, who == MyId ? 0.8f : 0.4f); break;
                case 3: Sfx.Play2D(Sfx.Medal, 0.7f); break;
                case 4: Sfx.Play2D(Sfx.Frag, 0.6f); break;
                case 5: Sfx.Play2D(Sfx.LeadTaken, 0.7f); break;
                case 6: Sfx.Play2D(Sfx.LeadLost, 0.6f); break;
            }
        }

        void OnKill(PacketReader r)
        {
            ulong killer = r.U64(), victim = r.U64(); string weapon = r.Str(); bool head = r.B(); float respawn = r.F();
            string kn = NameOf(killer), vn = NameOf(victim);
            Hud.KillFeed(kn, TeamOf(killer), vn, TeamOf(victim), weapon, head, killer == victim);
            if (victim == MyId)
            {
                Vector3 deathPos = Player != null ? Player.transform.position : Cam.transform.position;
                KillLocalPlayer();
                RespawnAt = respawn < 0 ? -1 : Time.time + respawn;    // -1: Laatste Team, pas volgende ronde weer
                KilledBy = killer == victim ? "" : kn;
                _followId = killer != victim ? killer : 0;
                _freeCam = _followId == 0;
                _specPos = deathPos + Vector3.up * 2f;
            }
        }

        public string NameOf(ulong id) => Roster.TryGetValue(id, out var e) ? e.Name : "?";
        public int TeamOf(ulong id) => Roster.TryGetValue(id, out var e) ? e.Team : -1;

        void KillLocalPlayer()
        {
            if (Player == null) return;
            _specPos = Cam.transform.position;
            _specYaw = Player.Yaw; _specPitch = Player.Pitch;
            Armor = 0; System.Array.Clear(_powerUntil, 0, _powerUntil.Length);
            Destroy(Player.gameObject);
            Player = null;
        }

        // ------------------------------------------------------------ versturen

        public void SendTeam(int team) => Net.I.SendToServer(new PacketWriter(Msg.CTeam).S8(team).Str(Settings.TeamNameWish));
        public void SendLoadout(string weapon)
        {
            WantedWeapon = weapon;
            Settings.LastWeapon = weapon;
            Net.I.SendToServer(new PacketWriter(Msg.CLoadout).Str(weapon));
        }
        public void SendFire(int seq, Vector3 origin, Vector3 dir) => Net.I.SendToServer(new PacketWriter(Msg.CFire).I(seq).V3(origin).V3(dir));
        public void SendWeapon(string weapon) => Net.I.SendToServer(new PacketWriter(Msg.CWeapon).Str(weapon));
        public void SendReload() => Net.I.SendToServer(new PacketWriter(Msg.CReload));
        public void SendAdmin(string cmd, string a, string b) =>
            Net.I.SendToServer(new PacketWriter(Msg.CAdmin).Str(AdminPassword ?? "").Str(cmd).Str(a ?? "").Str(b ?? ""));

        // ------------------------------------------------------------ elke frame

        float _connectStarted = -1;

        void Update()
        {
            if (!_welcomed)
            {
                if (_connectStarted < 0) _connectStarted = Time.time;
                if (Time.time - _connectStarted > 15f) App.I.ShowMenu("Geen antwoord van de server. Klopt het IP-adres en staat poort 8832 (UDP) open?");
                return;
            }
            bool menuOpen = Hud.AnyMenuOpen;
            GameInput.Blocked = menuOpen;
            GameInput.LockCursor(!menuOpen);

            if (GameInput.PausePressed)
            {
                if (Hud.MapOpen && !menuOpen) Hud.CloseMap();
                else Hud.TogglePause();
            }
            if (GameInput.MapPressed && !menuOpen) Hud.ToggleMap();
            if (GameInput.TeamMenuPressed && !menuOpen) Hud.OpenTeamSelect();
            if (GameInput.AdminPressed && IsAdmin) Hud.OpenAdmin();
            if (GameInput.FpsTogglePressed) Settings.ShowFps = !Settings.ShowFps;

            if (RoundTimeLeft > 0) RoundTimeLeft = Mathf.Max(0, RoundTimeLeft - Time.deltaTime);

            if (Modes.Arena && Player != null)
            {
                int flags = 0;
                for (int i = 0; i < _powerUntil.Length; i++)
                {
                    if (_powerUntil[i] <= 0) continue;
                    if (Time.time < _powerUntil[i]) flags |= 1 << i;
                    else { _powerUntil[i] = 0; Sfx.Play2D(Sfx.PowerEnd, 0.6f); }
                }
                if (_myAura == null && flags != 0) _myAura = Player.gameObject.AddComponent<PowerAura>();
                if (_myAura != null) _myAura.Set(flags, Player.ThirdPerson);
            }

            float renderTime = ServerTime - Avatar.InterpDelay;
            foreach (var a in Avatars.Values) if (a != null) a.Tick(renderTime);

            if (Player != null && Time.time >= _nextState)
            {
                _nextState = Time.time + 1f / Msg.StateRate;
                int flags = Player.Aiming ? 1 : 0;
                Net.I.SendToServer(new PacketWriter(Msg.CState).V3(Player.transform.position).Angle(Player.Yaw).Angle(Player.Pitch).U8(flags).Body(Player.Body), false);
            }
        }

        void LateUpdate()
        {
            if (Player != null || !_welcomed) return;
            Spectate();
        }

        /// <summary>Meekijken: vrij vliegen of een speler volgen (LMB/RB = volgende, RMB/LB = vorige, spatie/A = vrij).</summary>
        void Spectate()
        {
            float dt = Time.deltaTime;
            var targets = new List<Avatar>();
            foreach (var a in Avatars.Values)
                if (a != null && a.Alive && (Modes.Arena || MyTeam < 0 || a.Team == MyTeam || MyTeam == Msg.TeamNone)) targets.Add(a);
            targets.Sort((x, y) => x.Id.CompareTo(y.Id));

            if (GameInput.FreeCamPressed) _freeCam = !_freeCam;
            if (GameInput.NextTargetPressed || GameInput.PrevTargetPressed)
            {
                _freeCam = false;
                if (targets.Count > 0)
                {
                    int idx = targets.FindIndex(t => t.Id == _followId);
                    idx = GameInput.NextTargetPressed ? (idx + 1) % targets.Count : (idx - 1 + targets.Count) % targets.Count;
                    _followId = targets[idx].Id;
                }
            }

            Avatars.TryGetValue(_followId, out var follow);
            if (!_freeCam && follow != null && follow.Rig.gameObject.activeSelf)
            {
                var rot = Quaternion.Euler(follow.Pitch, follow.Yaw, 0);
                var eye = follow.EyePosition;
                var want = eye + rot * new Vector3(0.45f, 0.25f, -2.4f);
                var d = want - eye;
                if (Physics.SphereCast(eye, 0.2f, d.normalized, out var hit, d.magnitude, ~((1 << 2) | (1 << MapKit.LayerTier2)), QueryTriggerInteraction.Ignore))
                    want = eye + d.normalized * Mathf.Max(0.3f, hit.distance - 0.05f);
                Cam.transform.SetPositionAndRotation(Vector3.Lerp(Cam.transform.position, want, 1f - Mathf.Exp(-12f * dt)), rot);
                _specPos = Cam.transform.position; _specYaw = follow.Yaw; _specPitch = follow.Pitch;
            }
            else
            {
                var look = GameInput.Look(dt, 1f);
                _specYaw += look.x;
                _specPitch = Mathf.Clamp(_specPitch - look.y, -89f, 89f);
                var rot = Quaternion.Euler(_specPitch, _specYaw, 0);
                var mv = GameInput.Move;
                float speed = GameInput.SprintHeld ? 16f : 7f;
                _specPos += (rot * new Vector3(mv.x, 0, mv.y) + Vector3.up * GameInput.UpDown) * speed * dt;
                Cam.transform.SetPositionAndRotation(_specPos, rot);
            }
            Cam.fieldOfView = Settings.Fov;
        }

        public string SpectatorLabel()
        {
            if (Avatars.TryGetValue(_followId, out var a) && a != null && !_freeCam) return "Je volgt " + a.Name;
            return "Vrije camera";
        }
    }
}
