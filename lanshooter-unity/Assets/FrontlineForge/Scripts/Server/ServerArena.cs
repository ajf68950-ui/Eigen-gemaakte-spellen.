using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Overdrive, de snelle ieder-voor-zich-modus: oppakplekken, powerups, armor,
    /// wapens wisselen, raketten met klap, frags en series, en slimmere bots.
    /// Hoort bij ServerGame (zelfde klasse); alleen actief als Modes.Arena aan staat.
    /// </summary>
    public partial class ServerGame
    {
        /// <summary>Extra gegevens van een speler in Overdrive.</summary>
        public class ArenaState
        {
            public int Armor, LastSeq, Streak, Multi;
            public readonly Dictionary<string, int> Ammo = new Dictionary<string, int>();
            public readonly float[] Power = new float[(int)Power_Count];
            public float ProtectUntil, LastFrag = -99, NextDecay, NextSend, RegenRest;
            public bool Dirty;
        }
        const int Power_Count = (int)Power.Count;

        class Item
        {
            public int Id; public ItemKind Kind; public Vector3 Pos; public bool Active = true, RandomPower, Dropped;
            public float RespawnAt, ExpireAt, PowerLeft; public int Ammo;
        }

        class Rocket { public int Id; public ulong Owner; public Vector3 Pos, Vel; public float Die; public bool Triple; }

        readonly List<Item> _items = new List<Item>();
        readonly List<Rocket> _rockets = new List<Rocket>();
        readonly List<int> _spawnNodes = new List<int>();
        NavGrid _nav;
        int _nextItemId, _nextRocketId, _mapFrame;
        bool _arenaReady, _firstFrag, _sudden, _oneToGo;
        ulong _leader = ulong.MaxValue, _winnerId = ulong.MaxValue;

        static bool Arena => Modes.Arena;
        int MaxOnTeam(int team) => Arena ? (team == 0 ? ArenaRules.MaxPlayers : 0) : Msg.MaxPerTeam;
        static bool Hostile(SPlayer a, SPlayer b) => a != b && b.Team >= 0 && (Arena || FriendlyFire || a.Team != b.Team);
        static bool Has(SPlayer p, Power power) => Arena && p.A.Power[(int)power] > Now;

        // ------------------------------------------------------------ modus kiezen en opzetten

        /// <summary>Andere modus (admin). Iedereen blijft erin; de ronde begint opnieuw.</summary>
        public void SetMode(string mode)
        {
            if (!Modes.IsValid(mode) || mode == Modes.Current) return;
            Modes.Current = mode;
            ScoreLimit = Modes.DefaultScoreLimit(mode);
            foreach (var b in Players.Values.Where(p => p.Bot).ToList()) Players.Remove(b.Id);
            int n = 0;
            foreach (var p in Players.Values.Where(p => p.Team >= 0).OrderBy(p => p.Id))
            {
                p.Team = Arena ? 0 : n++ % 2;
                if (!Weapons.IsValid(p.Weapon)) p.Weapon = Weapons.Default;
                p.ChoseWeapon = true;
            }
            LoadMap(MapId);
            BalanceBots();
            Text("Modus: " + Modes.NameOf(mode));
        }

        /// <summary>
        /// Pas een paar frames na het laden: de oude map verdwijnt in Unity pas aan het
        /// eind van de frame en zou anders nog in de weg staan.
        /// </summary>
        void SetupArena()
        {
            _arenaReady = true;
            Physics.SyncTransforms();
            _nav = NavGrid.Build(Map, _mapMask);
            _spawnNodes.Clear();
            BuildItems();
            BuildSpawns();
            SendItems(ulong.MaxValue);
            Debug.Log($"[Overdrive] {_items.Count} oppakplekken, {_spawnNodes.Count} spawnplekken.");
        }

        void ResetArena()
        {
            _rockets.Clear();
            _firstFrag = _sudden = _oneToGo = false;
            _leader = _winnerId = ulong.MaxValue;
            if (!_arenaReady) return;
            _items.RemoveAll(i => i.Dropped);
            foreach (var i in _items) ResetItem(i);
            SendItems(ulong.MaxValue);
        }

        static void ResetItem(Item i)
        {
            i.Active = !Items.IsPower(i.Kind) && !i.RandomPower;
            i.RespawnAt = i.Active ? 0 : Now + ArenaRules.PowerFirst;
        }

        // ------------------------------------------------------------ oppakplekken

        void BuildItems()
        {
            _items.Clear();
            var root = Map.Root != null ? Map.Root.GetComponentsInChildren<MapMarker>(true) : new MapMarker[0];
            foreach (var m in root)
            {
                if (m.Type != MapMarker.Kind.Pickup) continue;
                if (!Items.TryParse(m.Item, out var kind, out bool rnd)) { Debug.LogWarning("[Overdrive] Onbekend item in de map: " + m.Item); continue; }
                AddItem(kind, m.transform.position, rnd);
            }
            if (_items.Count > 0 || _nav == null) return;

            // Geen eigen plekken in de map: zelf verdelen. Eerst de botpunten (midden in kamers),
            // dan aanvullen met plekken die overal zo ver mogelijk vandaan liggen.
            var spots = new List<Vector3>();
            void Try(Vector3 p, float minDist)
            {
                foreach (var s in spots) if ((s - p).sqrMagnitude < minDist * minDist) return;
                spots.Add(p);
            }
            foreach (var bp in Map.BotPoints)
            {
                int n = _nav.Nearest(bp, 2.5f, 8);
                if (n < 0) n = _nav.Nearest(bp, 2.5f, 5);
                if (n >= 0) Try(_nav.Nodes[n], 3f);
            }
            var center = Vector3.zero;
            foreach (var s in spots) center += s;
            if (spots.Count > 0) center /= spots.Count; else center = _nav.Nodes[0];
            int want = Mathf.Clamp(_nav.Nodes.Count / 200, 20, 44);
            if (spots.Count > want) spots = Spread(spots, want, center);
            else if (spots.Count < want)
            {
                var open = new List<Vector3>();
                for (int i = 0; i < _nav.Nodes.Count; i += 3) if (_nav.Openness(i) == 8) open.Add(_nav.Nodes[i]);
                Fill(spots, open, want, 4f);
            }

            // Belangrijkste spullen ver uit elkaar, de rest vult de gaten.
            var order = Spread(spots, spots.Count, center);
            ItemKind[] major =
            {
                ItemKind.Triple, ItemKind.Triple, ItemKind.Rocket, ItemKind.Mega, ItemKind.ArmorHeavy, ItemKind.Sniper, ItemKind.Shotgun,
                ItemKind.Rifle, ItemKind.Smg, ItemKind.Armor, ItemKind.HealthBig, ItemKind.Rocket, ItemKind.Ammo, ItemKind.Shotgun,
            };
            ItemKind[] minor = { ItemKind.Health, ItemKind.Ammo, ItemKind.Shard, ItemKind.HealthBig, ItemKind.Rifle, ItemKind.Shard, ItemKind.Ammo, ItemKind.Smg, ItemKind.Health, ItemKind.Armor };
            for (int i = 0; i < order.Count; i++)
                AddItem(i < major.Length ? major[i] : minor[(i - major.Length) % minor.Length], order[i], i < 2);
        }

        /// <summary>Kiest er n, steeds de plek die het verst van alle gekozen plekken ligt.</summary>
        static List<Vector3> Spread(List<Vector3> from, int n, Vector3 start)
        {
            var left = new List<Vector3>(from);
            var res = new List<Vector3>();
            if (left.Count == 0) return res;
            var first = left.OrderBy(p => (p - start).sqrMagnitude).First();
            left.Remove(first); res.Add(first);
            while (res.Count < n && left.Count > 0)
            {
                int bi = 0; float bd = -1;
                for (int i = 0; i < left.Count; i++)
                {
                    float d = float.MaxValue;
                    foreach (var r in res) d = Mathf.Min(d, (r - left[i]).sqrMagnitude);
                    if (d > bd) { bd = d; bi = i; }
                }
                res.Add(left[bi]); left.RemoveAt(bi);
            }
            return res;
        }

        static void Fill(List<Vector3> spots, List<Vector3> from, int want, float minDist)
        {
            if (from.Count == 0) return;
            if (spots.Count == 0) spots.Add(from[0]);
            var dist = new float[from.Count];
            for (int i = 0; i < from.Count; i++) { dist[i] = float.MaxValue; foreach (var s in spots) dist[i] = Mathf.Min(dist[i], (s - from[i]).sqrMagnitude); }
            while (spots.Count < want)
            {
                int bi = 0;
                for (int i = 1; i < from.Count; i++) if (dist[i] > dist[bi]) bi = i;
                if (dist[bi] < minDist * minDist) return;
                spots.Add(from[bi]);
                for (int i = 0; i < from.Count; i++) dist[i] = Mathf.Min(dist[i], (from[bi] - from[i]).sqrMagnitude);
            }
        }

        Item AddItem(ItemKind kind, Vector3 pos, bool randomPower)
        {
            var i = new Item { Id = ++_nextItemId, Kind = kind, Pos = pos, RandomPower = randomPower };
            ResetItem(i);
            _items.Add(i);
            return i;
        }

        void BuildSpawns()
        {
            if (_nav == null) return;
            var open = new List<Vector3>();
            for (int i = 0; i < _nav.Nodes.Count; i += 2) if (_nav.Openness(i) == 8) open.Add(_nav.Nodes[i]);
            // Binnen het gebied van de botpunten blijven, anders begin je ergens achteraf.
            if (Map.BotPoints.Count > 0)
                open.RemoveAll(p => Map.BotPoints.Min(b => (b - p).sqrMagnitude) > 100f);
            var spots = new List<Vector3>();
            foreach (var bp in Map.BotPoints)
            {
                int n = _nav.Nearest(bp, 2.5f, 8);
                if (n >= 0 && spots.All(s => (s - _nav.Nodes[n]).sqrMagnitude > 16f)) spots.Add(_nav.Nodes[n]);
            }
            Fill(spots, open, 32, 3f);
            foreach (var s in spots) _spawnNodes.Add(_nav.Nearest(s, 1f));
            _spawnNodes.RemoveAll(n => n < 0);
        }

        (Vector3 pos, float yaw) ArenaSpawnPoint(SPlayer p)
        {
            if (_spawnNodes.Count == 0) return Map.Spawns[Random.Range(0, 2)].DefaultIfEmpty((Vector3.up, 0f)).First();
            int best = _spawnNodes[0]; float bestScore = float.MinValue;
            foreach (int n in _spawnNodes)
            {
                var pos = _nav.Nodes[n];
                float near = 40f, score = Random.value * 10f;
                foreach (var o in Players.Values)
                {
                    if (!o.Alive || o == p) continue;
                    float d = Vector3.Distance(o.Pos, pos);
                    near = Mathf.Min(near, d);
                    if (d < 30f && !Physics.Linecast(EyePos(o), pos + Vector3.up * 1.4f, _mapMask, QueryTriggerInteraction.Ignore)) score -= 12f;
                }
                score += Mathf.Min(near, 25f) - (near < 2f ? 100f : 0f);
                if (score > bestScore) { bestScore = score; best = n; }
            }
            // Kijk de kant op waar het meeste ruimte is.
            var at = _nav.Nodes[best]; float yaw = 0, far = -1;
            for (int a = 0; a < 360; a += 45)
            {
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                float d = Physics.Raycast(at + Vector3.up * 1.4f, dir, out var hit, 40f, _mapMask, QueryTriggerInteraction.Ignore) ? hit.distance : 40f;
                if (d > far) { far = d; yaw = a; }
            }
            return (at + Vector3.up * 0.05f, yaw);
        }

        void ArenaSpawned(SPlayer p)
        {
            var a = p.A;
            a.Armor = 0; a.LastSeq = 0; a.Streak = a.Multi = 0; a.RegenRest = 0;
            System.Array.Clear(a.Power, 0, a.Power.Length);
            a.Ammo.Clear();
            a.Ammo[Weapons.ArenaStart] = 999;
            p.Weapon = Weapons.ArenaStart;
            p.Mag = 999; p.Reserve = 0;
            a.ProtectUntil = Now + ArenaRules.SpawnProtection;
            a.Dirty = true;
        }

        // ------------------------------------------------------------ oppakken

        void TickArena(float now)
        {
            if (!_arenaReady)
            {
                if (Time.frameCount <= _mapFrame + 2) return;
                SetupArena();
            }
            for (int n = _items.Count - 1; n >= 0; n--)
            {
                var i = _items[n];
                if (i.Dropped && now >= i.ExpireAt) { RemoveItem(i); continue; }
                if (!i.Active)
                {
                    if (now < i.RespawnAt) continue;
                    if (i.RandomPower)
                    {
                        i.Kind = Items.OfPower(Random.Range(0, Power_Count));
                        for (int t = 0; t < 4 && _items.Any(o => o != i && o.Active && o.Kind == i.Kind); t++) i.Kind = Items.OfPower(Random.Range(0, Power_Count));
                    }
                    i.Active = true;
                    if (Items.IsPower(i.Kind)) Announce(ulong.MaxValue, Items.Get(i.Kind).Name + " ligt klaar!", 1, i.Kind);
                    SendItem(i);
                }
                if (_roundOver) continue;
                foreach (var p in Players.Values)
                {
                    if (!p.Alive) continue;
                    var d = p.Pos - i.Pos;
                    if (d.x * d.x + d.z * d.z > 0.95f * 0.95f || d.y > 1.4f || d.y < -1.6f) continue;
                    if (!Take(p, i, now)) continue;
                    if (!p.Bot) Net.I.SendToClient(p.Id, new PacketWriter(Msg.SPickup).U8((int)i.Kind));
                    p.A.Dirty = true;
                    if (i.Dropped) { RemoveItem(i); break; }
                    i.Active = false;
                    i.RespawnAt = now + (Items.IsPower(i.Kind) ? ArenaRules.PowerRespawn : Items.Get(i.Kind).Respawn);
                    SendItem(i);
                    break;
                }
            }
            TickRockets(Time.deltaTime);
            foreach (var p in Players.Values)
            {
                if (!p.Alive) continue;
                var a = p.A;
                if (now >= a.NextDecay)
                {
                    a.NextDecay = now + 1f;
                    if (p.Hp > ArenaRules.SoftMax && !Has(p, Power.Regen)) { p.Hp--; a.Dirty = true; }
                    if (a.Armor > ArenaRules.SoftMax) { a.Armor--; a.Dirty = true; }
                }
                if (Has(p, Power.Regen) && p.Hp < ArenaRules.HardMax)
                {
                    a.RegenRest += ArenaRules.RegenPerSec * Time.deltaTime;
                    int add = (int)a.RegenRest;
                    if (add > 0) { a.RegenRest -= add; p.Hp = Mathf.Min(ArenaRules.HardMax, p.Hp + add); a.Dirty = true; }
                }
                if (a.Dirty && now >= a.NextSend) SendArena(p);
            }
        }

        bool Take(SPlayer p, Item i, float now)
        {
            var a = p.A; var def = Items.Get(i.Kind);
            switch (i.Kind)
            {
                case ItemKind.Health:
                case ItemKind.HealthBig:
                    if (p.Hp >= ArenaRules.SoftMax) return false;
                    p.Hp = Mathf.Min(ArenaRules.SoftMax, p.Hp + def.Amount);
                    return true;
                case ItemKind.Mega:
                    if (p.Hp >= ArenaRules.HardMax) return false;
                    p.Hp = Mathf.Min(ArenaRules.HardMax, p.Hp + def.Amount);
                    return true;
                case ItemKind.Shard:
                case ItemKind.Armor:
                case ItemKind.ArmorHeavy:
                    if (a.Armor >= ArenaRules.HardMax) return false;
                    a.Armor = Mathf.Min(ArenaRules.HardMax, a.Armor + def.Amount);
                    return true;
                case ItemKind.Ammo:
                {
                    bool any = false;
                    foreach (var w in a.Ammo.Keys.ToList())
                    {
                        if (w == Weapons.ArenaStart) continue;
                        var d = Weapons.Get(w);
                        if (a.Ammo[w] >= d.Reserve) continue;
                        a.Ammo[w] = Mathf.Min(d.Reserve, a.Ammo[w] + Mathf.CeilToInt(d.Mag * 0.6f));
                        any = true;
                    }
                    p.Mag = a.Ammo[p.Weapon];
                    return any;
                }
            }
            if (def.Weapon != null)
            {
                var d = Weapons.Get(def.Weapon);
                a.Ammo.TryGetValue(def.Weapon, out int have);
                bool owned = a.Ammo.ContainsKey(def.Weapon);
                if (owned && have >= d.Reserve) return false;
                a.Ammo[def.Weapon] = Mathf.Min(d.Reserve, have + (i.Dropped ? i.Ammo : d.Mag));
                p.Mag = a.Ammo[p.Weapon];
                return true;
            }
            if (def.Power >= 0)
            {
                float left = i.Dropped ? i.PowerLeft : ArenaRules.PowerTime;
                a.Power[def.Power] = Mathf.Max(a.Power[def.Power], now) + left;
                Announce(ulong.MaxValue, $"{p.Name} heeft {def.Name}!", 2, i.Kind, p.Id);
                return true;
            }
            return false;
        }

        void RemoveItem(Item i)
        {
            _items.Remove(i);
            Net.I.SendToAll(new PacketWriter(Msg.SItemGone).I(i.Id));
        }

        void Drop(SPlayer p)
        {
            var at = p.Pos;
            if (Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out var hit, 30f, _mapMask, QueryTriggerInteraction.Ignore)) at = hit.point;
            else return;
            var kind = Items.OfWeapon(p.Weapon);
            if (kind != null && p.Mag > 0 && p.Weapon != Weapons.ArenaStart)
                DropItem(kind.Value, at, i => i.Ammo = Mathf.Max(1, p.Mag / 2));
            int side = 0;
            for (int k = 0; k < Power_Count; k++)
            {
                float left = p.A.Power[k] - Now;
                if (left < 3f) continue;
                DropItem(Items.OfPower(k), at + Quaternion.Euler(0, 72f * side++, 0) * Vector3.forward * 0.5f, i => i.PowerLeft = left);
            }
            System.Array.Clear(p.A.Power, 0, Power_Count);
        }

        void DropItem(ItemKind kind, Vector3 pos, System.Action<Item> fill)
        {
            var i = new Item { Id = ++_nextItemId, Kind = kind, Pos = pos, Dropped = true, ExpireAt = Now + 20f };
            fill(i);
            _items.Add(i);
            SendItem(i);
        }

        // ------------------------------------------------------------ schieten

        void SwitchWeapon(SPlayer p, string weapon)
        {
            if (!Arena || !p.Alive || weapon == p.Weapon || weapon == null || !p.A.Ammo.TryGetValue(weapon, out int ammo)) return;
            p.Weapon = weapon; p.Mag = ammo;
            p.NextFire = Now + Mathf.Clamp(p.NextFire - Now, ArenaRules.SwitchTime, 0.5f);
            p.A.Dirty = true;
            _rosterDirty = true;
        }

        void FireArena(SPlayer p, Vector3 origin, Vector3 dir, int seq)
        {
            var d = Weapons.Get(p.Weapon);
            var a = p.A;
            a.LastSeq = seq;
            a.Dirty = true;
            if (!p.Alive || p.Team < 0 || _roundOver) return;
            float interval = d.Interval / (Has(p, Power.Turbo) ? ArenaRules.TurboFire : 1f);
            if (p.Mag <= 0 || Now < p.NextFire - interval * 0.35f || dir.sqrMagnitude < 0.5f) return;
            dir.Normalize();
            if ((origin - EyePos(p)).magnitude > 2.5f) origin = EyePos(p);
            if (p.Weapon != Weapons.ArenaStart) a.Ammo[p.Weapon] = --p.Mag;
            p.NextFire = Mathf.Max(Now, p.NextFire) + interval;
            a.ProtectUntil = 0;

            if (p.Weapon == "rocket")
            {
                var r = new Rocket { Id = ++_nextRocketId, Owner = p.Id, Pos = origin, Vel = dir * ArenaRules.RocketSpeed, Die = Now + 6f, Triple = Has(p, Power.Triple) };
                _rockets.Add(r);
                Net.I.SendToAll(new PacketWriter(Msg.SRocket).I(r.Id).U64(p.Id).V3(r.Pos).V3(r.Vel));
                return;
            }

            float when = Now - Mathf.Clamp(InterpDelay + (p.Bot ? 0f : Net.I.Rtt(p.Id) / 2000f), 0f, HistoryTime);
            ulong except = p.Bot ? ulong.MaxValue : p.Id;
            if (p.Weapon == "shotgun")
            {
                var fx = new PacketWriter(Msg.SPellets).U64(p.Id).V3(origin).U8(ArenaRules.Pellets);
                var hits = new Dictionary<SPlayer, (float dmg, bool head)>();
                for (int i = 0; i < ArenaRules.Pellets; i++)
                {
                    var v = Trace(p, origin, Weapons.Pellet(dir, seq, i, d.SpreadHip), d.Range, when, out var end, out bool head, out float dist);
                    fx.V3(end);
                    if (v == null) continue;
                    hits.TryGetValue(v, out var h);
                    hits[v] = (h.dmg + Weapons.DamageAt(p.Weapon, dist, head), h.head || head);
                }
                Net.I.SendToAll(fx, false, except);
                foreach (var h in hits) ArenaDamage(h.Key, p, h.Value.dmg, h.Value.head, "shotgun");
                return;
            }
            var victim = Trace(p, origin, dir, d.Range, when, out var stop, out bool hs, out float at);
            Net.I.SendToAll(new PacketWriter(Msg.SShot).U64(p.Id).V3(origin).V3(stop).B(victim != null).Str(p.Weapon), false, except);
            if (victim != null) ArenaDamage(victim, p, Weapons.DamageAt(p.Weapon, at, hs), hs, p.Weapon);
        }

        void ArenaDamage(SPlayer victim, SPlayer attacker, float dmg, bool headshot, string weapon, bool triple = false)
        {
            if (!victim.Alive || _roundOver) return;
            if (Now < victim.A.ProtectUntil && victim != attacker) return;
            if (triple || (weapon != "rocket" && Has(attacker, Power.Triple))) dmg *= ArenaRules.TripleMult;
            if (victim == attacker) dmg *= ArenaRules.SelfDamage;
            if (Has(victim, Power.Shield)) dmg *= ArenaRules.ShieldMult;
            int total = Mathf.Max(1, Mathf.RoundToInt(dmg));
            int absorbed = Mathf.Min(victim.A.Armor, Mathf.CeilToInt(total * ArenaRules.ArmorAbsorb));
            victim.A.Armor -= absorbed;
            victim.A.Dirty = true;
            Damage(victim, attacker, total - absorbed, headshot, weapon);
        }

        void TickRockets(float dt)
        {
            for (int n = _rockets.Count - 1; n >= 0; n--)
            {
                if (n >= _rockets.Count) continue;   // ronde net afgelopen: lijst is geleegd
                var r = _rockets[n];
                Players.TryGetValue(r.Owner, out var owner);
                float speed = r.Vel.magnitude, step = speed * dt;
                var dir = r.Vel / speed;
                bool boom = Now >= r.Die || owner == null;
                SPlayer direct = null;
                if (Physics.Raycast(r.Pos, dir, out var hit, step + 0.05f, _mapMask, QueryTriggerInteraction.Ignore)) { step = Mathf.Max(0, hit.distance - 0.05f); boom = true; }
                foreach (var o in Players.Values)
                {
                    if (o.Id == r.Owner || !o.Alive) continue;
                    if (RayHitsPlayer(r.Pos, dir, o.Pos, o.Crouch, out float t, out _) && t <= step) { step = t; direct = o; boom = true; }
                }
                r.Pos += dir * step;
                if (!boom) continue;
                _rockets.RemoveAt(n);
                Explode(r, owner, direct, dir);
            }
        }

        void Explode(Rocket r, SPlayer owner, SPlayer direct, Vector3 dir)
        {
            Net.I.SendToAll(new PacketWriter(Msg.SBoom).I(r.Id).V3(r.Pos));
            if (owner == null) return;
            float full = Weapons.Get("rocket").Damage;
            foreach (var o in Players.Values.ToList())
            {
                if (!o.Alive) continue;
                float top = o.Crouch ? 1.1f : 1.6f;
                var near = o.Pos + Vector3.up * Mathf.Clamp(r.Pos.y - o.Pos.y, 0.1f, top);
                float dist = Mathf.Max(0, Vector3.Distance(near, r.Pos) - 0.3f);
                if (o == direct) dist = 0;
                if (dist > ArenaRules.SplashRadius) continue;
                if (o != direct && Physics.Linecast(r.Pos, near, _mapMask, QueryTriggerInteraction.Ignore) &&
                    Physics.Linecast(r.Pos, EyePos(o), _mapMask, QueryTriggerInteraction.Ignore)) continue;
                float f = 1f - dist / ArenaRules.SplashRadius;
                var away = o.Pos + Vector3.up * 0.95f - r.Pos;
                if (o == direct) away = dir + Vector3.up * 0.4f;
                var push = (away.normalized + Vector3.up * 0.25f).normalized * ArenaRules.KnockBack * Mathf.Lerp(0.4f, 1f, f);
                if (o.Bot) { if (o.Brain != null) { push.y = 0; o.Brain.Push = push; } }
                else Net.I.SendToClient(o.Id, new PacketWriter(Msg.SPush).V3(push));
                ArenaDamage(o, owner, full * (o == direct ? 1f : Mathf.Lerp(0.15f, 0.9f, f)), false, "rocket", r.Triple);
            }
        }

        // ------------------------------------------------------------ frags en series

        void ArenaKilled(SPlayer victim, SPlayer killer)
        {
            Drop(victim);
            if (killer == null || killer == victim) { victim.Kills--; }
            else
            {
                var a = killer.A;
                a.Streak++;
                a.Multi = Now - a.LastFrag < 3f ? a.Multi + 1 : 1;
                a.LastFrag = Now;
                string medal = null;
                if (!_firstFrag) medal = "Eerste frag!";
                if (a.Streak == 5) medal = "5 op rij: op dreef!";
                else if (a.Streak == 10) medal = "10 op rij: niet te stoppen!";
                else if (a.Streak == 15) medal = "15 op rij: overdrive!";
                if (a.Multi == 2) medal = "Dubbelslag!";
                else if (a.Multi == 3) medal = "Driedubbel!";
                else if (a.Multi > 3) medal = a.Multi + "x: slachting!";
                Announce(killer.Id, medal ?? "Frag: " + victim.Name, medal != null ? 3 : 4, ItemKind.Triple);
                if (a.Streak >= 10 && a.Streak % 5 == 0) Text($"{killer.Name} heeft {a.Streak} frags op rij!");
                if (victim.A.Streak >= 5) Text($"{killer.Name} stopt de serie van {victim.Name} ({victim.A.Streak}).");
                _firstFrag = true;
            }
            victim.A.Streak = 0;

            // Koploper en einde
            var top = Players.Values.Where(p => p.Team >= 0).OrderByDescending(p => p.Kills).Take(2).ToList();
            if (top.Count == 0) return;
            bool alone = top.Count == 1 || top[0].Kills > top[1].Kills;
            if (alone && top[0].Kills > 0 && _leader != top[0].Id)
            {
                if (_leader != ulong.MaxValue) Announce(_leader, "Je bent de koppositie kwijt", 6, ItemKind.Triple);
                _leader = top[0].Id;
                if (top[0].Kills > 1) Announce(_leader, "Je staat voor!", 5, ItemKind.Triple);
            }
            if (ScoreLimit > 0 && top[0].Kills >= ScoreLimit) EndRound();
            else if (_sudden && alone) EndRound();
            else if (ScoreLimit > 3 && top[0].Kills == ScoreLimit - 1 && !_oneToGo)
            {
                _oneToGo = true;
                Announce(ulong.MaxValue, $"{top[0].Name} heeft nog 1 frag nodig!", 5, ItemKind.Triple);
            }
        }

        /// <summary>Tijd om. Bij gelijke stand beslist de volgende frag.</summary>
        void ArenaTimeUp()
        {
            var top = Players.Values.Where(p => p.Team >= 0).OrderByDescending(p => p.Kills).Take(2).ToList();
            if (top.Count == 2 && top[0].Kills > 0 && top[0].Kills == top[1].Kills)
            {
                _sudden = true;
                _roundEndsAt = float.MaxValue;
                Announce(ulong.MaxValue, "Gelijke stand: de volgende frag wint!", 5, ItemKind.Triple);
                SendRound(ulong.MaxValue);
            }
            else EndRound();
        }

        SPlayer ArenaWinner()
        {
            var top = Players.Values.Where(p => p.Team >= 0).OrderByDescending(p => p.Kills).Take(2).ToList();
            if (top.Count == 0 || top[0].Kills <= 0 || (top.Count == 2 && top[0].Kills == top[1].Kills)) return null;
            return top[0];
        }

        // ------------------------------------------------------------ versturen

        /// <summary>Geluid: 1 powerup ligt klaar, 2 powerup gepakt, 3 medaille, 4 frag, 5 voor, 6 achter.</summary>
        void Announce(ulong to, string text, int sound, ItemKind color, ulong who = 0)
        {
            if (to != ulong.MaxValue && to >= BotIdBase) return;
            var w = new PacketWriter(Msg.SAnnounce).U8(sound).U8((int)color).U64(who).Str(text);
            if (to == ulong.MaxValue) Net.I.SendToAll(w); else Net.I.SendToClient(to, w);
        }

        static void WriteItem(PacketWriter w, Item i) => w.I(i.Id).U8((int)i.Kind).V3(i.Pos).B(i.Active).B(i.RandomPower);
        void SendItem(Item i) { var w = new PacketWriter(Msg.SItem); WriteItem(w, i); Net.I.SendToAll(w); }

        void SendItems(ulong to)
        {
            if (!Arena || !_arenaReady) return;
            var w = new PacketWriter(Msg.SItems).U8(Mathf.Min(_items.Count, 255));
            foreach (var i in _items.Take(255)) WriteItem(w, i);
            if (to == ulong.MaxValue) Net.I.SendToAll(w); else Net.I.SendToClient(to, w);
        }

        void SendArena(SPlayer p)
        {
            p.A.Dirty = false;
            p.A.NextSend = Now + 0.05f;
            if (p.Bot) return;
            var w = new PacketWriter(Msg.SArena).U8(p.Hp).U8(p.A.Armor).I(p.A.LastSeq).Str(p.Weapon);
            for (int i = 0; i < Power_Count; i++) w.F(Mathf.Max(0, p.A.Power[i] - Now));
            w.U8(p.A.Ammo.Count);
            foreach (var kv in p.A.Ammo) w.Str(kv.Key).I(kv.Value);
            Net.I.SendToClient(p.Id, w);
        }

        static int PowerFlags(SPlayer p)
        {
            int f = 0;
            if (Arena && p.Alive) for (int i = 0; i < Power_Count; i++) if (p.A.Power[i] > Now) f |= 1 << i;
            return f;
        }

        // ------------------------------------------------------------ bots

        void TickArenaBots(float now)
        {
            if (_nav == null || _roundOver) return;
            float dt = Time.deltaTime;
            foreach (var b in Players.Values.ToList())
            {
                if (!b.Bot || !b.Alive || b.Brain == null) continue;
                var br = b.Brain;
                var eye = EyePos(b);

                // Dichtstbijzijnde zichtbare tegenstander (6x per seconde is genoeg)
                if (now >= br.NextLook)
                {
                    br.NextLook = now + Random.Range(0.12f, 0.2f);
                    SPlayer found = null; float bd = 45f;
                    foreach (var o in Players.Values)
                    {
                        if (!o.Alive || !Hostile(b, o)) continue;
                        float dist = Vector3.Distance(b.Pos, o.Pos);
                        if (dist > bd || (Has(o, Power.Ghost) && dist > 5f)) continue;
                        if (Physics.Linecast(eye, EyePos(o), _mapMask, QueryTriggerInteraction.Ignore)) continue;
                        found = o; bd = dist;
                    }
                    if (found == null) { if (now - br.LastSeen > 1.5f) { br.Enemy = 0; br.SeenSince = -1; } br.Visible = false; }
                    else
                    {
                        if (br.Enemy != found.Id || br.SeenSince < 0) { br.Enemy = found.Id; br.SeenSince = now; }
                        br.LastSeen = now; br.Visible = true;
                    }
                }
                Players.TryGetValue(br.Enemy, out var enemy);
                if (enemy != null && !enemy.Alive) { enemy = null; br.Enemy = 0; br.Visible = false; }

                // Waarheen? Spullen die je nodig hebt en dichtbij liggen, anders ergens heen.
                if (now >= br.NextThink || (br.Path.Count > 0 && br.PathAt >= br.Path.Count))
                {
                    br.NextThink = now + Random.Range(3f, 6f);
                    br.PathAt = 0;
                    var goal = PickGoal(b, enemy);
                    if (!_nav.Path(b.Pos, goal, br.Path)) br.Path.Clear();
                }

                float speed = 6.4f * (Has(b, Power.Turbo) ? ArenaRules.TurboSpeed : 1f);
                Vector3 move = Vector3.zero;
                while (br.PathAt < br.Path.Count)
                {
                    var to = br.Path[br.PathAt] - b.Pos; to.y = 0;
                    if (to.magnitude > 0.3f) { move = to.normalized; break; }
                    br.PathAt++;
                }

                if (enemy != null && br.Visible)
                {
                    float dist = Vector3.Distance(b.Pos, enemy.Pos);
                    SwitchWeapon(b, BestBotWeapon(b, dist));
                    var target = EyePos(enemy) - Vector3.up * 0.35f;
                    if (b.Weapon == "rocket")
                    {
                        // Voorspellen en op de voeten mikken
                        float t = dist / ArenaRules.RocketSpeed;
                        var lead = enemy.Pos + EnemyVelocity(enemy) * t * 0.7f + Vector3.up * 0.25f;
                        if (!Physics.Linecast(eye, lead, _mapMask, QueryTriggerInteraction.Ignore)) target = lead;
                    }
                    var aim = target - eye;
                    b.Yaw = Mathf.MoveTowardsAngle(b.Yaw, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, 420f * dt);
                    b.Pitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
                    bool facing = Mathf.Abs(Mathf.DeltaAngle(b.Yaw, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg)) < 12f;
                    bool tooClose = b.Weapon == "rocket" && dist < 3f;
                    if (facing && !tooClose && now - br.SeenSince > 0.4f && now >= br.NextShot)
                    {
                        float err = 1.1f + Mathf.Min(EnemyVelocity(enemy).magnitude, 9f) * 0.22f;   // bots missen expres
                        FireArena(b, eye, Quaternion.Euler(Random.Range(-err, err), Random.Range(-err, err), 0) * aim.normalized, ++br.Seq);
                        br.NextShot = now + Weapons.Get(b.Weapon).Interval * Random.Range(1.1f, 1.7f);
                        if (!b.Alive) continue;   // eigen raket
                    }
                    // Zijwaarts bewegen als er niks te halen valt
                    if (now > br.NextStrafe) { br.NextStrafe = now + Random.Range(0.4f, 1.1f); br.Strafe = Random.value < 0.5f ? -1f : 1f; }
                    if (move == Vector3.zero || dist < 9f)
                    {
                        var side = Quaternion.Euler(0, b.Yaw, 0) * new Vector3(br.Strafe, 0, dist > 7f ? 0.4f : -0.2f);
                        side = (side + move * 0.8f).normalized;
                        if (_nav.Nearest(b.Pos + side * 0.7f, 0.45f) >= 0) move = side; else br.Strafe = -br.Strafe;
                    }
                }
                else if (move != Vector3.zero)
                {
                    b.Yaw = Mathf.MoveTowardsAngle(b.Yaw, Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg, 360f * dt);
                    b.Pitch = Mathf.MoveTowards(b.Pitch, 0, 90f * dt);
                }

                var vel = move * speed + br.Push;
                br.Push = Vector3.MoveTowards(br.Push, Vector3.zero, 22f * dt);
                if (vel.sqrMagnitude > 0.01f)
                {
                    var step = vel * dt;
                    if (Physics.SphereCast(b.Pos + Vector3.up * 0.9f, 0.25f, step.normalized, out _, step.magnitude + 0.06f, _mapMask, QueryTriggerInteraction.Ignore))
                    {
                        // Ergens tegenaan: terug naar het raster en een nieuwe route
                        br.Push = Vector3.zero;
                        int n = _nav.Nearest(b.Pos, 1.5f);
                        if (n >= 0) b.Pos = Vector3.MoveTowards(b.Pos, _nav.Nodes[n], speed * dt);
                        if (br.NextThink > now + 0.5f) br.NextThink = now + 0.5f;
                    }
                    else b.Pos += step;
                }
                if (Physics.Raycast(b.Pos + Vector3.up * 1.0f, Vector3.down, out var ground, 6f, _mapMask, QueryTriggerInteraction.Ignore))
                    b.Pos.y = Mathf.MoveTowards(b.Pos.y, ground.point.y, 9f * dt);
            }
        }

        static Vector3 EnemyVelocity(SPlayer o)
        {
            var h = o.History;
            if (h.Count < 2) return Vector3.zero;
            float dt = h[h.Count - 1].t - h[0].t;
            var v = dt > 0.05f ? (h[h.Count - 1].p - h[0].p) / dt : Vector3.zero;
            v.y = 0;
            return Vector3.ClampMagnitude(v, 14f);
        }

        static string BestBotWeapon(SPlayer b, float dist)
        {
            string best = Weapons.ArenaStart; float bs = 1f;
            foreach (var kv in b.A.Ammo)
            {
                if (kv.Value <= 0 || kv.Key == Weapons.ArenaStart) continue;
                float s = kv.Key == "rocket" ? (dist > 3.5f && dist < 18f ? 8f : 0.5f)
                    : kv.Key == "shotgun" ? (dist < 8f ? 9f : 1.5f)
                    : kv.Key == "sniper" ? (dist > 14f ? 9f : 3f)
                    : kv.Key == "rifle" ? 6f : dist < 15f ? 5f : 3f;
                if (kv.Key == b.Weapon) s += 1f;
                if (s > bs) { bs = s; best = kv.Key; }
            }
            return best;
        }

        Vector3 PickGoal(SPlayer b, SPlayer enemy)
        {
            Item best = null; float bs = 0.06f;
            foreach (var i in _items)
            {
                if (!i.Active && !(i.RandomPower && i.RespawnAt - Now < 5f)) continue;
                float want;
                var def = Items.Get(i.Kind);
                if (Items.IsPower(i.Kind) || i.RandomPower) want = 6f;
                else if (i.Kind == ItemKind.Mega) want = b.Hp < 180 ? 5f : 0f;
                else if (i.Kind == ItemKind.Health || i.Kind == ItemKind.HealthBig) want = b.Hp < 100 ? (100 - b.Hp) / 14f : 0f;
                else if (i.Kind == ItemKind.ArmorHeavy || i.Kind == ItemKind.Armor) want = b.A.Armor < 100 ? 3.5f : 0f;
                else if (i.Kind == ItemKind.Shard) want = 0.6f;
                else if (def.Weapon != null) want = !b.A.Ammo.TryGetValue(def.Weapon, out int am) ? 5f : am < Weapons.Get(def.Weapon).Mag / 2 ? 2f : 0f;
                else want = b.A.Ammo.Count > 1 ? 0.8f : 0f;
                float s = want * Random.Range(0.6f, 1.4f) / (4f + Vector3.Distance(b.Pos, i.Pos));
                if (s > bs) { bs = s; best = i; }
            }
            if (best != null) return best.Pos;
            if (enemy != null && b.Hp > 40) return enemy.Pos;
            return _nav.Nodes[Random.Range(0, _nav.Nodes.Count)];
        }
    }
}
