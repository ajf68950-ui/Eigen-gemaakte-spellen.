using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FF
{
    /// <summary>
    /// Bouwdoos voor maps (overgezet van map_kit.gd). Alles wordt per materiaal
    /// en per vak samengevoegd tot weinig meshes (weinig draw calls, goed voor
    /// Intel UHD 630). Botsing = losse BoxColliders.
    ///
    /// Coördinaten: de builders rekenen in "plattegrond-ruimte" zoals de
    /// Godot-versie (x = oost, z = zuid, y = omhoog). MapKit spiegelt z bij het
    /// wegschrijven, zodat noord in Unity +Z is en de map er net zo uitziet als
    /// op de tekening.
    ///
    /// Tiers: 0 = gebouw (altijd zichtbaar), 1 = meubels, 2 = kleine spulletjes.
    /// Tier 1/2 krijgen eigen lagen, zodat de camera ze op afstand weglaat (LOD).
    /// </summary>
    public class MapKit
    {
        public const int LayerTier1 = 8;     // ongebruikte Unity-lagen, geen naam nodig
        public const int LayerTier2 = 9;
        static readonly float[] TierChunk = { 8f, 10f, 14f };

        readonly Transform _root;
        readonly Transform _colliders;
        public readonly bool Visuals;
        readonly System.Random _rng = new System.Random(7);
        readonly Dictionary<string, Bucket> _buckets = new Dictionary<string, Bucket>();
        public int ColliderCount { get; private set; }

        class Bucket
        {
            public string Mat; public int Tier;
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();
        }

        public MapKit(Transform root, bool visuals)
        {
            _root = root;
            Visuals = visuals;
            _colliders = new GameObject("Botsing").transform;
            _colliders.SetParent(root, false);
        }

        public float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        public int RandI(int a, int b) => _rng.Next(a, b + 1);

        // ------------------------------------------------------------ transforms (plattegrond-ruimte)

        public static Matrix4x4 TRS(Vector3 pos, float yawDeg) => Matrix4x4.TRS(pos, Quaternion.AngleAxis(yawDeg, Vector3.up), Vector3.one);
        public static Matrix4x4 Rot(Vector3 axis, float rad) => Matrix4x4.TRS(Vector3.zero, Quaternion.AngleAxis(rad * Mathf.Rad2Deg, axis), Vector3.one);
        public static Matrix4x4 Move(Vector3 v) => Matrix4x4.Translate(v);

        static Vector3 Flip(Vector3 p) => new Vector3(p.x, p.y, -p.z);
        /// <summary>Plattegrond-ruimte naar Unity-wereld.</summary>
        public static Vector3 ToUnity(Vector3 p) => Flip(p);

        // ------------------------------------------------------------ botsing

        public void Collide(Matrix4x4 t, Vector3 size)
        {
            var go = new GameObject("c");
            go.transform.SetParent(_colliders, false);
            Vector3 pos = Flip(t.MultiplyPoint3x4(Vector3.zero));
            // Spiegelen: M' = S M S
            var s = Matrix4x4.Scale(new Vector3(1, 1, -1));
            var m = s * t * s;
            Vector3 fwd = m.GetColumn(2);
            Vector3 up = m.GetColumn(1);
            go.transform.localPosition = pos;
            if (fwd.sqrMagnitude > 1e-6f && up.sqrMagnitude > 1e-6f)
                go.transform.localRotation = Quaternion.LookRotation(fwd, up);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            go.isStatic = true;
            ColliderCount++;
        }

        public void CollideCyl(Matrix4x4 t, float radius, float height)
        {
            Collide(t, new Vector3(radius * 1.7f, height, radius * 1.7f));
        }

        // ------------------------------------------------------------ vormen

        static readonly Vector3[] BoxN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        /// <summary>Zijvlakken die Box overslaat (verborgen tussen aansluitende blokken). Anders lekt hun donkere licht in de lightmap.</summary>
        public bool SkipXMin, SkipXMax, SkipZMin, SkipZMax;
        bool Skipped(Vector3 n) => n.x < -0.5f && SkipXMin || n.x > 0.5f && SkipXMax || n.z < -0.5f && SkipZMin || n.z > 0.5f && SkipZMax;

        public void Box(Matrix4x4 t, Vector3 center, Vector3 size, string mat, int tier = 1, float bevel = 0f, bool solid = false)
        {
            if (solid) Collide(t * Move(center), size);
            if (!Visuals) return;
            var h = size * 0.5f;
            var m = t * Move(center);
            bevel = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.4f);
            if (bevel > 0.003f) { BevelBox(m, h, mat, tier, bevel); return; }
            bool art = MatLib.IsArt(mat);
            foreach (var n in BoxN)
            {
                if (Skipped(n)) continue;
                // Twee assen in het vlak van dit zijvlak
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                Vector3 c = Vector3.Scale(n, h);
                Vector3 hu = Vector3.Scale(u, h), hv = Vector3.Scale(v, h);
                var p0 = m.MultiplyPoint3x4(c - hu - hv);
                var p1 = m.MultiplyPoint3x4(c + hu - hv);
                var p2 = m.MultiplyPoint3x4(c + hu + hv);
                var p3 = m.MultiplyPoint3x4(c - hu + hv);
                var wn = m.MultiplyVector(n).normalized;
                if (art && n == Vector3.forward)
                {
                    // Schilderij: hele plaatje op de voorkant
                    var b = Get(mat, tier, (p0 + p2) * 0.5f);
                    Quad(b, p0, p1, p2, p3, wn, new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0));
                }
                else
                {
                    var b = Get(mat, tier, (p0 + p2) * 0.5f);
                    QuadWorldUV(b, p0, p1, p2, p3, wn, mat);
                }
            }
        }

        /// <summary>
        /// Blok met afgeschuinde randen. De randen krijgen de normalen van de aangrenzende
        /// vlakken, dus ze lichten rond op zonder veel driehoeken (44 in plaats van 12).
        /// </summary>
        void BevelBox(Matrix4x4 m, Vector3 h, string mat, int tier, float r)
        {
            var b = Get(mat, tier, m.MultiplyPoint3x4(Vector3.zero));
            float tile = MatLib.Tile(mat);
            // Punt van vlak "as" (0..2) in hoek s: volle maat langs die as, ingetrokken langs de andere twee.
            Vector3 P(int axis, Vector3 s) => m.MultiplyPoint3x4(new Vector3(
                s.x * (h.x - (axis == 0 ? 0 : r)), s.y * (h.y - (axis == 1 ? 0 : r)), s.z * (h.z - (axis == 2 ? 0 : r))));
            Vector3 N(int axis, Vector3 s)
            {
                var v = Vector3.zero; v[axis] = s[axis];
                return m.MultiplyVector(v).normalized;
            }
            void T3(Vector3 a, Vector3 c, Vector3 d, Vector3 na, Vector3 nc, Vector3 nd, Vector3 uvN) =>
                Tri(b, a, c, d, na, nc, nd, WUV(a, uvN, tile), WUV(c, uvN, tile), WUV(d, uvN, tile));
            for (int ax = 0; ax < 3; ax++)
            {
                int u = (ax + 1) % 3, v = (ax + 2) % 3;
                foreach (int sg in Signs)
                {
                    Vector3 S(int su, int sv) { var q = Vector3.zero; q[ax] = sg; q[u] = su; q[v] = sv; return q; }
                    var n = N(ax, S(1, 1));
                    Vector3 p0 = P(ax, S(-1, -1)), p1 = P(ax, S(1, -1)), p2 = P(ax, S(1, 1)), p3 = P(ax, S(-1, 1));
                    T3(p0, p1, p2, n, n, n, n);
                    T3(p0, p2, p3, n, n, n, n);
                    // Rand tussen vlak ax en vlak u (loopt langs v)
                    foreach (int su in Signs)
                    {
                        Vector3 a = S(su, -1), c = S(su, 1);
                        Vector3 na = N(ax, a), nu = N(u, a);
                        T3(P(ax, a), P(ax, c), P(u, c), na, na, nu, na);
                        T3(P(ax, a), P(u, c), P(u, a), na, nu, nu, na);
                    }
                }
            }
            foreach (int sx in Signs) foreach (int sy in Signs) foreach (int sz in Signs)
            {
                var s = new Vector3(sx, sy, sz);
                T3(P(0, s), P(1, s), P(2, s), N(0, s), N(1, s), N(2, s), N(1, s));
            }
        }

        static readonly int[] Signs = { -1, 1 };

        // ------------------------------------------------------------ losse modellen

        class ModelPart { public string Mat; public Vector3[] V, N; public Vector2[] UV; }
        static readonly Dictionary<string, List<ModelPart>> ModelCache = new Dictionary<string, List<ModelPart>>();

        static List<ModelPart> LoadModel(string name)
        {
            if (ModelCache.TryGetValue(name, out var parts)) return parts;
            var asset = Resources.Load<TextAsset>("FFModels/" + name);
            if (asset == null) { Debug.LogError("[MapKit] Model ontbreekt: " + name); ModelCache[name] = null; return null; }
            parts = new List<ModelPart>();
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(asset.bytes)))
            {
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    var p = new ModelPart { Mat = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())) };
                    int c = r.ReadInt32();
                    p.V = new Vector3[c]; p.N = new Vector3[c]; p.UV = new Vector2[c];
                    for (int j = 0; j < c; j++)
                    {
                        p.V[j] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        p.N[j] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        p.UV[j] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    }
                    parts.Add(p);
                }
            }
            ModelCache[name] = parts;
            return parts;
        }

        /// <summary>
        /// Zet een model uit Resources/FFModels neer (gemaakt met tools/models.py). De driehoeken
        /// gaan in dezelfde samengevoegde meshes als de rest. "swap" vervangt een materiaalnaam
        /// (bijv. PAINT door de autokleur). Botsing regelt de aanroeper.
        /// </summary>
        public void Model(Matrix4x4 t, string name, int tier = 1, string swapFrom = null, string swapTo = null, float scale = 1f, float scaleY = 0f)
        {
            if (!Visuals) return;
            var parts = LoadModel(name);
            if (parts == null) return;
            var m = t * Matrix4x4.Scale(new Vector3(scale, scaleY > 0 ? scaleY : scale, scale));
            var origin = m.MultiplyPoint3x4(Vector3.zero);
            foreach (var p in parts)
            {
                var b = Get(p.Mat == swapFrom ? swapTo : p.Mat, tier, origin);
                for (int i = 0; i < p.V.Length; i += 3)
                    Tri(b, m.MultiplyPoint3x4(p.V[i]), m.MultiplyPoint3x4(p.V[i + 1]), m.MultiplyPoint3x4(p.V[i + 2]),
                        m.MultiplyVector(p.N[i]).normalized, m.MultiplyVector(p.N[i + 1]).normalized, m.MultiplyVector(p.N[i + 2]).normalized,
                        p.UV[i], p.UV[i + 1], p.UV[i + 2]);
            }
        }

        public void Cyl(Matrix4x4 t, Vector3 center, float rBottom, float rTop, float height, string mat, int tier = 1, int segs = 12, bool solid = false, bool caps = true)
        {
            if (solid) CollideCyl(t * Move(center), Mathf.Max(rBottom, rTop), height);
            if (!Visuals) return;
            var m = t * Move(center);
            float hh = height * 0.5f;
            var b = Get(mat, tier, m.MultiplyPoint3x4(Vector3.zero));
            float tile = MatLib.Tile(mat);
            float slope = (rBottom - rTop) / Mathf.Max(height, 0.001f);
            for (int i = 0; i < segs; i++)
            {
                float a0 = Mathf.PI * 2f * i / segs, a1 = Mathf.PI * 2f * (i + 1) / segs;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var pb0 = m.MultiplyPoint3x4(d0 * rBottom + Vector3.down * hh);
                var pb1 = m.MultiplyPoint3x4(d1 * rBottom + Vector3.down * hh);
                var pt0 = m.MultiplyPoint3x4(d0 * rTop + Vector3.up * hh);
                var pt1 = m.MultiplyPoint3x4(d1 * rTop + Vector3.up * hh);
                var n0 = m.MultiplyVector((d0 + Vector3.up * slope).normalized).normalized;
                var n1 = m.MultiplyVector((d1 + Vector3.up * slope).normalized).normalized;
                float u0 = (float)i / segs * Mathf.PI * 2f * Mathf.Max(rBottom, rTop) / tile;
                float u1 = (float)(i + 1) / segs * Mathf.PI * 2f * Mathf.Max(rBottom, rTop) / tile;
                float v1 = height / tile;
                Tri(b, pb0, pb1, pt1, n0, n1, n1, new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, v1));
                Tri(b, pb0, pt1, pt0, n0, n1, n0, new Vector2(u0, 0), new Vector2(u1, v1), new Vector2(u0, v1));
                if (caps)
                {
                    var ct = m.MultiplyPoint3x4(Vector3.up * hh);
                    var cb = m.MultiplyPoint3x4(Vector3.down * hh);
                    var up = m.MultiplyVector(Vector3.up).normalized;
                    if (rTop > 0.001f)
                        Tri(b, ct, pt0, pt1, up, up, up, new Vector2(0.5f, 0.5f), UVc(d0, rTop, tile), UVc(d1, rTop, tile));
                    if (rBottom > 0.001f)
                        Tri(b, cb, pb1, pb0, -up, -up, -up, new Vector2(0.5f, 0.5f), UVc(d1, rBottom, tile), UVc(d0, rBottom, tile));
                }
            }
        }

        static Vector2 UVc(Vector3 d, float r, float tile) => new Vector2(0.5f + d.x * r / tile, 0.5f + d.z * r / tile);

        public void Sphere(Matrix4x4 t, Vector3 center, Vector3 radius, string mat, int tier = 1, int rings = 5, int segs = 8)
        {
            if (!Visuals) return;
            var m = t * Move(center);
            var b = Get(mat, tier, m.MultiplyPoint3x4(Vector3.zero));
            float tile = MatLib.Tile(mat);
            for (int r = 0; r < rings; r++)
            {
                float th0 = Mathf.PI * r / rings, th1 = Mathf.PI * (r + 1) / rings;
                for (int s = 0; s < segs; s++)
                {
                    float ph0 = Mathf.PI * 2f * s / segs, ph1 = Mathf.PI * 2f * (s + 1) / segs;
                    Vector3 a = Sp(th0, ph0), bb = Sp(th0, ph1), c = Sp(th1, ph1), d = Sp(th1, ph0);
                    var pa = m.MultiplyPoint3x4(Vector3.Scale(a, radius));
                    var pb = m.MultiplyPoint3x4(Vector3.Scale(bb, radius));
                    var pc = m.MultiplyPoint3x4(Vector3.Scale(c, radius));
                    var pd = m.MultiplyPoint3x4(Vector3.Scale(d, radius));
                    // Normalen van een ellipsoïde
                    Vector3 inv = new Vector3(1f / radius.x, 1f / radius.y, 1f / radius.z);
                    var na = m.MultiplyVector(Vector3.Scale(a, inv)).normalized;
                    var nb = m.MultiplyVector(Vector3.Scale(bb, inv)).normalized;
                    var nc = m.MultiplyVector(Vector3.Scale(c, inv)).normalized;
                    var nd = m.MultiplyVector(Vector3.Scale(d, inv)).normalized;
                    Vector2 ua = new Vector2(pa.x + pa.z, pa.y) / tile, ub = new Vector2(pb.x + pb.z, pb.y) / tile;
                    Vector2 uc = new Vector2(pc.x + pc.z, pc.y) / tile, ud = new Vector2(pd.x + pd.z, pd.y) / tile;
                    if (r > 0) Tri(b, pa, pb, pc, na, nb, nc, ua, ub, uc);
                    if (r < rings - 1) Tri(b, pa, pc, pd, na, nc, nd, ua, uc, ud);
                }
            }
        }

        static Vector3 Sp(float theta, float phi) =>
            new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));

        // ------------------------------------------------------------ intern

        Bucket Get(string mat, int tier, Vector3 worldPos)
        {
            float chunk = TierChunk[Mathf.Clamp(tier, 0, 2)];
            int cx = Mathf.FloorToInt(worldPos.x / chunk), cz = Mathf.FloorToInt(worldPos.z / chunk);
            string key = tier + "|" + mat + "|" + cx + "|" + cz;
            if (!_buckets.TryGetValue(key, out var b))
            {
                b = new Bucket { Mat = mat, Tier = tier };
                _buckets[key] = b;
            }
            return b;
        }

        void QuadWorldUV(Bucket b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, string mat)
        {
            float tile = MatLib.Tile(mat);
            Quad(b, p0, p1, p2, p3, n, WUV(p0, n, tile), WUV(p1, n, tile), WUV(p2, n, tile), WUV(p3, n, tile));
        }

        /// <summary>Wereld-UV's: texturen lopen naadloos door over aansluitende blokken.</summary>
        static Vector2 WUV(Vector3 p, Vector3 n, float tile)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ay >= ax && ay >= az) return new Vector2(p.x, p.z) / tile;
            if (ax >= az) return new Vector2(p.z, p.y) / tile;
            return new Vector2(p.x, p.y) / tile;
        }

        void Quad(Bucket b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
        {
            Tri(b, p0, p1, p2, n, n, n, u0, u1, u2);
            Tri(b, p0, p2, p3, n, n, n, u0, u2, u3);
        }

        /// <summary>Driehoek in plattegrond-ruimte; spiegelt naar Unity en zet de draairichting goed.</summary>
        void Tri(Bucket b, Vector3 a, Vector3 bb, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            a = Flip(a); bb = Flip(bb); c = Flip(c);
            na = Flip(na); nb = Flip(nb); nc = Flip(nc);
            var avg = na + nb + nc;
            if (Vector3.Dot(Vector3.Cross(bb - a, c - a), avg) < 0f)
            {
                (bb, c) = (c, bb);
                (nb, nc) = (nc, nb);
                (ub, uc) = (uc, ub);
            }
            int i = b.V.Count;
            b.V.Add(a); b.V.Add(bb); b.V.Add(c);
            b.N.Add(na); b.N.Add(nb); b.N.Add(nc);
            b.UV.Add(ua); b.UV.Add(ub); b.UV.Add(uc);
            b.T.Add(i); b.T.Add(i + 1); b.T.Add(i + 2);
        }

        /// <summary>Maakt van alle verzamelde vormen echte meshes.</summary>
        public void Finish()
        {
            if (!Visuals) { _buckets.Clear(); return; }
            var parent = new GameObject("Beeld").transform;
            parent.SetParent(_root, false);
            foreach (var b in _buckets.Values)
            {
                if (b.V.Count == 0) continue;
                Weld(b);
                var mesh = new Mesh { name = b.Mat };
                if (b.V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(b.V);
                mesh.SetNormals(b.N);
                mesh.SetUVs(0, b.UV);
                mesh.SetTriangles(b.T, 0);
                if (MatLib.IsTextured(b.Mat)) mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var go = new GameObject(b.Mat + "_t" + b.Tier);
                go.transform.SetParent(parent, false);
                go.layer = b.Tier == 1 ? LayerTier1 : b.Tier == 2 ? LayerTier2 : 0;
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = IsVertexLit(b.Mat, b.Tier) ? MatLib.GetVertexLit(b.Mat) : MatLib.Get(b.Mat);
                mr.shadowCastingMode = !MatLib.CastsShadow(b.Mat) ? ShadowCastingMode.Off
                    : b.Tier == 2 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                mr.lightProbeUsage = LightProbeUsage.BlendProbes;            // voor kleine spulletjes zonder lightmap
                mr.reflectionProbeUsage = MatLib.IsShiny(b.Mat) ? ReflectionProbeUsage.BlendProbes : ReflectionProbeUsage.Simple;
            }
            _buckets.Clear();
        }

        /// <summary>
        /// Gebouw en terrein (tier 0) krijgen een lightmap. Meubels, auto's, bomen en klein spul
        /// krijgen hun gebakken licht per hoekpunt (shader FF/VertexLit). Glas blijft gewoon.
        /// </summary>
        public static bool IsVertexLit(string mat, int tier) => (tier > 0 || MatLib.IsCutout(mat) || mat == "bark") && !MatLib.IsGlass(mat);

        /// <summary>Gelijke hoekpunten samenvoegen (scheelt meer dan de helft geheugen en rekenwerk).</summary>
        static void Weld(Bucket b)
        {
            var map = new Dictionary<(int, int, int, int, int, int, int, int), int>();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            int Q(float f, float s) => Mathf.RoundToInt(f * s);
            for (int i = 0; i < b.T.Count; i++)
            {
                int k = b.T[i];
                Vector3 p = b.V[k], q = b.N[k]; Vector2 u = b.UV[k];
                var key = (Q(p.x, 5000f), Q(p.y, 5000f), Q(p.z, 5000f), Q(q.x, 200f), Q(q.y, 200f), Q(q.z, 200f), Q(u.x, 2000f), Q(u.y, 2000f));
                if (!map.TryGetValue(key, out int j))
                {
                    j = v.Count; map[key] = j;
                    v.Add(p); n.Add(q); uv.Add(u);
                }
                b.T[i] = j;
            }
            b.V.Clear(); b.V.AddRange(v); b.N.Clear(); b.N.AddRange(n); b.UV.Clear(); b.UV.AddRange(uv);
        }

        /// <summary>Statistiek voor de debug-regel.</summary>
        public int BucketCount => _buckets.Count;
    }
}
