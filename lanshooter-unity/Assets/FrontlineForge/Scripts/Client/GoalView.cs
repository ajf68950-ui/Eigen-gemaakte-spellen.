using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Alles van de doelen dat je in de wereld ziet: vermiste mensen, ophaalpunten, vlaggen
    /// en zones. De server stuurt 10x per seconde de hele lijst (Msg.SGoals); hier wordt
    /// dat vloeiend getoond. Licht gehouden: een paar kleine modellen, geen extra lampen.
    /// </summary>
    public class GoalView : MonoBehaviour
    {
        public class Item
        {
            public int Id; public GoalKind Kind; public int Team, Sub; public GoalState State;
            public Vector3 Pos; public float Yaw, Progress, Radius; public ulong Who; public bool Mine;
            public Transform Root; public CharacterRig Rig; public Renderer[] Colored; public Transform Cloth;
            public int ShownTeam = -9; public float NextCall, WaveUntil;
        }

        public readonly List<Item> Items = new List<Item>();
        readonly Dictionary<int, Item> _byId = new Dictionary<int, Item>();
        ClientGame _g;

        public static GoalView Create(ClientGame g)
        {
            var v = new GameObject("Doelen").AddComponent<GoalView>();
            v._g = g;
            return v;
        }

        public void Clear()
        {
            foreach (var i in Items) if (i.Root != null) Destroy(i.Root.gameObject);
            Items.Clear(); _byId.Clear();
        }

        public void Read(PacketReader r)
        {
            int n = r.U8();
            var seen = new HashSet<int>();
            for (int k = 0; k < n; k++)
            {
                int id = r.I(); var kind = (GoalKind)r.U8(); int team = r.S8(); var state = (GoalState)r.U8(); int sub = r.U8();
                var pos = r.V3(); float yaw = r.Angle(), progress = r.S8() / 100f, radius = r.U8() / 10f; ulong who = r.U64();
                seen.Add(id);
                if (!_byId.TryGetValue(id, out var i))
                {
                    i = new Item { Id = id, Kind = kind, Sub = sub, Pos = pos, Yaw = yaw, Radius = radius, NextCall = Time.time + Random.Range(2f, GoalRules.CallEvery) };
                    _byId[id] = i;
                    Items.Add(i);
                    Build(i);
                    i.Root.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                }
                // Grote sprong (vlag terug naar huis): niet door de map laten glijden
                if ((pos - i.Pos).sqrMagnitude > 9f) i.Root.position = pos;
                i.Team = team; i.State = state; i.Pos = pos; i.Yaw = yaw; i.Progress = progress; i.Who = who;
                i.Mine = who == _g.MyId;
            }
            for (int k = Items.Count - 1; k >= 0; k--)
            {
                if (seen.Contains(Items[k].Id)) continue;
                Destroy(Items[k].Root.gameObject);
                _byId.Remove(Items[k].Id);
                Items.RemoveAt(k);
            }
        }

        // ------------------------------------------------------------ modellen

        void Build(Item i)
        {
            i.Root = new GameObject("Doel_" + i.Kind).transform;
            i.Root.SetParent(transform, false);
            switch (i.Kind)
            {
                case GoalKind.Person:
                    i.Rig = CharacterRig.Create(i.Root, Civilian(i.Id), "");
                    i.Rig.Low = i.Sub == 1 ? 2f : i.Sub == 2 ? 1f : 0f;
                    i.Rig.Sit = i.Sub == 0 ? 1f : 0f;
                    break;
                case GoalKind.Rescue:
                {
                    var ring = Ring(i.Root, i.Radius, 0.1f);
                    var sign = new MeshGen();
                    sign.Box(new Vector3(0, 0.02f, 0), new Vector3(0.35f, 0.02f, 1.1f));
                    sign.Box(new Vector3(0, 0.02f, 0), new Vector3(1.1f, 0.021f, 0.35f));
                    i.Colored = new[] { ring, sign.Attach(i.Root, "kruis", MatLib.Solid(Color.white), false).GetComponent<Renderer>() };
                    break;
                }
                case GoalKind.Zone:
                    i.Colored = new[] { Ring(i.Root, i.Radius, 0.14f) };
                    break;
                case GoalKind.Flag:
                {
                    var foot = new MeshGen();
                    foot.Cyl(new Vector3(0, 0.03f, 0), 0.22f, 0.18f, 0.06f, 18);
                    foot.Cyl(new Vector3(0, 1.15f, 0), 0.022f, 0.018f, 2.2f, 8);
                    foot.SpherePart(new Vector3(0, 2.27f, 0), Vector3.one * 0.04f, 0, 180, 0, 360, 5, 8);
                    foot.Attach(i.Root, "stok", MatLib.Solid(new Color(0.55f, 0.55f, 0.52f), 0.6f, 0.6f));
                    // Doek uit smalle banen die elk iets verder draaien: golft zonder zware mesh
                    var parent = new GameObject("doek").transform;
                    parent.SetParent(i.Root, false);
                    parent.localPosition = new Vector3(0, 1.88f, 0.02f);
                    i.Cloth = parent;
                    var parts = new List<Renderer>();
                    for (int k = 0; k < 6; k++)
                    {
                        var strip = new MeshGen();
                        strip.Box(new Vector3(0, 0, 0.085f), new Vector3(0.012f, 0.62f, 0.175f));
                        var go = strip.Attach(parent, "baan", MatLib.Solid(Color.white));
                        go.transform.localPosition = new Vector3(0, 0, k == 0 ? 0 : 0.17f);
                        parts.Add(go.GetComponent<Renderer>());
                        parent = go.transform;
                    }
                    i.Colored = parts.ToArray();
                    break;
                }
            }
        }

        static Renderer Ring(Transform parent, float radius, float width)
        {
            var g = new MeshGen();
            int n = Mathf.CeilToInt(radius * 9f);
            float len = 2f * Mathf.PI * radius / n * 0.72f;
            for (int k = 0; k < n; k++)
            {
                g.M = Matrix4x4.Rotate(Quaternion.Euler(0, 360f * k / n, 0));
                g.Box(new Vector3(0, 0.015f, radius), new Vector3(len, 0.02f, width));
            }
            return g.Attach(parent, "ring", MatLib.Solid(Color.white), false).GetComponent<Renderer>();
        }

        /// <summary>Gewone kleren, bij iedereen dezelfde persoon (hangt alleen van het nummer af).</summary>
        static CharacterData Civilian(int id)
        {
            var d = new CharacterData();
            var rnd = new System.Random(id * 7919 + 13);
            for (int i = 0; i < CharacterData.Options.Length; i++) d.Values[i] = rnd.Next(CharacterData.Options[i].Names.Length);
            foreach (var key in new[] { "headgear", "eyewear", "pattern", "vest", "gloves", "kneepads" }) d[key] = 0;
            d["shirt"] = 3 + rnd.Next(4);      // grijs, zwart, marine of licht: valt op naast de uniformen
            d["pants"] = 1 + rnd.Next(5);
            return d;
        }

        // ------------------------------------------------------------ elke frame

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            var ear = _g.Cam != null ? _g.Cam.transform.position : Vector3.zero;
            foreach (var i in Items)
            {
                if (i.Colored != null && i.ShownTeam != i.Team)
                {
                    i.ShownTeam = i.Team;
                    var c = i.Team >= 0 ? UiKit.TeamColor(i.Team) : new Color(0.8f, 0.8f, 0.75f);
                    var m = i.Kind == GoalKind.Flag ? MatLib.Solid(c, 0.1f) : ArenaView.Glow(c);
                    foreach (var r in i.Colored) r.sharedMaterial = m;
                }
                if (i.Kind == GoalKind.Person) TickPerson(i, dt, t, ear);
                else if (i.Kind == GoalKind.Flag) TickFlag(i, dt, t);
            }
        }

        void TickPerson(Item i, float dt, float t, Vector3 ear)
        {
            float f = 1f - Mathf.Exp(-14f * dt);
            i.Root.position = Vector3.Lerp(i.Root.position, i.Pos, f);
            i.Root.rotation = Quaternion.Slerp(i.Root.rotation, Quaternion.Euler(0, i.Yaw, 0), f);
            bool up = i.State == GoalState.Moving, left = i.State == GoalState.Dropped;     // achtergelaten: op de hurken
            float low = up ? 0f : left ? 1f : i.Sub == 1 ? 2f : i.Sub == 2 ? 1f : 0f;
            i.Rig.Low = Mathf.MoveTowards(i.Rig.Low, low, dt * 2.5f);
            i.Rig.Sit = Mathf.MoveTowards(i.Rig.Sit, !up && !left && i.Sub == 0 ? 1f : 0f, dt * 2.5f);
            i.Rig.Waving = t < i.WaveUntil || i.State == GoalState.Finding;
            if (up || i.State == GoalState.Finding || t < i.NextCall) return;
            i.NextCall = t + GoalRules.CallEvery * Random.Range(0.75f, 1.25f);
            i.WaveUntil = t + 2.5f;
            float d = Vector3.Distance(ear, i.Pos);
            if (d > GoalRules.CallRange) return;
            float loud = 1f - d / GoalRules.CallRange;
            Sfx.Play(Sfx.Help(i.Id % 3), i.Pos + Vector3.up * 0.8f, 0.25f + 0.75f * loud);
        }

        void TickFlag(Item i, float dt, float t)
        {
            bool carried = i.State == GoalState.Moving;
            var pos = i.Pos; float yaw = i.Yaw, tilt = 0f;
            bool hide = false;
            if (carried)
            {
                // Op de rug van de drager, op zijn vloeiende positie
                if (i.Mine && _g.Player != null) { pos = _g.Player.transform.position; yaw = _g.Player.Yaw; hide = !_g.Player.ThirdPerson; }
                else if (_g.Avatars.TryGetValue(i.Who, out var a) && a != null) { pos = a.transform.position; yaw = a.Yaw; }
                pos += Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0.45f, -0.24f);
                tilt = -14f;
                i.Root.position = pos;
            }
            else i.Root.position = Vector3.Lerp(i.Root.position, pos, 1f - Mathf.Exp(-14f * dt));
            if (i.State == GoalState.Dropped) tilt = 38f;
            i.Root.rotation = Quaternion.Euler(tilt, yaw + (carried ? 180f : 0f), 0);
            if (i.Root.gameObject.activeSelf == hide) i.Root.gameObject.SetActive(!hide);
            float wave = carried ? 9f : 5f;
            int k = 0;
            for (var c = i.Cloth.childCount > 0 ? i.Cloth.GetChild(0) : null; c != null; c = c.childCount > 0 ? c.GetChild(0) : null)
                c.localRotation = Quaternion.Euler(0, Mathf.Sin(t * wave - k * 0.9f + i.Id) * (k++ == 0 ? 6f : 13f), 0);
        }

        // ------------------------------------------------------------ voor de kaart en het scherm

        public static string Letter(Item i) => ((char)('A' + i.Sub)).ToString();

        /// <summary>Wat er op de kaart mag. Een vermiste staat er pas op als hij gevonden is.</summary>
        public IEnumerable<(Vector3 pos, Color color, string name)> OnMap()
        {
            foreach (var i in Items)
            {
                bool ours = _g.MyTeam < 0 || i.Team == _g.MyTeam;
                switch (i.Kind)
                {
                    case GoalKind.Person:
                        if (i.State == GoalState.Dropped || (i.State == GoalState.Moving && ours)) yield return (i.Pos, new Color(1f, 0.85f, 0.3f), "Vermiste");
                        break;
                    case GoalKind.Rescue: if (ours) yield return (i.Pos, new Color(0.35f, 0.9f, 0.45f), "Ophaalpunt"); break;
                    case GoalKind.Flag: yield return (i.Pos, UiKit.TeamColor(i.Team), "Vlag"); break;
                    case GoalKind.Zone: yield return (i.Pos, i.Team >= 0 ? UiKit.TeamColor(i.Team) : Color.white, Letter(i)); break;
                }
            }
        }
    }
}
