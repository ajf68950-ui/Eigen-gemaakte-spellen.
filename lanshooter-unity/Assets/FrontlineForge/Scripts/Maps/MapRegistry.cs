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
        /// <summary>Waar de spectator-camera begint.</summary>
        public Vector3 SpectatorStart = new Vector3(0, 6, -10);
        /// <summary>Onder deze hoogte ben je uit de map gevallen.</summary>
        public float KillY = -20f;

        public GameObject Root { get; private set; }

        /// <summary>Bouwt de map. visuals = false op de dedicated server (alleen botsing).</summary>
        public GameObject Build(bool visuals)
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

    /// <summary>Alle maps. Nieuwe map? Klasse maken en hier toevoegen.</summary>
    public static class MapRegistry
    {
        public const string DefaultMap = "dagbesteding";   // GOK: zelfde standaard als Godot-versie
        public static readonly string[] Ids = { "dagbesteding", "arena" };

        public static MapBase Create(string id)
        {
            switch (id)
            {
                case "arena": return new ArenaMap();
                default: return new DagbestedingMap();
            }
        }

        public static string NameOf(string id) => Create(id).DisplayName;
        public static bool IsValid(string id) => System.Array.IndexOf(Ids, id) >= 0;
    }
}
