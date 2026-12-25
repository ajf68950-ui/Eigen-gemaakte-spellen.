using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// De teammodi met een doel: Redding (vermisten zoeken en naar buiten brengen),
    /// Vlaggenroof, Zones en Laatste Team (één leven per ronde). Ook de looproutes van
    /// bots in alle teammodi. Hoort bij ServerGame (zelfde klasse); getallen in GoalRules.
    /// </summary>
    public partial class ServerGame
    {
        const ulong Nobody = ulong.MaxValue;

        class Goal
        {
            public int Id; public GoalKind Kind; public GoalState State; public int Team = -1, Sub;
            public Vector3 Pos, Home; public float Yaw, Progress, Radius, Timer;
            public ulong Who = Nobody;
            public bool Found;                                            // vermiste die al eens gevonden is
            public int Spot = -1;
            public readonly List<Vector3> Trail = new List<Vector3>();    // spoor van de redder
        }

        readonly List<Goal> _goals = new List<Goal>();
        readonly List<(Vector3 pos, float yaw, int pose)> _spots = new List<(Vector3, float, int)>();
        readonly (Vector3 pos, float radius)[] _bases = new (Vector3, float)[2];
        bool _goalsReady;
        int _nextGoalId;
        float _nextGoalSend, _nextLost, _nextZonePoint;

        enum Duel { Warmup, Running, Pause }
        Duel _duel;
        float _duelAt;      // begin van de ronde, of einde van de pauze

        static bool LastTeam => Modes.Current == Modes.LastTeam;

        // ------------------------------------------------------------ opzetten

        void SetupGoals()
        {
            _goalsReady = true;
            Physics.SyncTransforms();
            _nav = NavGrid.Build(Map, _mapMask);
            _spots.Clear();
            for (int t = 0; t < 2; t++) _bases[t] = BaseOf(t);
            if (Modes.Current == Modes.Flag && Map.RescueZones.Count != 2 && _nav != null)
            {
                Vector3 s0 = _bases[0].pos, s1 = _bases[1].pos;
                _bases[0].pos = FlagSpot(s0, s1);
                _bases[1].pos = FlagSpot(s1, s0);
            }
            if (Modes.Current == Modes.Rescue) FindSpots();
            ResetGoals();
            Debug.Log($"[Doelen] {Modes.NameOf(Modes.Current)}: {_goals.Count} doelen, {_spots.Count} verstopplekken.");
        }

        void ResetGoals()
        {
            _goals.Clear();
            _duel = Duel.Warmup;
            if (LastTeam) _roundEndsAt = float.MaxValue;
            if (!_goalsReady) return;
            switch (Modes.Current)
            {
                case Modes.Rescue:
                    for (int t = 0; t < 2; t++) AddGoal(GoalKind.Rescue, _bases[t].pos, t).Radius = _bases[t].radius;
                    for (int i = LostWanted(); i > 0; i--) AddLost();
                    break;
                case Modes.Flag:
                    for (int t = 0; t < 2; t++) AddGoal(GoalKind.Flag, _bases[t].pos, t);
                    break;
                case Modes.Zones:
                    var zones = Map.Zones.Count > 0 ? Map.Zones.Select(z => OnFloor(z.pos)).ToList() : FindZones();
                    for (int i = 0; i < zones.Count; i++)
                    {
                        var g = AddGoal(GoalKind.Zone, zones[i], -1);
                        g.Sub = i; g.Radius = GoalRules.ZoneRadius;
                    }
                    _nextZonePoint = Now + GoalRules.ZonePointEvery;
                    break;
            }
            _nextGoalSend = 0;
        }

        Goal AddGoal(GoalKind kind, Vector3 pos, int team)
        {
            var g = new Goal { Id = ++_nextGoalId, Kind = kind, Pos = pos, Home = pos, Team = team };
            _goals.Add(g);
            return g;
        }

        Vector3 OnFloor(Vector3 pos)
        {
            int n = _nav != null ? _nav.Nearest(pos, 3f) : -1;
            return n >= 0 ? _nav.Nodes[n] : pos;
        }

        /// <summary>Thuisplek van een team: ophaalpunt uit de map, anders het midden van de spawnplekken.</summary>
        (Vector3 pos, float radius) BaseOf(int team)
        {
            if (Map.RescueZones.Count == 2) return Map.RescueZones[team];
            var list = Map.Spawns[team];
            if (list.Count == 0) return (Vector3.zero, 3f);
            var mid = Vector3.zero;
            foreach (var s in list) mid += s.pos;
            mid /= list.Count;
            if (_nav == null) return (mid, 3f);
            int n = _nav.Nearest(mid, 8f, 8);
            if (n < 0) n = _nav.Nearest(list[0].pos, 4f);
            return (n >= 0 ? _nav.Nodes[n] : list[0].pos, 3f);
        }

        // ------------------------------------------------------------ plekken zoeken in maps zonder markeringen

        /// <summary>Plek voor een vlag: open, en een stuk van de spawn af richting de tegenstander.
        /// Vlak op de spawn staan er altijd verse verdedigers bij.</summary>
        Vector3 FlagSpot(Vector3 spawn, Vector3 other)
        {
            int[] mine = _nav.StepsFrom(_nav.Nearest(spawn, 3f)), theirs = _nav.StepsFrom(_nav.Nearest(other, 3f));
            float far = GoalRules.FlagFromSpawn / NavGrid.Cell, top = float.MinValue;
            var best = spawn;
            for (int i = 0; i < _nav.Nodes.Count; i++)
            {
                if (mine[i] < 0 || theirs[i] < 0 || _nav.Openness(i) < 8) continue;
                float v = -Mathf.Abs(mine[i] - far) - theirs[i] * 0.3f;
                if (v > top) { top = v; best = _nav.Nodes[i]; }
            }
            return best;
        }

        void FindSpots()
        {
            foreach (var s in Map.Survivors)
            {
                if (_nav != null && _nav.Nearest(s.pos, 1.6f) < 0) { Debug.LogWarning($"[Doelen] Verstopplek op {s.pos} is niet te bereiken, overgeslagen."); continue; }
                _spots.Add((s.pos, s.yaw, s.pose.StartsWith("lig") ? 1 : s.pose.StartsWith("hurk") ? 2 : 0));
            }
            if (_spots.Count >= GoalRules.MinLost || _nav == null) return;
            // Langs muren en in hoeken, verspreid over de map en niet naast een ophaalpunt.
            var from = new List<Vector3>();
            for (int i = 0; i < _nav.Nodes.Count; i++)
            {
                int open = _nav.Openness(i);
                if (open < 3 || open > 5) continue;
                var p = _nav.Nodes[i];
                if (_bases.Any(b => (b.pos - p).sqrMagnitude < 64f)) continue;
                if (Map.BotPoints.Count > 0 && Map.BotPoints.Min(b => (b - p).sqrMagnitude) > 100f) continue;
                from.Add(p);
            }
            var found = _spots.Select(s => s.pos).ToList();
            int had = found.Count;
            Fill(found, from, 18, 4f);
            for (int i = had; i < found.Count; i++) _spots.Add((found[i], OpenYaw(found[i], 1f), i % 3));
        }

        /// <summary>Drie zones: B in het midden, A en C aan weerszijden, eerlijk verdeeld naar loopafstand.</summary>
        List<Vector3> FindZones()
        {
            var res = new List<Vector3>();
            if (_nav == null) return res;
            int[] d0 = _nav.StepsFrom(_nav.Nearest(_bases[0].pos, 3f)), d1 = _nav.StepsFrom(_nav.Nearest(_bases[1].pos, 3f));
            var nodes = new List<int>();
            for (int i = 0; i < _nav.Nodes.Count; i += 2)
            {
                if (_nav.Openness(i) < 8 || d0[i] < 0 || d1[i] < 0) continue;
                var p = _nav.Nodes[i];
                if (_bases.Any(b => (b.pos - p).sqrMagnitude < 64f)) continue;
                if (Map.BotPoints.Count > 0 && Map.BotPoints.Min(b => (b - p).sqrMagnitude) > 64f) continue;
                nodes.Add(i);
            }
            if (nodes.Count == 0) return res;
            float Skew(int n) => Mathf.Abs(d0[n] - d1[n]) / (float)Mathf.Max(1, d0[n] + d1[n]);
            float MidDist(int n) => (_nav.Nodes[n] - (_bases[0].pos + _bases[1].pos) * 0.5f).magnitude;
            int mid = nodes.OrderBy(n => Skew(n) * 60f + MidDist(n)).First();
            var b0 = _nav.Nodes[mid];
            // A en C: ver van het midden en van elkaar, maar voor geen van beide teams veel dichterbij.
            float Score(int n, Vector3? other)
            {
                float d = Mathf.Min((_nav.Nodes[n] - b0).magnitude, 25f);
                if (other.HasValue) d = Mathf.Min(d, (_nav.Nodes[n] - other.Value).magnitude);
                return d - Skew(n) * 30f;
            }
            var a = _nav.Nodes[nodes.OrderByDescending(n => Score(n, null)).First()];
            var c = _nav.Nodes[nodes.OrderByDescending(n => Score(n, a)).First()];
            res.Add(a); res.Add(b0); res.Add(c);
            return res;
        }

        /// <summary>De kant op waar het meeste ruimte is.</summary>
        float OpenYaw(Vector3 at, float eye)
        {
            float yaw = 0, far = -1;
            for (int a = 0; a < 360; a += 45)
            {
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                float d = Physics.Raycast(at + Vector3.up * eye, dir, out var hit, 40f, _mapMask, QueryTriggerInteraction.Ignore) ? hit.distance : 40f;
                if (d > far) { far = d; yaw = a; }
            }
            return yaw;
        }

        // ------------------------------------------------------------ elke frame

        void TickGoals(float now)
        {
            if (!_goalsReady)
            {
                if (Time.frameCount <= _mapFrame + 2) return;   // oude map moet eerst weg zijn, zie SetupArena
                SetupGoals();
            }
            if (!_roundOver)
                switch (Modes.Current)
                {
                    case Modes.Rescue: TickRescue(now); break;
                    case Modes.Flag: TickFlags(now); break;
                    case Modes.Zones: TickZones(now); break;
                    case Modes.LastTeam: TickDuel(now); break;
                }
            if (Modes.Goals && now >= _nextGoalSend) { _nextGoalSend = now + 0.1f; SendGoals(); }
        }

        static bool Near(Vector3 a, Vector3 b, float radius)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z <= radius * radius && Mathf.Abs(a.y - b.y) <= GoalRules.MaxHeight;
        }

        SPlayer Living(ulong id) => id != Nobody && Players.TryGetValue(id, out var p) && p.Alive && p.Team >= 0 ? p : null;

        void AddPoint(SPlayer p, int n = 1) { p.Goals += n; _rosterDirty = true; }

        void TeamPoint(int team, int n = 1)
        {
            TeamScores[team] += n;
            _rosterDirty = true;
            if (ScoreLimit > 0 && TeamScores[team] >= ScoreLimit) EndRound(); else SendRound(ulong.MaxValue);
        }

        /// <summary>Melding midden in beeld. team = voor wie het goed nieuws is (-1 = neutraal).</summary>
        void GoalNews(string text, int team, ulong who = Nobody) =>
            Net.I.SendToAll(new PacketWriter(Msg.SGoalNews).S8(team).U64(who).Str(text));

        // ------------------------------------------------------------ Redding

        int LostWanted() => Mathf.Min(GoalRules.LostCount(Players.Values.Count(p => p.Team >= 0)), _spots.Count);
        int Followers(SPlayer p) => _goals.Count(g => g.Kind == GoalKind.Person && g.State == GoalState.Moving && g.Who == p.Id);

        void AddLost()
        {
            // Niet waar al iemand zit, en liefst niet onder de ogen van een speler.
            int best = -1; float bs = float.MinValue;
            for (int i = 0; i < _spots.Count; i++)
            {
                if (_goals.Any(g => g.Kind == GoalKind.Person && (g.Spot == i || (g.Pos - _spots[i].pos).sqrMagnitude < 4f))) continue;
                float near = 20f;
                foreach (var p in Players.Values) if (p.Alive) near = Mathf.Min(near, (p.Pos - _spots[i].pos).magnitude);
                float s = Random.value * 15f + near * 0.6f;
                if (s > bs) { bs = s; best = i; }
            }
            if (best < 0) return;
            var spot = _spots[best];
            var n = AddGoal(GoalKind.Person, spot.pos, -1);
            n.Spot = best; n.Yaw = spot.yaw; n.Sub = spot.pose;
        }

        void TickRescue(float now)
        {
            float dt = Time.deltaTime;
            int lost = _goals.Count(g => g.Kind == GoalKind.Person);
            if (lost >= LostWanted()) _nextLost = now + GoalRules.NewLostAfter;
            else if (now >= _nextLost)
            {
                AddLost();
                _nextLost = now + GoalRules.NewLostAfter;
                GoalNews("Er is weer iemand vermist", -1);
            }

            for (int i = _goals.Count - 1; i >= 0; i--)
            {
                var g = _goals[i];
                if (g.Kind != GoalKind.Person) continue;
                if (g.State == GoalState.Moving) { if (Follow(g, dt)) return; continue; }

                var finder = g.State == GoalState.Finding ? Living(g.Who) : null;
                if (finder == null || !CanFind(finder, g))
                {
                    finder = Players.Values.Where(p => p.Alive && CanFind(p, g)).OrderBy(p => (p.Pos - g.Pos).sqrMagnitude).FirstOrDefault();
                    g.Progress = 0;
                    g.State = finder != null ? GoalState.Finding : g.Found ? GoalState.Dropped : GoalState.Idle;
                    g.Who = finder?.Id ?? Nobody;
                    if (finder == null) continue;
                }
                g.Progress += dt / GoalRules.FindTime;
                if (g.Progress < 1f) continue;
                g.Progress = 0;
                g.State = GoalState.Moving;
                g.Team = finder.Team;
                g.Trail.Clear();
                GoalNews(g.Found ? $"{finder.Name} neemt een vermiste mee" : $"{finder.Name} heeft iemand gevonden", finder.Team, finder.Id);
                g.Found = true;
            }
        }

        bool CanFind(SPlayer p, Goal g) =>
            p.Team >= 0 && Near(p.Pos, g.Pos, GoalRules.FindRadius) && Followers(p) < GoalRules.MaxFollowers &&
            !Physics.Linecast(EyePos(p), g.Pos + Vector3.up * 0.7f, _mapMask, QueryTriggerInteraction.Ignore);

        /// <summary>In het spoor van de redder lopen. true = gered en uit de lijst.</summary>
        bool Follow(Goal g, float dt)
        {
            var p = Living(g.Who);
            if (p == null || p.Team != g.Team)
            {
                g.State = GoalState.Dropped; g.Who = Nobody; g.Team = -1;
                g.Trail.Clear();
                return false;
            }
            var last = g.Trail.Count > 0 ? g.Trail[g.Trail.Count - 1] : g.Pos;
            if ((p.Pos - last).sqrMagnitude > 0.09f &&
                Physics.Raycast(p.Pos + Vector3.up * 0.5f, Vector3.down, out var floor, 1.1f, _mapMask, QueryTriggerInteraction.Ignore))
                g.Trail.Add(floor.point);

            int place = 1;
            foreach (var o in _goals) { if (o == g) break; if (o.Kind == GoalKind.Person && o.State == GoalState.Moving && o.Who == g.Who) place++; }
            float left = GoalRules.FollowSpeed * dt;
            var old = g.Pos;
            while (left > 0 && g.Trail.Count > 0 && !Near(g.Pos, p.Pos, GoalRules.FollowGap * place))
            {
                float d = Vector3.Distance(g.Pos, g.Trail[0]);
                if (d <= left) { g.Pos = g.Trail[0]; g.Trail.RemoveAt(0); left -= d; }
                else { g.Pos = Vector3.MoveTowards(g.Pos, g.Trail[0], left); left = 0; }
            }
            var moved = g.Pos - old; moved.y = 0;
            var look = moved.sqrMagnitude > 1e-6f ? moved : p.Pos - g.Pos;
            g.Yaw = Mathf.MoveTowardsAngle(g.Yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 540f * dt);

            if (!Near(g.Pos, _bases[p.Team].pos, _bases[p.Team].radius)) return false;
            _goals.Remove(g);
            AddPoint(p);
            GoalNews($"{p.Name} heeft iemand gered!", p.Team, p.Id);
            Text($"{p.Name} redt een vermiste voor {TeamNames[p.Team]}.");
            TeamPoint(p.Team);
            return true;
        }

        // ------------------------------------------------------------ Vlaggenroof

        void TickFlags(float now)
        {
            foreach (var g in _goals)
            {
                if (g.Kind != GoalKind.Flag) continue;
                if (g.State == GoalState.Moving)
                {
                    var c = Living(g.Who);
                    if (c == null || c.Team == g.Team) { DropFlag(g, now); continue; }
                    g.Pos = c.Pos; g.Yaw = c.Yaw;
                    var own = _goals.First(o => o.Kind == GoalKind.Flag && o.Team == c.Team);
                    if (!Near(c.Pos, own.Home, GoalRules.TouchRadius + 0.3f)) continue;
                    if (own.State != GoalState.Idle)
                    {
                        if (g.Progress <= 0) { g.Progress = 1; GoalTell(c, "Eerst jullie eigen vlag terughalen"); }
                        continue;
                    }
                    HomeFlag(g);
                    AddPoint(c);
                    GoalNews($"{c.Name} scoort met de vlag!", c.Team, c.Id);
                    Text($"{c.Name} brengt de vlag van {TeamNames[g.Team]} thuis.");
                    TeamPoint(c.Team);
                    return;
                }
                if (g.State == GoalState.Dropped && now >= g.Timer) { HomeFlag(g); GoalNews($"De vlag van {TeamNames[g.Team]} staat weer thuis", g.Team); continue; }
                var near = Players.Values.Where(p => p.Alive && p.Team >= 0 && Near(p.Pos, g.Pos, GoalRules.TouchRadius) &&
                                                     (p.Team != g.Team || g.State == GoalState.Dropped))
                    .OrderBy(p => (p.Pos - g.Pos).sqrMagnitude).FirstOrDefault();
                if (near == null) continue;
                if (near.Team == g.Team)
                {
                    HomeFlag(g);
                    GoalNews($"{near.Name} brengt de vlag van {TeamNames[g.Team]} terug", g.Team, near.Id);
                }
                else
                {
                    g.State = GoalState.Moving; g.Who = near.Id; g.Progress = 0;
                    GoalNews($"{near.Name} heeft de vlag van {TeamNames[g.Team]}!", near.Team, near.Id);
                }
            }
        }

        void GoalTell(SPlayer p, string text)
        {
            if (!p.Bot) Net.I.SendToClient(p.Id, new PacketWriter(Msg.SGoalNews).S8(-1).U64(p.Id).Str(text));
        }

        static void HomeFlag(Goal g) { g.State = GoalState.Idle; g.Who = Nobody; g.Pos = g.Home; g.Progress = 0; }

        void DropFlag(Goal g, float now)
        {
            g.Who = Nobody; g.Progress = 0;
            if (!Physics.Raycast(g.Pos + Vector3.up * 0.8f, Vector3.down, out var hit, 30f, _mapMask, QueryTriggerInteraction.Ignore) || hit.point.y < Map.KillY)
            {
                HomeFlag(g);
                return;
            }
            g.State = GoalState.Dropped; g.Pos = hit.point; g.Timer = now + GoalRules.FlagReturn;
            GoalNews($"De vlag van {TeamNames[g.Team]} ligt op de grond", g.Team);
        }

        // ------------------------------------------------------------ Zones

        /// <summary>Progress loopt van -1 (team 2) tot +1 (team 1). Door de 0 heen = weer van niemand.</summary>
        void TickZones(float now)
        {
            float dt = Time.deltaTime;
            foreach (var g in _goals)
            {
                int n0 = 0, n1 = 0;
                foreach (var p in Players.Values)
                    if (p.Alive && Near(p.Pos, g.Pos, g.Radius)) { if (p.Team == 0) n0++; else if (p.Team == 1) n1++; }
                int diff = Mathf.Clamp(n0 - n1, -GoalRules.MaxCapturers, GoalRules.MaxCapturers);
                float hold = g.Team == 0 ? 1f : g.Team == 1 ? -1f : 0f;
                if (diff != 0) g.Progress = Mathf.Clamp(g.Progress + diff * dt / GoalRules.CaptureTime, -1f, 1f);
                else if (n0 == 0) g.Progress = Mathf.MoveTowards(g.Progress, hold, 0.5f * dt / GoalRules.CaptureTime);
                g.State = n0 > 0 && n1 > 0 ? GoalState.Finding : Mathf.Abs(g.Progress - hold) > 0.01f ? GoalState.Moving : GoalState.Idle;

                string name = ((char)('A' + g.Sub)).ToString();
                if ((g.Team == 0 && g.Progress <= 0) || (g.Team == 1 && g.Progress >= 0))
                {
                    GoalNews($"{TeamNames[g.Team]} is zone {name} kwijt", 1 - g.Team);
                    g.Team = -1;
                }
                int full = g.Progress >= 1f ? 0 : g.Progress <= -1f ? 1 : -1;
                if (full < 0 || g.Team == full) continue;
                g.Team = full;
                foreach (var p in Players.Values) if (p.Alive && p.Team == full && Near(p.Pos, g.Pos, g.Radius)) AddPoint(p);
                GoalNews($"{TeamNames[full]} heeft zone {name}", full);
            }
            if (now < _nextZonePoint) return;
            _nextZonePoint += GoalRules.ZonePointEvery;
            int a = _goals.Count(g => g.Team == 0), b = _goals.Count(g => g.Team == 1);
            if (a + b == 0) return;
            TeamScores[0] += a; TeamScores[1] += b;
            _rosterDirty = true;
            if (ScoreLimit > 0 && Mathf.Max(TeamScores[0], TeamScores[1]) >= ScoreLimit) EndRound(); else SendRound(ulong.MaxValue);
        }

        // ------------------------------------------------------------ Laatste Team

        /// <summary>Mag deze speler nu het veld in? Alleen in Laatste Team soms niet.</summary>
        bool CanSpawn(SPlayer p) => !LastTeam || _duel == Duel.Warmup || (_duel == Duel.Running && !p.Out && Now - _duelAt < 8f);

        int Fighters(int team) => Players.Values.Count(p => p.Team == team && p.ChoseWeapon);

        void TickDuel(float now)
        {
            int f0 = Fighters(0), f1 = Fighters(1);
            if (_duel != Duel.Warmup && (f0 == 0 || f1 == 0))
            {
                _duel = Duel.Warmup;      // niemand meer om tegen te spelen: vrij rondlopen
                _roundEndsAt = float.MaxValue;
                SendRound(ulong.MaxValue);
            }
            switch (_duel)
            {
                case Duel.Warmup: if (f0 > 0 && f1 > 0) StartDuel(now); break;
                case Duel.Pause: if (now >= _duelAt) StartDuel(now); break;
                case Duel.Running:
                    if (now - _duelAt < 1.5f) break;
                    int a = Players.Values.Count(p => p.Team == 0 && p.Alive), b = Players.Values.Count(p => p.Team == 1 && p.Alive);
                    if (a > 0 && b > 0) break;
                    EndDuel(a > 0 ? 0 : b > 0 ? 1 : -1, "");
                    break;
            }
        }

        void StartDuel(float now)
        {
            _duel = Duel.Running;
            _duelAt = now;
            _roundEndsAt = now + GoalRules.DuelTime;
            foreach (var p in Players.Values)
            {
                p.Out = false;
                if (p.Team < 0 || !p.ChoseWeapon) continue;
                p.Alive = false;
                Spawn(p);
            }
            GoalNews($"Ronde {TeamScores[0] + TeamScores[1] + 1}: schakel het andere team uit", -1);
            SendRound(ulong.MaxValue);
        }

        /// <summary>Tijd om: het team met de meeste overlevenden wint, bij gelijk het meeste leven.</summary>
        void DuelTimeUp()
        {
            if (_duel != Duel.Running) return;
            int Count(int t) => Players.Values.Where(p => p.Team == t && p.Alive).Sum(p => 1000 + p.Hp);
            int a = Count(0), b = Count(1);
            EndDuel(a > b ? 0 : b > a ? 1 : -1, "Tijd om. ");
        }

        void EndDuel(int winner, string why)
        {
            _duel = Duel.Pause;
            _duelAt = Now + GoalRules.DuelPause;
            _roundEndsAt = float.MaxValue;
            GoalNews(why + (winner < 0 ? "Niemand wint deze ronde" : $"Ronde voor {TeamNames[winner]}"), winner);
            if (winner < 0) { SendRound(ulong.MaxValue); return; }
            foreach (var p in Players.Values) if (p.Team == winner && p.Alive) AddPoint(p);
            TeamPoint(winner);
        }

        // ------------------------------------------------------------ versturen

        void SendGoals()
        {
            var w = new PacketWriter(Msg.SGoals).U8(_goals.Count);
            foreach (var g in _goals)
                w.I(g.Id).U8((int)g.Kind).S8(g.Team).U8((int)g.State).U8(g.Sub).V3(g.Pos).Angle(g.Yaw)
                 .S8(Mathf.RoundToInt(g.Progress * 100f)).U8(Mathf.RoundToInt(g.Radius * 10f)).U64(g.Who);
            Net.I.SendToAll(w, false);
        }

        // ------------------------------------------------------------ bots

        /// <summary>Waar moet deze bot nu meteen heen? null = niks dringends.</summary>
        Vector3? Urgent(SPlayer b)
        {
            if (Modes.Current == Modes.Rescue)
            {
                int with = Followers(b);
                Goal see = null; float bd = with > 0 ? 3f : 6f;
                if (with < GoalRules.MaxFollowers)
                    foreach (var g in _goals)
                    {
                        if (g.Kind != GoalKind.Person || g.State == GoalState.Moving || (g.State == GoalState.Finding && g.Who != b.Id)) continue;
                        float d = Vector3.Distance(b.Pos, g.Pos);
                        if (d >= bd || Physics.Linecast(EyePos(b), g.Pos + Vector3.up * 0.7f, _mapMask, QueryTriggerInteraction.Ignore)) continue;
                        see = g; bd = d;
                    }
                return see != null ? see.Pos : with > 0 ? _bases[b.Team].pos : (Vector3?)null;
            }
            if (Modes.Current == Modes.Flag)
            {
                var own = _goals.FirstOrDefault(g => g.Team == b.Team);
                var other = _goals.FirstOrDefault(g => g.Team != b.Team);
                if (own == null || other == null) return null;
                if (own.State == GoalState.Dropped) return own.Pos;
                if (other.Who == b.Id) return own.Home;
                // Zo dichtbij: ervoor rennen
                if (other.State == GoalState.Dropped || (other.State == GoalState.Idle && Vector3.Distance(b.Pos, other.Pos) < 16f)) return other.Pos;
            }
            return null;
        }

        /// <summary>Vlaggenroof: achter de drager van je eigen vlag aan. Anders houden beide teams elkaars
        /// vlag vast en scoort niemand. Een op de vier blijft voor de andere vlag gaan als die er nog staat.</summary>
        bool Hunts(SPlayer b)
        {
            if (Modes.Current != Modes.Flag) return false;
            var own = _goals.FirstOrDefault(g => g.Team == b.Team);
            var other = _goals.FirstOrDefault(g => g.Team != b.Team);
            return own != null && other != null && own.State == GoalState.Moving && other.Who != b.Id
                && (b.Id % 4 != 1 || other.State == GoalState.Moving);
        }

        bool NearOwnFlag(SPlayer b) => Vector3.Distance(b.Pos, _goals.First(g => g.Team == b.Team).Pos) < 15f;

        Vector3 Wander(SPlayer b)
        {
            Vector3 Around(Vector3 p, float r)
            {
                var o = Random.insideUnitCircle * r;
                int n = _nav.Nearest(p + new Vector3(o.x, 0, o.y), 2.5f);
                return n >= 0 ? _nav.Nodes[n] : p;
            }
            switch (Modes.Current)
            {
                // Meestal zomaar door het gebouw: een bot weet niet waar de verstopplekken zijn, en jij wilt ook wat vinden
                case Modes.Rescue when _spots.Count > 0 && Random.value < 0.1f:
                {
                    var p = _spots[Random.Range(0, _spots.Count)].pos;
                    for (int i = 0; i < 2; i++)      // liever een plek in de buurt
                    {
                        var q = _spots[Random.Range(0, _spots.Count)].pos;
                        if ((q - b.Pos).sqrMagnitude > 9f && (q - b.Pos).sqrMagnitude < (p - b.Pos).sqrMagnitude) p = q;
                    }
                    return p;
                }
                case Modes.Flag when _goals.Count == 2:
                    if (Hunts(b)) return _goals.First(g => g.Team == b.Team).Pos;
                    if (b.Id % 4 == 0) return Around(_bases[b.Team].pos, 8f);     // één op de vier bewaakt
                    var flag = _goals.First(g => g.Team != b.Team);
                    return flag.State == GoalState.Moving ? Around(flag.Pos, 5f) : flag.Pos;
                case Modes.Zones when _goals.Count > 0:
                {
                    var g = _goals.OrderBy(z => (Vector3.Distance(z.Pos, b.Pos) + 6f) * (z.Team == b.Team && z.State == GoalState.Idle ? 4f : 1f) * Random.Range(0.5f, 1.5f)).First();
                    return Around(g.Pos, 2.5f);
                }
                case Modes.LastTeam:
                {
                    var foes = Players.Values.Where(o => o.Alive && o.Team >= 0 && o.Team != b.Team).ToList();
                    if (foes.Count > 0 && Random.value < 0.5f) return Around(foes[Random.Range(0, foes.Count)].Pos, 4f);
                    break;
                }
            }
            return Map.BotPoints.Count > 0 ? Map.BotPoints[Random.Range(0, Map.BotPoints.Count)] : _nav.Nodes[Random.Range(0, _nav.Nodes.Count)];
        }

        /// <summary>Looprichting (lengte 1 of 0) langs de route naar het doel van deze bot.</summary>
        Vector3 BotRoute(SPlayer b, float now, out bool urgent)
        {
            var br = b.Brain;
            urgent = br.Busy;
            if (_nav == null) return Vector3.zero;
            if (now >= br.NextLook)
            {
                br.NextLook = now + Random.Range(0.4f, 0.6f);
                var go = Urgent(b);
                if (br.Busy && !go.HasValue) br.NextRoute = 0;
                br.Busy = go.HasValue;
                if (go.HasValue && (now >= br.NextRoute || (go.Value - br.Target).sqrMagnitude > 1f)) SetRoute(b, go.Value, now + 6f);
                bool hunt = Hunts(b);
                if (hunt != br.Hunt || (hunt && Vector3.Distance(_goals.First(g => g.Team == b.Team).Pos, br.Target) > 4f)) br.NextRoute = 0;   // de drager loopt door: route bijstellen
                br.Hunt = hunt;
            }
            if (!br.Busy && now >= br.NextRoute) SetRoute(b, Wander(b), now + 25f);
            while (br.PathAt < br.Path.Count)
            {
                var to = br.Path[br.PathAt] - b.Pos; to.y = 0;
                if (to.magnitude > 0.3f) return to.normalized;
                if (++br.PathAt >= br.Path.Count && !br.Busy) br.NextRoute = now + Random.Range(0.8f, Modes.Current == Modes.Zones ? 7f : 2f);   // aangekomen: even rondkijken
            }
            return Vector3.zero;
        }

        void SetRoute(SPlayer b, Vector3 goal, float until)
        {
            var br = b.Brain;
            br.Target = goal; br.PathAt = 0; br.NextRoute = until;
            if (!_nav.Path(b.Pos, goal, br.Path)) { br.Path.Clear(); br.NextRoute = Now + 1f; }
        }

        /// <summary>Zet een stap; loopt hij ergens tegenaan, dan terug naar het raster en een nieuwe route.</summary>
        void StepBot(SPlayer b, Vector3 vel, float dt)
        {
            if (vel.sqrMagnitude < 0.001f) return;
            var step = vel * dt;
            if (!Physics.SphereCast(b.Pos + Vector3.up * 0.9f, 0.25f, step.normalized, out _, step.magnitude + 0.06f, _mapMask, QueryTriggerInteraction.Ignore)) { b.Pos += step; return; }
            int n = _nav.Nearest(b.Pos, 1.5f);
            if (n >= 0) b.Pos = Vector3.MoveTowards(b.Pos, _nav.Nodes[n], vel.magnitude * dt);
            b.Brain.Strafe = -b.Brain.Strafe;
            b.Brain.NextRoute = Mathf.Min(b.Brain.NextRoute, Now + 0.5f);
        }
    }
}
