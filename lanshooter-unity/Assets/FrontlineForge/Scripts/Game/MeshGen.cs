using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Kleine meshbouwer voor karakters en wapens: gladde "lofts" (ringen van
    /// ellipsen, zoals character_model.gd), boxen, cilinders en bolstukken.
    /// Alles in lokale Unity-ruimte; de draairichting wordt automatisch goed gezet.
    /// </summary>
    public class MeshGen
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();
        public Matrix4x4 M = Matrix4x4.identity;

        public bool Empty => _v.Count == 0;

        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            a = M.MultiplyPoint3x4(a); b = M.MultiplyPoint3x4(b); c = M.MultiplyPoint3x4(c);
            na = M.MultiplyVector(na).normalized; nb = M.MultiplyVector(nb).normalized; nc = M.MultiplyVector(nc).normalized;
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc) < 0f)
            {
                (b, c) = (c, b); (nb, nc) = (nc, nb); (ub, uc) = (uc, ub);
            }
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _n.Add(na); _n.Add(nb); _n.Add(nc);
            _uv.Add(ua); _uv.Add(ub); _uv.Add(uc);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        public void Box(Vector3 center, Vector3 size)
        {
            var h = size * 0.5f;
            Vector3[] ns = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var n in ns)
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                Vector3 c = center + Vector3.Scale(n, h), hu = Vector3.Scale(u, h), hv = Vector3.Scale(v, h);
                Vector3 p0 = c - hu - hv, p1 = c + hu - hv, p2 = c + hu + hv, p3 = c - hu + hv;
                Tri(p0, p1, p2, n, n, n, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1));
                Tri(p0, p2, p3, n, n, n, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1));
            }
        }

        /// <summary>Ring: hoogte (langs as), straal x, straal z, verschuiving x/z.</summary>
        public struct Ring
        {
            public float Y, Rx, Rz, Ox, Oz;
            public Ring(float y, float rx, float rz, float ox = 0, float oz = 0) { Y = y; Rx = rx; Rz = rz; Ox = ox; Oz = oz; }
        }

        /// <summary>Gladde vorm van ringen langs Y, met dichte uiteinden.</summary>
        public void Loft(IList<Ring> rings, int segs = 12, bool capStart = true, bool capEnd = true)
        {
            int n = rings.Count;
            var pts = new Vector3[n, segs + 1];
            for (int r = 0; r < n; r++)
                for (int s = 0; s <= segs; s++)
                {
                    float a = Mathf.PI * 2f * s / segs;
                    pts[r, s] = new Vector3(rings[r].Ox + Mathf.Cos(a) * rings[r].Rx, rings[r].Y, rings[r].Oz + Mathf.Sin(a) * rings[r].Rz);
                }
            for (int r = 0; r < n - 1; r++)
                for (int s = 0; s < segs; s++)
                {
                    Vector3 a = pts[r, s], b = pts[r, s + 1], c = pts[r + 1, s + 1], d = pts[r + 1, s];
                    Vector3 na = RingNormal(rings, r, s, segs), nb = RingNormal(rings, r, s + 1, segs);
                    Vector3 nc = RingNormal(rings, r + 1, s + 1, segs), nd = RingNormal(rings, r + 1, s, segs);
                    float u0 = (float)s / segs, u1 = (float)(s + 1) / segs, v0 = (float)r / (n - 1), v1 = (float)(r + 1) / (n - 1);
                    Tri(a, b, c, na, nb, nc, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1));
                    Tri(a, c, d, na, nc, nd, new Vector2(u0, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                }
            if (capStart) Cap(rings[0], segs, rings[0].Y < rings[n - 1].Y ? -1 : 1);
            if (capEnd) Cap(rings[n - 1], segs, rings[0].Y < rings[n - 1].Y ? 1 : -1);
        }

        static Vector3 RingNormal(IList<Ring> rings, int r, int s, int segs)
        {
            float a = Mathf.PI * 2f * s / segs;
            var radial = new Vector3(Mathf.Cos(a) / Mathf.Max(rings[r].Rx, 1e-4f), 0, Mathf.Sin(a) / Mathf.Max(rings[r].Rz, 1e-4f)).normalized;
            int r0 = Mathf.Max(0, r - 1), r1 = Mathf.Min(rings.Count - 1, r + 1);
            float dy = rings[r1].Y - rings[r0].Y;
            float dr = ((rings[r1].Rx + rings[r1].Rz) - (rings[r0].Rx + rings[r0].Rz)) * 0.5f;
            float slope = Mathf.Abs(dy) > 1e-5f ? -dr / dy : 0f;
            return (radial + Vector3.up * slope).normalized;
        }

        void Cap(Ring ring, int segs, int dir)
        {
            var c = new Vector3(ring.Ox, ring.Y, ring.Oz);
            var n = Vector3.up * dir;
            for (int s = 0; s < segs; s++)
            {
                float a0 = Mathf.PI * 2f * s / segs, a1 = Mathf.PI * 2f * (s + 1) / segs;
                var p0 = c + new Vector3(Mathf.Cos(a0) * ring.Rx, 0, Mathf.Sin(a0) * ring.Rz);
                var p1 = c + new Vector3(Mathf.Cos(a1) * ring.Rx, 0, Mathf.Sin(a1) * ring.Rz);
                Tri(c, p0, p1, n, n, n, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1, 0));
            }
        }

        /// <summary>Cilinder langs Y (r0 onder, r1 boven).</summary>
        public void Cyl(Vector3 center, float r0, float r1, float h, int segs = 10)
        {
            Loft(new[] { new Ring(center.y - h / 2, r0, r0, center.x, center.z), new Ring(center.y + h / 2, r1, r1, center.x, center.z) }, segs);
        }

        /// <summary>Cilinder langs Z (lopen, vizieren).</summary>
        public void CylZ(Vector3 center, float r, float length, int segs = 10)
        {
            var old = M;
            M = M * Matrix4x4.TRS(center, Quaternion.Euler(90, 0, 0), Vector3.one);
            Cyl(Vector3.zero, r, r, length, segs);
            M = old;
        }

        /// <summary>Stuk van een (ellipsvormige) bol. theta 0 = bovenkant, 180 = onderkant (graden).</summary>
        public void SpherePart(Vector3 center, Vector3 radius, float thetaMin = 0, float thetaMax = 180, float phiMin = 0, float phiMax = 360, int rings = 6, int segs = 12)
        {
            Vector3 inv = new Vector3(1f / radius.x, 1f / radius.y, 1f / radius.z);
            for (int r = 0; r < rings; r++)
            {
                float t0 = Mathf.Lerp(thetaMin, thetaMax, (float)r / rings) * Mathf.Deg2Rad;
                float t1 = Mathf.Lerp(thetaMin, thetaMax, (float)(r + 1) / rings) * Mathf.Deg2Rad;
                for (int s = 0; s < segs; s++)
                {
                    float p0 = Mathf.Lerp(phiMin, phiMax, (float)s / segs) * Mathf.Deg2Rad;
                    float p1 = Mathf.Lerp(phiMin, phiMax, (float)(s + 1) / segs) * Mathf.Deg2Rad;
                    Vector3 a = Sp(t0, p0), b = Sp(t0, p1), c = Sp(t1, p1), d = Sp(t1, p0);
                    Vector3 pa = center + Vector3.Scale(a, radius), pb = center + Vector3.Scale(b, radius);
                    Vector3 pc = center + Vector3.Scale(c, radius), pd = center + Vector3.Scale(d, radius);
                    Vector3 na = Vector3.Scale(a, inv).normalized, nb = Vector3.Scale(b, inv).normalized;
                    Vector3 nc = Vector3.Scale(c, inv).normalized, nd = Vector3.Scale(d, inv).normalized;
                    Vector2 ua = new Vector2((float)s / segs, (float)r / rings), ub = new Vector2((float)(s + 1) / segs, (float)r / rings);
                    Vector2 uc = new Vector2((float)(s + 1) / segs, (float)(r + 1) / rings), ud = new Vector2((float)s / segs, (float)(r + 1) / rings);
                    if ((pa - pb).sqrMagnitude > 1e-10f) Tri(pa, pb, pc, na, nb, nc, ua, ub, uc);
                    if ((pc - pd).sqrMagnitude > 1e-10f) Tri(pa, pc, pd, na, nc, nd, ua, uc, ud);
                }
            }
        }

        /// <summary>phi 90 = voorkant (+Z).</summary>
        static Vector3 Sp(float theta, float phi) =>
            new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Maakt een kind-object met deze mesh.</summary>
        public GameObject Attach(Transform parent, string name, Material mat, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Build(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Simple;
            return go;
        }
    }
}
