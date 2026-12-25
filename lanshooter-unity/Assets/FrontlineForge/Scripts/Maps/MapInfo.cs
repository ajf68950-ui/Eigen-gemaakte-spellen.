using UnityEngine;
using UnityEngine.Rendering;

namespace FF
{
    /// <summary>
    /// Staat op de bovenste GameObject van een bewerkbare map (prefab in Resources/FFMaps).
    /// Naam, omschrijving en omgeving (omgevingslicht en mist). Spawns, botpunten en de
    /// spectator-start zijn losse objecten met een MapMarker eronder: verplaats ze gewoon.
    /// </summary>
    [DisallowMultipleComponent]
    public class MapInfo : MonoBehaviour
    {
        [Tooltip("Korte naam zonder spaties, zelfde als de bestandsnaam van de prefab.")]
        public string Id = "nieuwe_map";
        public string DisplayName = "Nieuwe map";
        [TextArea(2, 4)] public string Description = "";
        [Tooltip("Onder deze hoogte ben je uit de map gevallen.")]
        public float KillY = -20f;

        [Header("Omgevingslicht")]
        public Color AmbientSky = new Color(0.36f, 0.38f, 0.42f);
        public Color AmbientEquator = new Color(0.30f, 0.27f, 0.23f);
        public Color AmbientGround = new Color(0.14f, 0.12f, 0.10f);

        [Header("Lucht")]
        [Tooltip("Skybox-materiaal. Leeg = effen lucht.")]
        public Material Sky;
        [Range(0f, 1.5f)] public float Reflections = 1f;

        [Header("Mist")]
        public bool Fog = true;
        public Color FogColor = new Color(0.62f, 0.66f, 0.70f);
        public float FogStart = 40f;
        public float FogEnd = 160f;

        /// <summary>Zet omgevingslicht, mist en de zon (eerste Directional Light in de map).</summary>
        public void ApplyEnvironment()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
            RenderSettings.fog = Fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            RenderSettings.skybox = Sky;
            RenderSettings.reflectionIntensity = Reflections;
            var baked = GetComponent<BakedLight>();
            if (baked != null) baked.Apply();
            foreach (var l in GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Directional) { RenderSettings.sun = l; break; }
        }

        /// <summary>Huidige omgeving overnemen (bij het bakken van een code-map).</summary>
        public void CaptureEnvironment()
        {
            AmbientSky = RenderSettings.ambientSkyColor;
            AmbientEquator = RenderSettings.ambientEquatorColor;
            AmbientGround = RenderSettings.ambientGroundColor;
            Fog = RenderSettings.fog;
            FogColor = RenderSettings.fogColor;
            FogStart = RenderSettings.fogStartDistance;
            FogEnd = RenderSettings.fogEndDistance;
        }
    }

    /// <summary>Map uit een prefab (zelf bewerkt in de editor).</summary>
    public class PrefabMap : MapBase
    {
        readonly GameObject _prefab;
        readonly MapInfo _info;

        public PrefabMap(GameObject prefab)
        {
            _prefab = prefab;
            _info = prefab.GetComponent<MapInfo>();
        }

        public override string Id => _info.Id;
        public override string DisplayName => _info.DisplayName;
        public override string Description => _info.Description;

        public override GameObject Build(bool visuals)
        {
            Root = Object.Instantiate(_prefab);
            Root.name = "Map_" + Id;
            KillY = _info.KillY;
            Spawns[0].Clear(); Spawns[1].Clear(); BotPoints.Clear(); Survivors.Clear(); RescueZones.Clear(); Zones.Clear();
            foreach (var m in Root.GetComponentsInChildren<MapMarker>(true))
            {
                var t = m.transform;
                switch (m.Type)
                {
                    case MapMarker.Kind.SpawnTeam1: Spawns[0].Add((t.position, t.eulerAngles.y)); break;
                    case MapMarker.Kind.SpawnTeam2: Spawns[1].Add((t.position, t.eulerAngles.y)); break;
                    case MapMarker.Kind.BotPoint: BotPoints.Add(t.position); break;
                    case MapMarker.Kind.Spectator: SpectatorStart = t.position; break;
                    case MapMarker.Kind.Survivor: Survivors.Add((t.position, t.eulerAngles.y, m.Item == "" ? "zit" : m.Item.Trim().ToLowerInvariant())); break;
                    case MapMarker.Kind.Rescue: RescueZones.Insert(MapMarker.TeamOf(m.Item) == 1 ? 0 : RescueZones.Count, (t.position, MapMarker.RadiusOf(m.Item))); break;
                    case MapMarker.Kind.Zone: Zones.Add((t.position, m.Item.Trim())); break;
                }
            }
            if (visuals) Root.GetComponent<MapInfo>().ApplyEnvironment();
            else foreach (var l in Root.GetComponentsInChildren<Light>(true)) l.enabled = false;
            if (Spawns[0].Count == 0 || Spawns[1].Count == 0)
                Debug.LogWarning($"[Map] {DisplayName}: geen spawnplekken voor een team. Zet MapMarkers (SpawnTeam1/SpawnTeam2) in de map.");
            Debug.Log($"[Map] {DisplayName} geladen uit prefab (beeld: {visuals}).");
            return Root;
        }

        protected override void BuildInto(MapKit kit, Transform root, bool visuals) { }
        protected override void SetupLighting(Transform root) { }
    }
}
