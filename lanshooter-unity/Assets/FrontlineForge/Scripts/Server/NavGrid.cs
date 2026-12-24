using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Raster van plekken waar je kunt staan, uitgerekend uit de botsvormen van de
    /// geladen map (dus ook voor zelf bewerkte maps). Begint bij een spawnplek en
    /// breidt uit zolang er vrije vloer is: alles in het raster is dus bereikbaar.
    /// Overdrive gebruikt dit voor oppakplekken, spawns en de looproutes van bots.
    /// </summary>
    public class NavGrid
    {
        public const float Cell = 0.5f;
        const float Step = 0.36f, Radius = 0.3f;
        const int MaxNodes = 60000;
        static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public readonly List<Vector3> Nodes = new List<Vector3>();
        readonly List<int[]> _next = new List<int[]>();
        readonly Dictionary<long, int> _byCell = new Dictionary<long, int>();
        int[] _from, _stamp, _queue;
        int _round;

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        public static NavGrid Build(MapBase map, int mask)
        {
            float t0 = Time.realtimeSinceStartup;
            NavGrid best = null;
            foreach (var team in map.Spawns)
                foreach (var s in team)
                {
                    if (best != null && best.Nearest(s.pos, 1.5f) >= 0) continue;
                    var g = new NavGrid();
                    g.Flood(s.pos, mask);
                    if (best == null || g.Nodes.Count > best.Nodes.Count) best = g;
                    if (best.Nodes.Count > 4000) goto done;
                }
            done:
            if (best == null || best.Nodes.Count == 0) return null;
            best._from = new int[best.Nodes.Count];
            best._stamp = new int[best.Nodes.Count];
            best._queue = new int[best.Nodes.Count];
            Debug.Log($"[Route] {best.Nodes.Count} loopbare plekken in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms.");
            return best;
        }

        void Flood(Vector3 seed, int mask)
        {
            int sx = Mathf.RoundToInt(seed.x / Cell), sz = Mathf.RoundToInt(seed.z / Cell);
            if (TryAdd(sx, sz, seed.y, mask, 1f) < 0) return;
            for (int i = 0; i < Nodes.Count && Nodes.Count < MaxNodes; i++)
            {
                var p = Nodes[i];
                int x = Mathf.RoundToInt(p.x / Cell), z = Mathf.RoundToInt(p.z / Cell);
                for (int k = 0; k < 4; k++) TryAdd(x + Dx[k], z + Dz[k], p.y, mask, Step);
            }
            // Buren (schuin alleen als beide rechte buren er ook zijn: nooit door een hoek heen).
            for (int i = 0; i < Nodes.Count; i++)
            {
                var p = Nodes[i];
                int x = Mathf.RoundToInt(p.x / Cell), z = Mathf.RoundToInt(p.z / Cell);
                var list = new List<int>(8);
                for (int k = 0; k < 8; k++)
                {
                    int n = At(x + Dx[k], z + Dz[k], p.y);
                    if (n < 0) continue;
                    if (k >= 4 && (At(x + Dx[k], z, p.y) < 0 || At(x, z + Dz[k], p.y) < 0)) continue;
                    list.Add(n);
                }
                _next.Add(list.ToArray());
            }
        }

        int At(int x, int z, float y) => _byCell.TryGetValue(Key(x, z), out int n) && Mathf.Abs(Nodes[n].y - y) <= Step + 0.02f ? n : -1;

        int TryAdd(int x, int z, float y, int mask, float step)
        {
            if (_byCell.TryGetValue(Key(x, z), out int have)) return have;
            var top = new Vector3(x * Cell, y + step + 0.3f, z * Cell);
            if (!Physics.Raycast(top, Vector3.down, out var hit, step * 2f + 0.3f, mask, QueryTriggerInteraction.Ignore)) return -1;
            if (hit.normal.y < 0.7f) return -1;
            var p = hit.point;
            if (Physics.CheckCapsule(p + Vector3.up * (Radius + Step), p + Vector3.up * (1.75f - Radius), Radius, mask, QueryTriggerInteraction.Ignore)) return -1;
            _byCell[Key(x, z)] = Nodes.Count;
            Nodes.Add(p);
            return Nodes.Count - 1;
        }

        /// <summary>Hoeveel van de 8 buurplekken vrij zijn: 8 = midden op een open stuk.</summary>
        public int Openness(int node) => _next[node].Length;

        public int Nearest(Vector3 pos, float maxDist, int minOpen = 0)
        {
            int cx = Mathf.RoundToInt(pos.x / Cell), cz = Mathf.RoundToInt(pos.z / Cell), r = Mathf.CeilToInt(maxDist / Cell);
            int best = -1; float bestD = maxDist * maxDist;
            for (int ring = 0; ring <= r; ring++)
            {
                for (int x = -ring; x <= ring; x++)
                    for (int z = -ring; z <= ring; z++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                        if (!_byCell.TryGetValue(Key(cx + x, cz + z), out int n)) continue;
                        if (minOpen > 0 && _next[n].Length < minOpen) continue;
                        var d = Nodes[n] - pos; d.y *= 0.3f;
                        if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = n; }
                    }
                if (best >= 0 && ring * Cell > Mathf.Sqrt(bestD)) break;
            }
            return best;
        }

        /// <summary>Kortste route; false als er geen is. path[0] = eerste stap.</summary>
        public bool Path(Vector3 from, Vector3 to, List<Vector3> path)
        {
            path.Clear();
            int a = Nearest(from, 2.5f), b = Nearest(to, 2.5f);
            if (a < 0 || b < 0) return false;
            _round++;
            int head = 0, tail = 0;
            _queue[tail++] = b; _stamp[b] = _round; _from[b] = -1;   // van doel naar start, dan staat de route meteen goed om
            while (head < tail)
            {
                int n = _queue[head++];
                if (n == a) break;
                foreach (int m in _next[n])
                    if (_stamp[m] != _round) { _stamp[m] = _round; _from[m] = n; _queue[tail++] = m; }
            }
            if (_stamp[a] != _round) return false;
            for (int n = _from[a]; n >= 0; n = _from[n]) path.Add(Nodes[n]);
            return true;
        }
    }
}
