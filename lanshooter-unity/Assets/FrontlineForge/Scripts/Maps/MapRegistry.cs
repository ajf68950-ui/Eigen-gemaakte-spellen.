using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>Basis voor een map die zichzelf in code opbouwt.</summary>
    public abstract class MapBase
    {
        public abstract string Id { get; }
        public abstract string DisplayName { get; }
        public abstract string Description { get; }

        /// <summary>Spawnpunten per team (Unity-wereld) met kijkrichting (graden).</summary>
        public readonly List<(Vector3 pos, float yaw)>[] Spawns = { new List<(Vector3, float)>(), new List<(Vector3, float)>() };
        /// <summary>Plekken waar bots naartoe lopen.</summary>
        public readonly List<Vector3> BotPoints = new List<Vector3>();
        /// <summary>Plekken waar een vermiste verstopt kan zitten (vloerhoogte). pose = "zit", "lig" of "hurk". Leeg = map heeft ze niet.</summary>
        public readonly List<(Vector3 pos, float yaw, string pose)> Survivors = new List<(Vector3, float, string)>();
        /// <summary>Ophaalpunten waar je een gevonden vermiste heen brengt: [0] = team 1, [1] = team 2.</summary>
        public readonly List<(Vector3 pos, float radius)> RescueZones = new List<(Vector3, float)>();
        /// <summary>Plekken om te veroveren in de modus Zones (A, B, C). Leeg = het spel kiest ze zelf.</summary>
        public readonly List<(Vector3 pos, string name)> Zones = new List<(Vector3, string)>();
        /// <summary>Waar de spectator-camera begint.</summary>
        public Vector3 SpectatorStart = new Vector3(0, 6, -10);
        /// <summary>Onder deze hoogte ben je uit de map gevallen.</summary>
        public float KillY = -20f;

        public GameObject Root { get; protected set; }

        /// <summary>Bouwt de map. visuals = false op de dedicated server (alleen botsing).</summary>
        public virtual GameObject Build(bool visuals)
        {
            Root = new GameObject("Map_" + Id);
            var kit = new MapKit(Root.transform, visuals);
            BuildInto(kit, Root.transform, visuals);
            kit.Finish();
            if (visuals) SetupLighting(Root.transform);
            Debug.Log($"[Map] {DisplayName} gebouwd ({kit.ColliderCount} botsvormen, beeld: {visuals}).");
            return Root;
        }

        protected abstract void BuildInto(MapKit kit, Transform root, bool visuals);
        protected abstract void SetupLighting(Transform root);
    }

    /// <summary>
    /// Alle maps. Twee soorten:
    /// - code-maps (DagbestedingMap, ArenaMap, HospitalMap) die zichzelf opbouwen;
    /// - bewerkbare maps: een prefab in Resources/FFMaps/&lt;id&gt;.prefab met een MapInfo erop.
    ///   Bestaat die prefab, dan wint hij van de code-map met dezelfde id. Maken en bewerken
    ///   via het editor-menu "Frontline Forge > Maps". Lijst staat in Resources/FFMaps/maps.txt.
    /// </summary>
    public static class MapRegistry
    {
        public const string DefaultMap = "dagbesteding";   // GOK: zelfde standaard als Godot-versie
        public static readonly string[] CodeIds = { "dagbesteding", "arena", "ziekenhuis" };

        static string[] _ids;
        static Dictionary<string, (string name, string desc)> _index;

        static void LoadIndex()
        {
            if (_index != null) return;
            _index = new Dictionary<string, (string, string)>();
            var ids = new List<string>(CodeIds);
            var txt = Resources.Load<TextAsset>("FFMaps/maps");
            if (txt != null)
                foreach (var line in txt.text.Split('\n'))
                {
                    var parts = line.Trim().Split('|');
                    if (parts.Length < 1 || parts[0] == "" || parts[0].StartsWith("#")) continue;
                    _index[parts[0]] = (parts.Length > 1 ? parts[1] : parts[0], parts.Length > 2 ? parts[2] : "");
                    if (!ids.Contains(parts[0])) ids.Add(parts[0]);
                }
            _ids = ids.ToArray();
        }

        /// <summary>Na het bakken of toevoegen van een map in de editor.</summary>
        public static void Reload() { _index = null; _ids = null; }

        public static string[] Ids { get { LoadIndex(); return _ids; } }

        public static MapBase Create(string id)
        {
            var prefab = Resources.Load<GameObject>("FFMaps/" + id);
            if (prefab != null && prefab.GetComponent<MapInfo>() != null) return new PrefabMap(prefab);
            return CreateCode(id);
        }

        /// <summary>Altijd de versie uit code (voor het bakken naar een prefab).</summary>
        public static MapBase CreateCode(string id)
        {
            switch (id)
            {
                case "arena": return new ArenaMap();
                case "ziekenhuis": return new HospitalMap();
                default: return new DagbestedingMap();
            }
        }

        public static string NameOf(string id)
        {
            LoadIndex();
            if (_index.TryGetValue(id, out var e)) return e.name;
            return System.Array.IndexOf(CodeIds, id) >= 0 ? CreateCode(id).DisplayName : id;
        }

        public static string DescriptionOf(string id)
        {
            LoadIndex();
            if (_index.TryGetValue(id, out var e) && e.desc != "") return e.desc;
            return System.Array.IndexOf(CodeIds, id) >= 0 ? CreateCode(id).Description : "";
        }

        public static bool IsValid(string id) => System.Array.IndexOf(Ids, id) >= 0;
    }
}
