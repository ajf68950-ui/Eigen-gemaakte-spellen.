using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// De baas van een potje (server-authoritative), overgezet van game.gd en
    /// combat.gd uit de Godot-versie: teams (max 12 per team), spectators,
    /// wapenkeuze, schieten met terugspoelen voor ping, schade, headshots,
    /// kills, statistieken, rondes (Team Deathmatch) en admin-commando's.
    /// Draait op de dedicated server (Docker) en bij "Spelen" als host.
    /// </summary>
    public class ServerGame : MonoBehaviour
    {
        public const float RespawnTime = 5f;        // GOK, zelfde als Godot
        public const bool FriendlyFire = false;     // GOK: eigen team raken doet niks
        const float HistoryTime = 0.5f;             // zoveel seconden posities bewaren voor terugspoelen
        const float InterpDelay = 0.1f;             // clients tonen anderen 0,1 s in het verleden
        const float RoundEndPause = 12f;
        const ulong BotIdBase = 1_000_000;

        public static ServerGame I { get; private set; }

        public class SPlayer
        {
            public ulong Id; public string Name; public int Team = Msg.TeamNone; public string Weapon = Weapons.Default;
            public string Character = ""; public bool Bot;
            public int Hp; public bool Alive; public Vector3 Pos; public float Yaw, Pitch; public bool Crouch, Aim;
            public int Mag, Reserve; public float NextFire, ReloadEnd = -1, RespawnAt = -1, SpawnTime;
            public bool ChoseWeapon;
            public int Kills, Deaths, Headshots, DmgDealt, DmgTaken;
            public readonly List<(float t, Vector3 p, bool c)> History = new List<(float, Vector3, bool)>();
            public BotBrain Brain;
            public float LastStateTime;
        }

        public class BotBrain
        {
            public Vector3 Target; public float NextThink, NextShot, SeenSince = -1; public ulong Enemy; public float Strafe;
        }

        public readonly Dictionary<ulong, SPlayer> Players = new Dictionary<ulong, SPlayer>();
        public string[] TeamNames = { "Team 1", "Team 2" };
        public int[] TeamScores = new int[2];
        public string MapId { get; private set; }
        public MapBase Map { get; private set; }
        public bool Dedicated { get; private set; }
        public string ServerName = "Frontline Forge server";
        public int TimeLimit = 600;       // seconden (GOK)
        public int ScoreLimit = 50;       // kills (GOK)
        public int WantedBots;
        string _adminPassword = "";

        bool _roundOver;
        float _roundEndsAt, _nextRoundAt;
        int _winner = -1;
        float _nextSnap, _nextRoster, _nextRoundSync;
        bool _rosterDirty;
        int _botCounter;
        int _mapMask;
        readonly List<ulong> _tmp = new List<ulong>();

        static readonly string[] BotNames = { "Anne", "Bram", "Chris", "Daan", "Eva", "Fleur", "Gijs", "Hanna", "Isa", "Jesse", "Kim", "Lars",
            "Mila", "Noah", "Olaf", "Puck", "Quinn", "Roos", "Sem", "Tess", "Ugo", "Vera", "Wout", "Yara" };

        // ------------------------------------------------------------ starten

        public static ServerGame Create(string mapId, bool dedicated, int bots)
        {
            var go = new GameObject("ServerGame");
            DontDestroyOnLoad(go);
            var g = go.AddComponent<ServerGame>();
            g.Dedicated = dedicated;
            g.WantedBots = bots;
            g.ServerName = Settings.Arg("name", "LANSHOOTER_NAME", "Frontline Forge server");
            g.TimeLimit = Settings.ArgInt("timelimit", "LANSHOOTER_TIMELIMIT", 600);
            g.ScoreLimit = Settings.ArgInt("scorelimit", "LANSHOOTER_SCORELIMIT", 50);
            g._adminPassword = Settings.Arg("adminpass", "LANSHOOTER_ADMIN_PASSWORD", "");
            g.TeamNames[0] = Settings.Clean(Settings.Arg("team1", "LANSHOOTER_TEAM1", "Team 1"), 20, "Team 1");
            g.TeamNames[1] = Settings.Clean(Settings.Arg("team2", "LANSHOOTER_TEAM2", "Team 2"), 20, "Team 2");
            g.LoadMap(mapId);
            return g;
        }

        void Awake()
        {
            I = this;
            _mapMask = ~((1 << 2) | (1 << MapKit.LayerTier2));   // niet: Ignore Raycast (spelers), kleine spulletjes
        }

        void OnEnable()
        {
            var net = Net.I;
            net.ServerReceived += OnMessage;
            net.ServerClientJoined += OnJoined;
            net.ServerClientLeft += OnLeft;
            net.CountPlayers = () => Players.Values.Count(p => !p.Bot);
        }

        void OnDisable()
        {
            var net = Net.I;
            if (net == null) return;
            net.ServerReceived -= OnMessage;
            net.ServerClientJoined -= OnJoined;
            net.ServerClientLeft -= OnLeft;
            net.CountPlayers = null;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (Map != null && Map.Root != null && Dedicated) Destroy(Map.Root);
        }

        static float Now => Time.time;

        public void LoadMap(string id)
        {
            if (!MapRegistry.IsValid(id)) id = MapRegistry.DefaultMap;
            if (Dedicated)
            {
                if (Map != null && Map.Root != null) Destroy(Map.Root);
                Map = MapRegistry.Create(id);
                Map.Build(false);   // server: alleen botsing
            }
            else
            {
                // Host: de client bouwt de map met beeld; de server gebruikt dezelfde.
                Map = World.LoadMap(id);
            }
            MapId = id;
            Physics.SyncTransforms();
            RestartRound(false);
            foreach (var p in Players.Values) if (!p.Bot) SendWelcome(p.Id);
            Debug.Log($"[Server] Map: {Map.DisplayName}");
        }

        // ------------------------------------------------------------ spelers komen en gaan

        void OnJoined(ulong id, Net.ConnectInfo info)
        {
            var p = new SPlayer { Id = id, Name = UniqueName(info.Name), Character = info.Character };
            p.Weapon = Weapons.Default;
            Players[id] = p;
            Debug.Log($"[Server] {p.Name} doet mee (id {id}).");
            SendWelcome(id);
            if (info.Spectator) SetTeam(p, Msg.TeamSpectator);
            _rosterDirty = true;
            SendRound(id);
            Text($"{p.Name} doet mee.");
        }

        void OnLeft(ulong id)
        {
            if (!Players.TryGetValue(id, out var p)) return;
            Players.Remove(id);
            Debug.Log($"[Server] {p.Name} is weg.");
            _rosterDirty = true;
            Text($"{p.Name} heeft het spel verlaten.");
            BalanceBots();
        }

        string UniqueName(string name)
        {
            string n = name; int i = 2;
            while (Players.Values.Any(p => p.Name == n)) n = name + " " + i++;
            return n;
        }

        void SendWelcome(ulong id)
        {
            var w = new PacketWriter(Msg.SWelcome).U64(id).Str(MapId).Str(ServerName).Str(TeamNames[0]).Str(TeamNames[1]).U8(Msg.MaxPerTeam);
            Net.I.SendToClient(id, w);
        }

        int TeamCount(int team) => Players.Values.Count(p => p.Team == team);

        // ------------------------------------------------------------ berichten

        void OnMessage(ulong from, PacketReader r)
        {
            if (!Players.TryGetValue(from, out var p)) return;
            switch (r.Type)
            {
                case Msg.CState: OnState(p, r); break;
                case Msg.CTeam:
                {
                    int team = r.S8();
                    string wish = Settings.Clean(r.Str(), 20, "");
                    RequestTeam(p, team, wish);
                    break;
                }
                case Msg.CLoadout: RequestLoadout(p, r.Str()); break;
                case Msg.CFire:
                {
                    int seq = r.I();
                    var origin = r.V3();
                    var dir = r.V3();
                    Fire(p, origin, dir, seq);
                    break;
                }
                case Msg.CReload: StartReload(p); break;
                case Msg.CTeamName:
                {
                    // Eigen teamnaam: alleen zolang het team nog de standaardnaam heeft (wens Aljan).
                    string name = Settings.Clean(r.Str(), 20, "");
                    if (p.Team >= 0 && name != "" && TeamNames[p.Team] == "Team " + (p.Team + 1))
                    {
                        TeamNames[p.Team] = name;
                        _rosterDirty = true;
                        Text($"{p.Name} noemt het team voortaan \"{name}\".");
                    }
                    break;
                }
                case Msg.CAdmin: OnAdmin(p, r); break;
            }
        }

        void OnState(SPlayer p, PacketReader r)
        {
            var pos = r.V3();
            float yaw = r.Angle(), pitch = r.Angle();
            int flags = r.U8();
            if (!p.Alive || _roundOver) return;
            float dt = Mathf.Max(Now - p.LastStateTime, 0.02f);
            p.LastStateTime = Now;
            // Grove snelheidscontrole (LAN, vertrouwen maar controleren).
            if ((pos - p.Pos).magnitude > 14f * dt + 1.5f && Now - p.SpawnTime > 0.5f)
            {
                SendSpawn(p, p.Pos, p.Yaw);   // terugzetten
                return;
            }
            p.Pos = pos; p.Yaw = yaw; p.Pitch = Mathf.Clamp(pitch, -89f, 89f);
            p.Crouch = (flags & 1) != 0; p.Aim = (flags & 2) != 0;
            if (p.Pos.y < Map.KillY) Kill(p, null, "", false);
        }

        // ------------------------------------------------------------ teams en wapens

        void RequestTeam(SPlayer p, int team, string wish)
        {
            if (team == Msg.TeamAuto)
                team = TeamCount(0) <= TeamCount(1) ? 0 : 1;
            if (team == Msg.TeamSpectator)
            {
                SetTeam(p, Msg.TeamSpectator);
                Reply(p, true, team, "Je kijkt mee als spectator.");
                return;
            }
            if (team != 0 && team != 1) { Reply(p, false, p.Team, "Onbekend team."); return; }
            if (p.Team == team) { Reply(p, true, team, ""); return; }
            if (TeamCount(team) >= Msg.MaxPerTeam && !MakeRoomByRemovingBot(team))
            {
                Reply(p, false, p.Team, $"{TeamNames[team]} is vol ({Msg.MaxPerTeam} spelers).");
                return;
            }
            SetTeam(p, team);
            if (wish != "" && TeamNames[team] == "Team " + (team + 1))
            {
                TeamNames[team] = wish;
                Text($"{p.Name} noemt het team \"{wish}\".");
            }
            Reply(p, true, team, $"Je zit in {TeamNames[team]}.");
            BalanceBots();
        }

        void Reply(SPlayer p, bool ok, int team, string message)
        {
            if (p.Bot) return;
            Net.I.SendToClient(p.Id, new PacketWriter(Msg.STeamReply).B(ok).S8(team).Str(message));
        }

        void SetTeam(SPlayer p, int team)
        {
            if (p.Alive) { p.Alive = false; p.Hp = 0; }
            p.Team = team;
            p.ReloadEnd = -1;
            p.RespawnAt = team >= 0 && p.ChoseWeapon ? Now + 1f : -1;
            _rosterDirty = true;
        }

        void RequestLoadout(SPlayer p, string weapon)
        {
            if (!Weapons.IsValid(weapon)) return;
            p.Weapon = weapon;
            p.ChoseWeapon = true;
            _rosterDirty = true;
            if (p.Team < 0) return;
            if (p.Alive && Now - p.SpawnTime < 5f)
            {
                // Net gespawnd: meteen wisselen.
                var d = Weapons.Get(weapon);
                p.Mag = d.Mag; p.Reserve = d.Reserve; p.ReloadEnd = -1;
                SendAmmo(p);
            }
            else if (!p.Alive && p.RespawnAt < 0)
            {
                Spawn(p);
            }
        }

        // ------------------------------------------------------------ spawnen

        void Spawn(SPlayer p)
        {
            if (p.Team < 0 || Map == null) return;
            var list = Map.Spawns[p.Team];
            (Vector3 pos, float yaw) best = list.Count > 0 ? list[0] : (Vector3.up, 0f);
            float bestScore = float.MinValue;
            foreach (var s in list)
            {
                float score = Random.value * 2f;
                foreach (var o in Players.Values)
                {
                    if (!o.Alive || o == p) continue;
                    float d = Vector3.Distance(o.Pos, s.pos);
                    if (d < 0.9f) score -= 100f;
                    else if (o.Team != p.Team) score += Mathf.Min(d, 30f) * 0.1f;
                }
                if (score > bestScore) { bestScore = score; best = s; }
            }
            var def = Weapons.Get(p.Weapon);
            p.Alive = true; p.Hp = Weapons.MaxHealth;
            p.Mag = def.Mag; p.Reserve = def.Reserve; p.ReloadEnd = -1; p.RespawnAt = -1;
            p.Pos = best.pos; p.Yaw = best.yaw; p.Pitch = 0; p.SpawnTime = Now; p.LastStateTime = Now;
            p.History.Clear();
            if (p.Bot) p.Brain = new BotBrain { Target = p.Pos, NextThink = Now + Random.Range(0.3f, 1.2f) };
            SendSpawn(p, p.Pos, p.Yaw);
            _rosterDirty = true;
        }

        void SendSpawn(SPlayer p, Vector3 pos, float yaw)
        {
            if (p.Bot) return;
            Net.I.SendToClient(p.Id, new PacketWriter(Msg.SSpawn).V3(pos).F(yaw).U8(p.Hp).Str(p.Weapon).I(p.Mag).I(p.Reserve));
        }

        void SendAmmo(SPlayer p)
        {
            if (p.Bot) return;
            Net.I.SendToClient(p.Id, new PacketWriter(Msg.SAmmo).I(p.Mag).I(p.Reserve).B(p.ReloadEnd > 0).Str(p.Weapon));
        }

        // ------------------------------------------------------------ schieten

        void StartReload(SPlayer p)
        {
            var d = Weapons.Get(p.Weapon);
            if (!p.Alive || p.ReloadEnd > 0 || p.Mag >= d.Mag || p.Reserve <= 0) return;
            p.ReloadEnd = Now + d.Reload;
            SendAmmo(p);
        }

        public static float EyeHeight(bool crouch) => crouch ? 1.22f : 1.64f;
        Vector3 EyePos(SPlayer p) => p.Pos + Vector3.up * EyeHeight(p.Crouch);

        void Fire(SPlayer p, Vector3 origin, Vector3 dir, int seq)
        {
            var d = Weapons.Get(p.Weapon);
            if (!p.Alive || p.Team < 0 || _roundOver) return;
            if (p.ReloadEnd > 0 || p.Mag <= 0 || Now < p.NextFire - d.Interval * 0.35f)
            {
                SendAmmo(p);   // client corrigeren
                return;
            }
            if ((origin - EyePos(p)).magnitude > 2.5f) origin = EyePos(p);
            if (dir.sqrMagnitude < 0.5f) return;
            dir.Normalize();
            p.Mag--;
            p.NextFire = Mathf.Max(Now, p.NextFire) + d.Interval;

            // Muren/meubels
            float maxDist = d.Range;
            Vector3 end = origin + dir * maxDist;
            if (Physics.Raycast(origin, dir, out var hit, maxDist, _mapMask, QueryTriggerInteraction.Ignore))
            {
                maxDist = hit.distance;
                end = hit.point;
            }

            // Spelers, teruggespoeld naar wat de schutter zag
            float rewind = InterpDelay + (p.Bot ? 0f : Net.I.Rtt(p.Id) / 2000f);
            float when = Now - Mathf.Clamp(rewind, 0f, HistoryTime);
            SPlayer victim = null; bool headshot = false; float best = maxDist;
            foreach (var o in Players.Values)
            {
                if (o == p || !o.Alive || o.Team < 0) continue;
                if (!FriendlyFire && o.Team == p.Team) continue;
                var (pos, crouch) = PositionAt(o, when);
                if (RayHitsPlayer(origin, dir, pos, crouch, out float t, out bool head) && t < best)
                {
                    best = t; victim = o; headshot = head;
                }
            }
            if (victim != null) end = origin + dir * best;

            // Effect naar iedereen behalve de schutter (die tekent zijn eigen schot)
            var fx = new PacketWriter(Msg.SShot).U64(p.Id).V3(origin).V3(end).B(victim != null).Str(p.Weapon);
            Net.I.SendToAll(fx, false, p.Bot ? ulong.MaxValue : p.Id);

            if (victim != null)
            {
                int dmg = Weapons.DamageAt(p.Weapon, best, headshot);
                Damage(victim, p, dmg, headshot);
            }
            if (p.Mag <= 0 && p.Bot) StartReload(p);
        }

        (Vector3, bool) PositionAt(SPlayer o, float when)
        {
            var h = o.History;
            if (h.Count == 0 || o.Bot) return (o.Pos, o.Crouch);
            if (when >= h[h.Count - 1].t) return (o.Pos, o.Crouch);
            for (int i = h.Count - 1; i > 0; i--)
            {
                if (h[i - 1].t <= when)
                {
                    float f = Mathf.InverseLerp(h[i - 1].t, h[i].t, when);
                    return (Vector3.Lerp(h[i - 1].p, h[i].p, f), h[i].c);
                }
            }
            return (h[0].p, h[0].c);
        }

        /// <summary>Lijf = capsule, hoofd = bol. Zelfde maten als het karaktermodel.</summary>
        public static bool RayHitsPlayer(Vector3 o, Vector3 d, Vector3 feet, bool crouch, out float t, out bool head)
        {
            t = float.MaxValue; head = false;
            float headY = crouch ? 1.3f : 1.68f;
            float bodyTop = crouch ? 1.02f : 1.38f;
            float th = RaySphere(o, d, feet + Vector3.up * headY, 0.17f);
            float tb = RayCapsule(o, d, feet + Vector3.up * 0.25f, feet + Vector3.up * bodyTop, 0.32f);
            if (th >= 0 && (tb < 0 || th <= tb)) { t = th; head = true; return true; }
            if (tb >= 0)
            {
                t = tb;
                float y = (o + d * tb).y - feet.y;
                head = y > (crouch ? Weapons.CrouchHeadHeight : Weapons.HeadHeight);
                return true;
            }
            return false;
        }

        static float RaySphere(Vector3 ro, Vector3 rd, Vector3 c, float r)
        {
            var oc = ro - c;
            float b = Vector3.Dot(oc, rd), cc = Vector3.Dot(oc, oc) - r * r, h = b * b - cc;
            if (h < 0) return -1;
            float t = -b - Mathf.Sqrt(h);
            return t >= 0 ? t : -1;
        }

        static float RayCapsule(Vector3 ro, Vector3 rd, Vector3 pa, Vector3 pb, float r)
        {
            Vector3 ba = pb - pa, oa = ro - pa;
            float baba = Vector3.Dot(ba, ba), bard = Vector3.Dot(ba, rd), baoa = Vector3.Dot(ba, oa);
            float rdoa = Vector3.Dot(rd, oa), oaoa = Vector3.Dot(oa, oa);
            float a = baba - bard * bard, b = baba * rdoa - baoa * bard, c = baba * oaoa - baoa * baoa - r * r * baba;
            float h = b * b - a * c;
            if (h >= 0f && Mathf.Abs(a) > 1e-6f)
            {
                float t = (-b - Mathf.Sqrt(h)) / a;
                float y = baoa + t * bard;
                if (y > 0f && y < baba) return t >= 0 ? t : -1;
                Vector3 oc = y <= 0f ? oa : ro - pb;
                b = Vector3.Dot(rd, oc); c = Vector3.Dot(oc, oc) - r * r; h = b * b - c;
                if (h > 0f) { t = -b - Mathf.Sqrt(h); return t >= 0 ? t : -1; }
            }
            return -1;
        }

        void Damage(SPlayer victim, SPlayer attacker, int dmg, bool headshot)
        {
            dmg = Mathf.Min(dmg, victim.Hp);
            victim.Hp -= dmg;
            victim.DmgTaken += dmg;
            attacker.DmgDealt += dmg;
            if (headshot) attacker.Headshots++;
            bool killed = victim.Hp <= 0;
            if (!attacker.Bot) Net.I.SendToClient(attacker.Id, new PacketWriter(Msg.SHitMark).B(headshot).B(killed).I(dmg));
            if (!victim.Bot) Net.I.SendToClient(victim.Id, new PacketWriter(Msg.SHurt).U8(victim.Hp).V3(attacker.Pos).I(dmg));
            if (victim.Bot && victim.Brain != null) { victim.Brain.Enemy = attacker.Id; victim.Brain.SeenSince = Now - 0.3f; }
            if (killed) Kill(victim, attacker, attacker.Weapon, headshot);
            _rosterDirty = true;
        }

        void Kill(SPlayer victim, SPlayer killer, string weapon, bool headshot)
        {
            if (!victim.Alive) return;
            victim.Alive = false; victim.Hp = 0;
            victim.Deaths++;
            victim.RespawnAt = Now + RespawnTime;
            victim.ReloadEnd = -1;
            if (killer != null && killer != victim)
            {
                killer.Kills++;
                if (killer.Team >= 0 && killer.Team != victim.Team) TeamScores[killer.Team]++;
            }
            Net.I.SendToAll(new PacketWriter(Msg.SKill).U64(killer?.Id ?? victim.Id).U64(victim.Id).Str(weapon).B(headshot).F(RespawnTime));
            _rosterDirty = true;
            if (ScoreLimit > 0 && (TeamScores[0] >= ScoreLimit || TeamScores[1] >= ScoreLimit)) EndRound();
        }

        // ------------------------------------------------------------ rondes

        void EndRound()
        {
            if (_roundOver) return;
            _roundOver = true;
            _winner = TeamScores[0] > TeamScores[1] ? 0 : TeamScores[1] > TeamScores[0] ? 1 : -1;
            _nextRoundAt = Now + RoundEndPause;
            Text(_winner < 0 ? "Gelijkspel!" : $"{TeamNames[_winner]} wint de ronde!");
            SendRound(ulong.MaxValue);
            _rosterDirty = true;
        }

        void RestartRound(bool announce)
        {
            _roundOver = false; _winner = -1;
            TeamScores[0] = TeamScores[1] = 0;
            _roundEndsAt = TimeLimit > 0 ? Now + TimeLimit : float.MaxValue;
            foreach (var p in Players.Values)
            {
                p.Kills = p.Deaths = p.Headshots = p.DmgDealt = p.DmgTaken = 0;
                p.Alive = false;
                p.RespawnAt = p.Team >= 0 && (p.ChoseWeapon || p.Bot) ? Now + 0.2f : -1;
            }
            if (announce) Text("Nieuwe ronde!");
            SendRound(ulong.MaxValue);
            _rosterDirty = true;
        }

        void SendRound(ulong to)
        {
            float left = _roundOver ? Mathf.Max(0, _nextRoundAt - Now) : (_roundEndsAt == float.MaxValue ? -1 : Mathf.Max(0, _roundEndsAt - Now));
            var w = new PacketWriter(Msg.SRound).B(_roundOver).F(left).I(TeamScores[0]).I(TeamScores[1]).S8(_winner).I(ScoreLimit);
            if (to == ulong.MaxValue) Net.I.SendToAll(w); else Net.I.SendToClient(to, w);
        }

        void Text(string s)
        {
            Debug.Log("[Server] " + s);
            Net.I.SendToAll(new PacketWriter(Msg.SText).Str(s));
        }

        // ------------------------------------------------------------ elke frame

        void Update()
        {
            float now = Now;
            // Herladen, respawnen, geschiedenis
            foreach (var p in Players.Values)
            {
                if (p.ReloadEnd > 0 && now >= p.ReloadEnd)
                {
                    var d = Weapons.Get(p.Weapon);
                    int take = Mathf.Min(d.Mag - p.Mag, p.Reserve);
                    p.Mag += take; p.Reserve -= take; p.ReloadEnd = -1;
                    SendAmmo(p);
                }
                if (!p.Alive && p.RespawnAt > 0 && now >= p.RespawnAt && !_roundOver && p.Team >= 0) Spawn(p);
                if (p.Alive)
                {
                    p.History.Add((now, p.Pos, p.Crouch));
                    while (p.History.Count > 0 && p.History[0].t < now - HistoryTime) p.History.RemoveAt(0);
                }
            }

            TickBots(now);

            if (!_roundOver && now >= _roundEndsAt) EndRound();
            if (_roundOver && now >= _nextRoundAt) RestartRound(true);

            if (now >= _nextSnap) { _nextSnap = now + 1f / Msg.SnapshotRate; SendSnapshot(); }
            if ((_rosterDirty && now >= _nextRoster) || now >= _nextRoster + 2f)
            {
                _rosterDirty = false; _nextRoster = now + 0.25f; SendRoster();
            }
            if (now >= _nextRoundSync) { _nextRoundSync = now + 5f; SendRound(ulong.MaxValue); }
        }

        void SendSnapshot()
        {
            var w = new PacketWriter(Msg.SSnap).F(Now);
            var list = Players.Values.Where(p => p.Team >= 0).ToList();
            w.U8(list.Count);
            foreach (var p in list)
            {
                int flags = (p.Alive ? 1 : 0) | (p.Crouch ? 2 : 0) | (p.Aim ? 4 : 0);
                w.U64(p.Id).V3(p.Pos).Angle(p.Yaw).Angle(p.Pitch).U8(flags).U8(p.Hp);
            }
            Net.I.SendToAll(w, false);
        }

        void SendRoster()
        {
            var w = new PacketWriter(Msg.SRoster).Str(TeamNames[0]).Str(TeamNames[1]).I(TeamScores[0]).I(TeamScores[1]);
            w.U8(Players.Count);
            foreach (var p in Players.Values)
            {
                w.U64(p.Id).Str(p.Name).S8(p.Team).Str(p.Weapon).Str(p.Character).B(p.Bot)
                 .I(p.Kills).I(p.Deaths).I(p.Headshots).I(p.DmgDealt).I(p.DmgTaken)
                 .I(p.Bot ? 0 : Net.I.Rtt(p.Id)).B(p.Alive);
            }
            Net.I.SendToAll(w);
        }

        // ------------------------------------------------------------ bots (oefenen / opvullen)

        public void SetBots(int n)
        {
            WantedBots = Mathf.Clamp(n, 0, Msg.MaxPerTeam * 2);
            BalanceBots();
        }

        void BalanceBots()
        {
            int humans = Players.Values.Count(p => !p.Bot && p.Team >= 0);
            int room = Msg.MaxPerTeam * 2 - humans;
            int want = Mathf.Min(WantedBots, room);
            var bots = Players.Values.Where(p => p.Bot).ToList();
            while (bots.Count > want)
            {
                var b = bots[bots.Count - 1];
                bots.RemoveAt(bots.Count - 1);
                Players.Remove(b.Id);
            }
            while (bots.Count < want)
            {
                int team = TeamCount(0) <= TeamCount(1) ? 0 : 1;
                if (TeamCount(team) >= Msg.MaxPerTeam) team = 1 - team;
                if (TeamCount(team) >= Msg.MaxPerTeam) break;
                var b = new SPlayer
                {
                    Id = BotIdBase + (ulong)(++_botCounter), Bot = true,
                    Name = UniqueName("Bot " + BotNames[_botCounter % BotNames.Length]),
                    Weapon = Weapons.Order[Random.Range(0, 3)], ChoseWeapon = true,
                    Character = CharacterData.Randomized().Encode(),
                };
                Players[b.Id] = b;
                SetTeam(b, team);
                b.RespawnAt = Now + Random.Range(0.5f, 2f);
                bots.Add(b);
            }
            _rosterDirty = true;
        }

        bool MakeRoomByRemovingBot(int team)
        {
            var b = Players.Values.FirstOrDefault(p => p.Bot && p.Team == team);
            if (b == null) return false;
            Players.Remove(b.Id);
            _rosterDirty = true;
            return true;
        }

        void TickBots(float now)
        {
            if (Map == null) return;
            float dt = Time.deltaTime;
            foreach (var b in Players.Values)
            {
                if (!b.Bot || !b.Alive || b.Brain == null) continue;
                var br = b.Brain;
                var eye = EyePos(b);

                // Vijand zoeken
                SPlayer enemy = null; float bestD = 45f;
                foreach (var o in Players.Values)
                {
                    if (!o.Alive || o.Team < 0 || o.Team == b.Team) continue;
                    float dist = Vector3.Distance(b.Pos, o.Pos);
                    if (dist > bestD) continue;
                    if (Physics.Linecast(eye, EyePos(o), _mapMask, QueryTriggerInteraction.Ignore)) continue;
                    enemy = o; bestD = dist;
                }
                if (enemy == null) { br.SeenSince = -1; br.Enemy = 0; }
                else if (br.Enemy != enemy.Id) { br.Enemy = enemy.Id; br.SeenSince = now; }

                Vector3 move = Vector3.zero;
                if (enemy != null)
                {
                    var to = EyePos(enemy) - eye;
                    b.Yaw = Mathf.MoveTowardsAngle(b.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 360f * dt);
                    b.Pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                    if (now > br.NextThink) { br.Strafe = Random.Range(-1f, 1f); br.NextThink = now + Random.Range(0.6f, 1.6f); }
                    move = Quaternion.Euler(0, b.Yaw, 0) * new Vector3(br.Strafe, 0, 0) * 2.2f;
                    var def = Weapons.Get(b.Weapon);
                    if (now - br.SeenSince > 0.55f && now >= br.NextShot)
                    {
                        if (b.Mag <= 0) StartReload(b);
                        else
                        {
                            float err = 0.6f + bestD * 0.06f;   // bots missen expres een beetje
                            var dir = Quaternion.Euler(Random.Range(-err, err), Random.Range(-err, err), 0) * to.normalized;
                            Fire(b, eye, dir, 0);
                        }
                        br.NextShot = now + def.Interval * (def.Auto ? Random.Range(1.5f, 3f) : Random.Range(1.2f, 2f));
                    }
                }
                else
                {
                    var flat = br.Target - b.Pos; flat.y = 0;
                    if (flat.magnitude < 0.8f || now > br.NextThink)
                    {
                        br.Target = Map.BotPoints.Count > 0 ? Map.BotPoints[Random.Range(0, Map.BotPoints.Count)] : b.Pos;
                        br.NextThink = now + Random.Range(6f, 12f);
                    }
                    else
                    {
                        move = flat.normalized * 3.4f;
                        b.Yaw = Mathf.MoveTowardsAngle(b.Yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 240f * dt);
                        b.Pitch = Mathf.MoveTowards(b.Pitch, 0, 60f * dt);
                    }
                }

                if (move.sqrMagnitude > 0.001f)
                {
                    var step = move * dt;
                    var origin = b.Pos + Vector3.up * 0.9f;
                    if (Physics.SphereCast(origin, 0.3f, step.normalized, out _, step.magnitude + 0.35f, _mapMask, QueryTriggerInteraction.Ignore))
                    {
                        br.NextThink = now;   // ergens tegenaan: nieuw doel
                        br.Strafe = -br.Strafe;
                    }
                    else b.Pos += step;
                }
                // Op de vloer houden
                if (Physics.Raycast(b.Pos + Vector3.up * 1.2f, Vector3.down, out var ground, 3f, _mapMask, QueryTriggerInteraction.Ignore))
                    b.Pos.y = ground.point.y;
            }
        }

        // ------------------------------------------------------------ admin

        void OnAdmin(SPlayer p, PacketReader r)
        {
            string pass = r.Str(), cmd = r.Str(), a = r.Str(), b = r.Str();
            bool isHost = Net.I.IsHost && p.Id == Net.I.LocalId;
            bool ok = isHost || (_adminPassword != "" && pass == _adminPassword);
            if (!ok)
            {
                AdminReply(p, false, _adminPassword == "" ? "Admin staat uit op deze server (geen LANSHOOTER_ADMIN_PASSWORD)." : "Verkeerd admin-wachtwoord.");
                return;
            }
            switch (cmd)
            {
                case "login": AdminReply(p, true, "Ingelogd als admin."); break;
                case "teamname":
                    if (int.TryParse(a, out int ti) && ti >= 0 && ti <= 1)
                    {
                        TeamNames[ti] = Settings.Clean(b, 20, "Team " + (ti + 1));
                        _rosterDirty = true;
                        AdminReply(p, true, $"Team {ti + 1} heet nu \"{TeamNames[ti]}\".");
                    }
                    break;
                case "kick":
                    if (ulong.TryParse(a, out var kid) && Players.TryGetValue(kid, out var kp))
                    {
                        if (kp.Bot) { Players.Remove(kid); WantedBots = Mathf.Max(0, WantedBots - 1); }
                        else Net.I.Kick(kid, "Je bent door de admin uit het spel gehaald.");
                        AdminReply(p, true, $"{kp.Name} is gekickt.");
                        _rosterDirty = true;
                    }
                    break;
                case "move":
                    if (ulong.TryParse(a, out var mid) && Players.TryGetValue(mid, out var mp) && int.TryParse(b, out int mt))
                    {
                        if (mt >= 0 && TeamCount(mt) >= Msg.MaxPerTeam) { AdminReply(p, false, "Dat team is vol."); break; }
                        SetTeam(mp, mt);
                        Reply(mp, true, mt, mt >= 0 ? $"De admin zette je in {TeamNames[mt]}." : "De admin maakte je spectator.");
                        AdminReply(p, true, $"{mp.Name} verplaatst.");
                    }
                    break;
                case "restart": RestartRound(true); AdminReply(p, true, "Ronde opnieuw gestart."); break;
                case "map":
                    if (MapRegistry.IsValid(a)) { LoadMap(a); AdminReply(p, true, "Map gewisseld naar " + MapRegistry.NameOf(a) + "."); }
                    else AdminReply(p, false, "Onbekende map.");
                    break;
                case "bots":
                    if (int.TryParse(a, out int nb)) { SetBots(nb); AdminReply(p, true, $"Aantal bots: {WantedBots}."); }
                    break;
                case "limits":
                    if (int.TryParse(a, out int tl)) TimeLimit = Mathf.Clamp(tl, 0, 7200);
                    if (int.TryParse(b, out int sl)) ScoreLimit = Mathf.Clamp(sl, 0, 1000);
                    AdminReply(p, true, $"Tijdslimiet {TimeLimit / 60} min, scorelimiet {ScoreLimit}. Geldt vanaf de volgende ronde.");
                    break;
                default: AdminReply(p, false, "Onbekend commando."); break;
            }
        }

        void AdminReply(SPlayer p, bool ok, string msg)
        {
            if (!p.Bot) Net.I.SendToClient(p.Id, new PacketWriter(Msg.SAdminReply).B(ok).Str(msg).Str(MapId).I(WantedBots));
        }
    }
}
