using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Alles van Overdrive dat je in de wereld ziet: zwevende spullen, raketten,
    /// ontploffingen en de gloed om spelers met een powerup. Weinig objecten, geen
    /// schaduwen en maar een paar kleine lampen, zodat het licht blijft voor oude pc's.
    /// </summary>
    public class ArenaView : MonoBehaviour
    {
        public class ItemView
        {
            public int Id; public ItemKind Kind; public Vector3 Pos; public bool Active, RandomPower;
            public GameObject Root; public Transform Spin; public float Phase;
        }

        class RocketView { public GameObject Go; public Vector3 Pos, Vel, Offset; public float Born, NextPuff; }

        public readonly Dictionary<int, ItemView> Items = new Dictionary<int, ItemView>();
        readonly Dictionary<int, RocketView> _rockets = new Dictionary<int, RocketView>();
        readonly List<int> _done = new List<int>();

        // ------------------------------------------------------------ spullen

        public void Clear()
        {
            foreach (var i in Items.Values) if (i.Root != null) Destroy(i.Root);
            foreach (var r in _rockets.Values) if (r.Go != null) Destroy(r.Go);
            Items.Clear(); _rockets.Clear();
        }

        public void ReadAll(PacketReader r)
        {
            Clear();
            int n = r.U8();
            for (int i = 0; i < n; i++) Read(r);
        }

        public void Read(PacketReader r)
        {
            int id = r.I(); var kind = (ItemKind)r.U8(); var pos = r.V3(); bool active = r.B(), rnd = r.B();
            bool known = Items.TryGetValue(id, out var v);
            if (!known || v.Kind != kind)
            {
                if (known) Destroy(v.Root);
                v = new ItemView { Id = id, Kind = kind, Pos = pos, RandomPower = rnd, Phase = (id * 0.37f) % 1f * 6.28f };
                BuildItem(v);
                Items[id] = v;
            }
            if (known && active && !v.Active) Sfx.Play(Sfx.ItemBack, pos, 0.35f);
            v.Active = active;
            v.Spin.gameObject.SetActive(active);
        }

        public void Remove(int id)
        {
            if (!Items.TryGetValue(id, out var v)) return;
            Destroy(v.Root);
            Items.Remove(id);
        }

        void BuildItem(ItemView v)
        {
            var def = FF.Items.Get(v.Kind);
            v.Root = new GameObject("Item_" + def.Name);
            v.Root.transform.SetParent(transform, false);
            v.Root.transform.position = v.Pos;
            bool major = FF.Items.IsMajor(v.Kind);

            // Voetje op de vloer: laat ook zien waar iets straks terugkomt.
            var foot = new MeshGen();
            foot.Cyl(new Vector3(0, 0.012f, 0), major ? 0.42f : 0.28f, major ? 0.4f : 0.26f, 0.024f, 18);
            foot.Attach(v.Root.transform, "voet", MatLib.Solid(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.5f), false);
            var ring = new MeshGen();
            ring.Cyl(new Vector3(0, 0.028f, 0), major ? 0.32f : 0.2f, major ? 0.31f : 0.19f, 0.01f, 18);
            ring.Attach(v.Root.transform, "ring", Glow(def.Color * 0.8f), false);

            v.Spin = new GameObject("model").transform;
            v.Spin.SetParent(v.Root.transform, false);
            if (def.Weapon != null)
            {
                var w = WeaponModels.Build(def.Weapon, v.Spin, true);
                w.transform.localScale = Vector3.one * 1.35f;
                w.transform.localPosition = new Vector3(0, 0, -0.25f);
            }
            else ItemModels.Build(v.Kind, v.Spin, def.Color);
            if (FF.Items.IsPower(v.Kind))
            {
                var l = v.Spin.gameObject.AddComponent<Light>();
                l.type = LightType.Point; l.color = def.Color; l.range = 4.5f; l.intensity = 2.5f; l.shadows = LightShadows.None;
            }
        }

        static readonly Dictionary<Color, Material> GlowCache = new Dictionary<Color, Material>();
        public static Material Glow(Color c)
        {
            c.a = 1;
            if (!GlowCache.TryGetValue(c, out var m) || m == null) GlowCache[c] = m = MatLib.Glow(c);
            return m;
        }

        // ------------------------------------------------------------ raketten

        public void AddRocket(int id, Vector3 pos, Vector3 vel, Vector3? muzzle)
        {
            var go = new GameObject("Raket");
            go.transform.SetParent(transform, false);
            var g = new MeshGen();
            g.CylZ(Vector3.zero, 0.045f, 0.3f, 8);
            g.Attach(go.transform, "romp", MatLib.Solid(new Color(0.3f, 0.32f, 0.28f), 0.4f, 0.4f), false);
            var f = new MeshGen();
            f.SpherePart(new Vector3(0, 0, -0.22f), new Vector3(0.07f, 0.07f, 0.16f), 0, 180, 0, 360, 4, 8);
            f.Attach(go.transform, "vlam", Glow(new Color(1f, 0.7f, 0.25f)), false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.3f); l.range = 5f; l.intensity = 2.5f; l.shadows = LightShadows.None;
            go.transform.rotation = Quaternion.LookRotation(vel);
            _rockets[id] = new RocketView { Go = go, Pos = pos, Vel = vel, Offset = muzzle.HasValue ? muzzle.Value - pos : Vector3.zero, Born = Time.time };
            go.transform.position = pos + _rockets[id].Offset;
        }

        public void Boom(int id, Vector3 pos)
        {
            if (_rockets.TryGetValue(id, out var r)) { Destroy(r.Go); _rockets.Remove(id); }
            Sfx.Play(Sfx.Boom, pos, 1f);
            var go = new GameObject("Ontploffing");
            go.transform.position = pos;
            go.AddComponent<BoomFx>();
        }

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            foreach (var v in Items.Values)
            {
                if (!v.Active || v.Spin == null) continue;
                v.Spin.localPosition = new Vector3(0, 0.62f + Mathf.Sin(t * 2.2f + v.Phase) * 0.07f, 0);
                v.Spin.localRotation = Quaternion.Euler(0, t * 80f + v.Phase * 57f, 0);
            }
            foreach (var kv in _rockets)
            {
                var r = kv.Value;
                r.Pos += r.Vel * dt;
                r.Offset = Vector3.MoveTowards(r.Offset, Vector3.zero, dt * 1.2f);
                r.Go.transform.position = r.Pos + r.Offset;
                if (t >= r.NextPuff) { r.NextPuff = t + 0.035f; Puff.Spawn(r.Go.transform.position - r.Vel.normalized * 0.3f); }
                if (t - r.Born > 6.5f) _done.Add(kv.Key);
            }
            foreach (int id in _done) { Destroy(_rockets[id].Go); _rockets.Remove(id); }
            _done.Clear();
        }
    }

    /// <summary>Rookwolkje achter een raket (grijs bolletje dat groeit en dan krimpt).</summary>
    public class Puff : MonoBehaviour
    {
        static readonly Stack<Puff> Pool = new Stack<Puff>();
        static Mesh _mesh; static Material _mat;
        float _t;

        public static Mesh Ball
        {
            get
            {
                if (_mesh == null) { var g = new MeshGen(); g.SpherePart(Vector3.zero, Vector3.one, 0, 180, 0, 360, 5, 8); _mesh = g.Build("bol"); }
                return _mesh;
            }
        }

        public static void Spawn(Vector3 pos)
        {
            Puff p = null;
            while (Pool.Count > 0 && p == null) p = Pool.Pop();
            if (p == null)
            {
                if (_mat == null) _mat = MatLib.Solid(new Color(0.55f, 0.54f, 0.52f), 0f);
                var go = new GameObject("rook");
                go.AddComponent<MeshFilter>().sharedMesh = Ball;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p = go.AddComponent<Puff>();
            }
            p._t = 0;
            p.transform.position = pos + Random.insideUnitSphere * 0.04f;
            p.transform.localScale = Vector3.zero;
            p.gameObject.SetActive(true);
        }

        void Update()
        {
            _t += Time.deltaTime / 0.45f;
            if (_t >= 1f) { gameObject.SetActive(false); Pool.Push(this); return; }
            transform.localScale = Vector3.one * (0.09f * Mathf.Sin(Mathf.Sqrt(_t) * Mathf.PI));
            transform.position += Vector3.up * Time.deltaTime * 0.4f;
        }
    }

    /// <summary>Ontploffing: felle bal, brokken en een kort licht.</summary>
    public class BoomFx : MonoBehaviour
    {
        Transform _core, _shell; Light _light; float _t;
        readonly Transform[] _bits = new Transform[8]; readonly Vector3[] _vel = new Vector3[8];

        void Start()
        {
            _core = Ball(new Color(1f, 0.92f, 0.65f)); _shell = Ball(new Color(1f, 0.5f, 0.15f));
            for (int i = 0; i < _bits.Length; i++)
            {
                _bits[i] = Ball(i % 2 == 0 ? new Color(1f, 0.6f, 0.2f) : new Color(0.25f, 0.23f, 0.22f));
                _vel[i] = Random.onUnitSphere * Random.Range(5f, 9f) + Vector3.up * 2f;
            }
            _light = gameObject.AddComponent<Light>();
            _light.type = LightType.Point; _light.color = new Color(1f, 0.65f, 0.35f); _light.range = 9f; _light.shadows = LightShadows.None;
            Update();
        }

        Transform Ball(Color c)
        {
            var go = new GameObject("bal");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Puff.Ball;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ArenaView.Glow(c);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void Update()
        {
            _t += Time.deltaTime / 0.4f;
            if (_t >= 1f) { Destroy(gameObject); return; }
            float up = Mathf.Sqrt(_t);
            _shell.localScale = Vector3.one * (_t < 0.45f ? 1.25f * up : 0.84f * (1f - (_t - 0.45f) / 0.55f));
            _core.localScale = _shell.localScale * (_t < 0.25f ? 1.05f : 0.6f);
            _light.intensity = 7f * (1f - _t);
            for (int i = 0; i < _bits.Length; i++)
            {
                _vel[i] += Vector3.down * 14f * Time.deltaTime;
                _bits[i].localPosition += _vel[i] * Time.deltaTime;
                _bits[i].localScale = Vector3.one * 0.09f * (1f - _t);
            }
        }
    }

    /// <summary>Gloed om een speler met een powerup: gekleurde ringen en een licht, of (bijna) onzichtbaar.</summary>
    public class PowerAura : MonoBehaviour
    {
        int _flags = -1;
        Light _light;
        readonly GameObject[] _rings = new GameObject[(int)Power.Count];

        public void Set(int flags, bool showRings)
        {
            if (!showRings) flags |= 1 << 30;
            if (flags == _flags) return;
            _flags = flags;
            Color sum = Color.black; int n = 0;
            for (int i = 0; i < _rings.Length; i++)
            {
                bool on = (flags & (1 << i)) != 0;
                if (on && _rings[i] == null)
                {
                    var g = new MeshGen();
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * Mathf.PI / 3f;
                        g.SpherePart(new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f), Vector3.one * 0.035f, 0, 180, 0, 360, 4, 6);
                    }
                    _rings[i] = g.Attach(transform, "ring", ArenaView.Glow(Items.PowerDef(i).Color), false);
                }
                if (_rings[i] != null) _rings[i].SetActive(on && showRings);
                if (on && i != (int)Power.Ghost) { sum += Items.PowerDef(i).Color; n++; }
            }
            if (n > 0 && _light == null)
            {
                _light = new GameObject("licht").AddComponent<Light>();
                _light.transform.SetParent(transform, false);
                _light.transform.localPosition = Vector3.up * 1.1f;
                _light.type = LightType.Point; _light.range = 4f; _light.intensity = 3f; _light.shadows = LightShadows.None;
            }
            if (_light != null) { _light.enabled = n > 0; if (n > 0) _light.color = sum / n; }
        }

        void Update()
        {
            for (int i = 0; i < _rings.Length; i++)
            {
                if (_rings[i] == null || !_rings[i].activeSelf) continue;
                _rings[i].transform.localPosition = Vector3.up * (0.35f + i * 0.28f + Mathf.Sin(Time.time * 3f + i) * 0.08f);
                _rings[i].transform.localRotation = Quaternion.Euler(0, Time.time * (120f + i * 25f), 0);
            }
        }
    }

    /// <summary>Modellen van de oppakspullen (geen bestanden, alles in code).</summary>
    public static class ItemModels
    {
        public static void Build(ItemKind kind, Transform parent, Color color)
        {
            var body = new MeshGen(); var glow = new MeshGen(); var dark = new MeshGen();
            var bodyMat = MatLib.Solid(new Color(0.88f, 0.88f, 0.86f), 0.4f);
            switch (kind)
            {
                case ItemKind.Health:
                case ItemKind.HealthBig:
                {
                    // Koffertje met kruis
                    float s = kind == ItemKind.Health ? 0.8f : 1.15f;
                    body.Box(Vector3.zero, new Vector3(0.36f, 0.26f, 0.14f) * s);
                    dark.Box(new Vector3(0, 0.155f, 0) * s, new Vector3(0.14f, 0.05f, 0.04f) * s);
                    foreach (int d in new[] { -1, 1 })
                    {
                        glow.Box(new Vector3(0, 0, d * 0.072f) * s, new Vector3(0.16f, 0.05f, 0.01f) * s);
                        glow.Box(new Vector3(0, 0, d * 0.072f) * s, new Vector3(0.05f, 0.16f, 0.01f) * s);
                    }
                    break;
                }
                case ItemKind.Mega:
                    // Hart van twee bollen en een punt
                    glow.SpherePart(new Vector3(-0.105f, 0.08f, 0), new Vector3(0.14f, 0.14f, 0.1f));
                    glow.SpherePart(new Vector3(0.105f, 0.08f, 0), new Vector3(0.14f, 0.14f, 0.1f));
                    glow.Loft(new[] { new MeshGen.Ring(-0.24f, 0.005f, 0.005f), new MeshGen.Ring(-0.08f, 0.14f, 0.07f), new MeshGen.Ring(0.04f, 0.235f, 0.09f) }, 16);
                    break;
                case ItemKind.Shard:
                    glow.Box(Vector3.zero, new Vector3(0.12f, 0.17f, 0.03f));
                    dark.Box(Vector3.zero, new Vector3(0.15f, 0.2f, 0.02f));
                    break;
                case ItemKind.Armor:
                case ItemKind.ArmorHeavy:
                {
                    float w = kind == ItemKind.Armor ? 1f : 1.25f;
                    bodyMat = MatLib.Solid(color * 0.75f, 0.35f, 0.3f);
                    body.Loft(new[] { new MeshGen.Ring(-0.22f, 0.15f * w, 0.09f * w), new MeshGen.Ring(-0.02f, 0.17f * w, 0.11f * w), new MeshGen.Ring(0.14f, 0.2f * w, 0.12f * w), new MeshGen.Ring(0.2f, 0.15f * w, 0.09f * w) }, 14);
                    foreach (int d in new[] { -1, 1 }) body.Box(new Vector3(d * 0.11f * w, 0.23f, 0), new Vector3(0.06f, 0.1f, 0.14f) * w);
                    dark.Box(new Vector3(0, -0.05f, 0.115f * w), new Vector3(0.2f, 0.14f, 0.03f) * w);
                    glow.Box(new Vector3(0, 0.1f, 0.125f * w), new Vector3(0.1f, 0.025f, 0.01f) * w);
                    break;
                }
                case ItemKind.Ammo:
                    bodyMat = MatLib.Solid(new Color(0.28f, 0.31f, 0.2f), 0.3f, 0.2f);
                    body.Box(Vector3.zero, new Vector3(0.34f, 0.2f, 0.17f));
                    dark.Box(new Vector3(0, 0.11f, 0), new Vector3(0.36f, 0.03f, 0.19f));
                    glow.Box(new Vector3(0, 0, 0.087f), new Vector3(0.2f, 0.04f, 0.005f));
                    glow.Box(new Vector3(0, 0, -0.087f), new Vector3(0.2f, 0.04f, 0.005f));
                    break;
                default:
                    PowerModel(kind, glow, dark);
                    break;
            }
            if (!body.Empty) body.Attach(parent, "romp", bodyMat, false);
            if (!dark.Empty) dark.Attach(parent, "donker", MatLib.Solid(new Color(0.1f, 0.1f, 0.11f), 0.5f, 0.5f), false);
            if (!glow.Empty) glow.Attach(parent, "gloed", ArenaView.Glow(color), false);
        }

        static void PowerModel(ItemKind kind, MeshGen glow, MeshGen dark)
        {
            // Allemaal in een draaiende donkere beugel, met een eigen vorm in het midden.
            for (int i = 0; i < 16; i++)
            {
                dark.M = Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 22.5f));
                dark.Box(new Vector3(0, 0.36f, 0), new Vector3(0.15f, 0.03f, 0.05f));
            }
            dark.M = Matrix4x4.identity;
            switch (kind)
            {
                case ItemKind.Triple:
                    // Drie punten
                    for (int i = 0; i < 3; i++)
                    {
                        glow.M = Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 120f));
                        glow.Loft(new[] { new MeshGen.Ring(0.03f, 0.05f, 0.05f), new MeshGen.Ring(0.12f, 0.08f, 0.07f), new MeshGen.Ring(0.29f, 0.005f, 0.005f) }, 6);
                    }
                    break;
                case ItemKind.Turbo:
                    // Bliksem
                    glow.M = Matrix4x4.Rotate(Quaternion.Euler(0, 0, -24f));
                    glow.Box(new Vector3(0.02f, 0.13f, 0), new Vector3(0.1f, 0.26f, 0.06f));
                    glow.Box(new Vector3(-0.02f, -0.13f, 0), new Vector3(0.08f, 0.26f, 0.06f));
                    glow.M = Matrix4x4.identity;
                    glow.Box(Vector3.zero, new Vector3(0.24f, 0.06f, 0.06f));
                    break;
                case ItemKind.Ghost:
                    // Open bol: twee ringen
                    for (int i = 0; i < 24; i++)
                    {
                        glow.M = Matrix4x4.Rotate(Quaternion.Euler(0, i < 12 ? 0 : 90, i * 30f));
                        glow.Box(new Vector3(0, 0.2f, 0), new Vector3(0.11f, 0.018f, 0.018f));
                    }
                    break;
                case ItemKind.Shield:
                    glow.Loft(new[] { new MeshGen.Ring(-0.24f, 0.01f, 0.02f), new MeshGen.Ring(-0.08f, 0.15f, 0.05f), new MeshGen.Ring(0.1f, 0.19f, 0.06f), new MeshGen.Ring(0.2f, 0.18f, 0.04f) }, 14);
                    break;
                case ItemKind.Regen:
                    glow.Box(Vector3.zero, new Vector3(0.4f, 0.12f, 0.1f));
                    glow.Box(Vector3.zero, new Vector3(0.12f, 0.4f, 0.1f));
                    break;
            }
            glow.M = Matrix4x4.identity;
        }
    }
}
