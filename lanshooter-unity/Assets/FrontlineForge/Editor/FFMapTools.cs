using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace FF.EditorTools
{
    /// <summary>
    /// Menu "Frontline Forge > Maps": maps omzetten naar een bewerkbare prefab, een nieuwe
    /// lege map maken en de maplijst bijwerken.
    ///
    /// Een bewerkbare map is een prefab in Assets/FrontlineForge/Resources/FFMaps/&lt;id&gt;.prefab
    /// met een MapInfo erop. Dubbelklik erop om hem te bewerken: muren verschuiven, meubels
    /// of eigen modellen erin slepen, lampen zetten, spawnplekken (MapMarker) verplaatsen.
    /// Het spel en de server gebruiken die prefab dan in plaats van de map uit code.
    /// Meshes en materialen van een gebakken map staan in Assets/FrontlineForge/Maps/&lt;id&gt;/.
    /// </summary>
    public static class FFMapTools
    {
        public const string PrefabDir = "Assets/FrontlineForge/Resources/FFMaps";
        const string DataDir = "Assets/FrontlineForge/Maps";

        // ------------------------------------------------------------ menu

        [MenuItem("Frontline Forge/Maps/Dagbesteding bewerkbaar maken", false, 100)]
        static void MenuBakeDagbesteding() => BakeWithConfirm("dagbesteding");

        [MenuItem("Frontline Forge/Maps/Testarena bewerkbaar maken", false, 101)]
        static void MenuBakeArena() => BakeWithConfirm("arena");

        [MenuItem("Frontline Forge/Maps/Dagbesteding openen", false, 120)]
        static void MenuOpenDagbesteding() => Open("dagbesteding");

        [MenuItem("Frontline Forge/Maps/Nieuwe lege map", false, 121)]
        static void MenuNewMap() => NewMap();

        [MenuItem("Frontline Forge/Maps/Mapmap tonen", false, 122)]
        static void MenuShowFolder()
        {
            EnsureFolder(PrefabDir);
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Object>(PrefabDir);
        }

        [MenuItem("Frontline Forge/Maps/Maplijst bijwerken", false, 140)]
        static void MenuIndex()
        {
            int n = WriteIndex();
            EditorUtility.DisplayDialog("Frontline Forge", $"Maplijst bijgewerkt: {n} bewerkbare map(s).", "OK");
        }

        /// <summary>Voor -executeMethod FF.EditorTools.FFMapTools.BakeAll (opdrachtregel).</summary>
        public static void BakeAll()
        {
            foreach (var id in MapRegistry.CodeIds) { Bake(id); FFLightBake.BakeLight(id); }
        }

        static void BakeWithConfirm(string id)
        {
            string path = PrefabDir + "/" + id + ".prefab";
            if (File.Exists(path) && !EditorUtility.DisplayDialog("Frontline Forge",
                    "Deze map is al bewerkbaar. Opnieuw maken vanuit de code overschrijft jouw aanpassingen aan " + path + ".\n\nDoorgaan?",
                    "Overschrijven", "Annuleren"))
                return;
            Bake(id);
            FFLightBake.BakeLight(id);
            Open(id);
        }

        static void Open(string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + id + ".prefab");
            if (prefab == null)
            {
                if (EditorUtility.DisplayDialog("Frontline Forge", "Deze map is nog niet bewerkbaar. Nu maken?", "Ja", "Nee")) BakeWithConfirm(id);
                return;
            }
            AssetDatabase.OpenAsset(prefab);
        }

        // ------------------------------------------------------------ bakken

        /// <summary>Bouwt een code-map en bewaart hem als prefab met eigen meshes en materialen.</summary>
        public static string Bake(string id)
        {
            EnsureFolder(PrefabDir);
            var env = new EnvBackup();
            var map = MapRegistry.CreateCode(id);
            GameObject root = null;
            string prefabPath = PrefabDir + "/" + id + ".prefab";
            try
            {
                EditorUtility.DisplayProgressBar("Frontline Forge", "Map " + map.DisplayName + " bouwen...", 0.1f);
                root = map.Build(true);
                root.name = map.DisplayName;
                var info = root.AddComponent<MapInfo>();
                info.Id = id;
                info.DisplayName = map.DisplayName;
                info.Description = map.Description;
                info.KillY = map.KillY;
                info.CaptureEnvironment();

                var markers = new GameObject("Markers").transform;
                markers.SetParent(root.transform, false);
                Marker(markers, "Spectator start", MapMarker.Kind.Spectator, map.SpectatorStart, 0f);
                for (int t = 0; t < 2; t++)
                {
                    var group = new GameObject(t == 0 ? "Spawns Team 1" : "Spawns Team 2").transform;
                    group.SetParent(markers, false);
                    int i = 1;
                    foreach (var s in map.Spawns[t])
                        Marker(group, "Spawn " + i++, t == 0 ? MapMarker.Kind.SpawnTeam1 : MapMarker.Kind.SpawnTeam2, s.pos, s.yaw);
                }
                var bots = new GameObject("Botpunten").transform;
                bots.SetParent(markers, false);
                int b = 1;
                foreach (var p in map.BotPoints) Marker(bots, "Botpunt " + b++, MapMarker.Kind.BotPoint, p, 0f);
                if (map.Survivors.Count > 0 || map.RescueZones.Count > 0)
                {
                    var found = new GameObject("Vermisten en ophaalpunten").transform;
                    found.SetParent(markers, false);
                    int v = 1, o = 1;
                    foreach (var s in map.Survivors) Marker(found, "Vermiste " + v++, MapMarker.Kind.Survivor, s.pos, s.yaw, s.pose);
                    foreach (var r in map.RescueZones)
                        Marker(found, "Ophaalpunt Team " + o, MapMarker.Kind.Rescue, r.pos, 0f, r.radius.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";" + o++);
                }
                if (map.Zones.Count > 0)
                {
                    var zones = new GameObject("Zones").transform;
                    zones.SetParent(markers, false);
                    foreach (var z in map.Zones) Marker(zones, "Zone " + z.name, MapMarker.Kind.Zone, z.pos, 0f, z.name);
                }

                EditorUtility.DisplayProgressBar("Frontline Forge", "Meshes en materialen bewaren...", 0.5f);
                string dir = DataDir + "/" + id;
                if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir);
                EnsureFolder(dir);
                SaveMeshes(root, dir + "/" + id + "_meshes.asset");
                SaveMaterials(root, dir);

                EditorUtility.DisplayProgressBar("Frontline Forge", "Prefab bewaren...", 0.9f);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool ok);
                if (!ok) Debug.LogError("[FF] Prefab bewaren mislukt: " + prefabPath);
                else Debug.Log("[FF] Map bewerkbaar gemaakt: " + prefabPath);
            }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                env.Restore();
                EditorUtility.ClearProgressBar();
            }
            AssetDatabase.SaveAssets();
            WriteIndex();
            return prefabPath;
        }

        static void Marker(Transform parent, string name, MapMarker.Kind kind, Vector3 pos, float yaw, string item = "")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var m = go.AddComponent<MapMarker>();
            m.Type = kind;
            m.Item = item;
        }

        static void SaveMeshes(GameObject root, string path)
        {
            bool first = true;
            int n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m == null || AssetDatabase.Contains(m)) continue;
                m.name = mf.gameObject.name + "_" + n++;
                if (first) { AssetDatabase.CreateAsset(m, path); first = false; }
                else AssetDatabase.AddObjectToAsset(m, path);
            }
        }

        static void SaveMaterials(GameObject root, string dir)
        {
            var copies = new Dictionary<Material, Material>();
            var names = new HashSet<string>();
            var texCopies = new Dictionary<Texture, Texture>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || AssetDatabase.Contains(m)) continue;
                    if (!copies.TryGetValue(m, out var copy))
                    {
                        copy = new Material(m);
                        foreach (var prop in copy.GetTexturePropertyNames())
                        {
                            var tex = copy.GetTexture(prop);
                            if (tex == null || AssetDatabase.Contains(tex)) continue;
                            if (tex == Texture2D.whiteTexture) { copy.SetTexture(prop, null); continue; }
                            if (!texCopies.TryGetValue(tex, out var saved))
                            {
                                saved = tex;
                                AssetDatabase.CreateAsset(saved, dir + "/" + Safe(tex.name == "" ? "textuur" : tex.name) + "_" + texCopies.Count + ".asset");
                                texCopies[tex] = saved;
                            }
                            copy.SetTexture(prop, saved);
                        }
                        string baseName = Safe(m.name.Replace("FFV_", "v_").Replace("FF_", ""));
                        string name = baseName;
                        for (int k = 2; !names.Add(name); k++) name = baseName + "_" + k;
                        AssetDatabase.CreateAsset(copy, dir + "/" + name + ".mat");
                        copies[m] = copy;
                    }
                    mats[i] = copy;
                }
                r.sharedMaterials = mats;
            }
        }

        static string Safe(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }

        // ------------------------------------------------------------ nieuwe map

        static void NewMap()
        {
            EnsureFolder(PrefabDir);
            int n = 1;
            while (File.Exists($"{PrefabDir}/nieuwe_map_{n}.prefab")) n++;
            string id = "nieuwe_map_" + n;
            var env = new EnvBackup();
            var root = new GameObject("Nieuwe map " + n);
            try
            {
                var info = root.AddComponent<MapInfo>();
                info.Id = id;
                info.DisplayName = "Nieuwe map " + n;
                info.Description = "Zelfgemaakte map.";
                info.Fog = false;

                string dir = DataDir + "/" + id;
                EnsureFolder(dir);
                var grass = new Material(MatLib.Get("grass"));
                AssetDatabase.CreateAsset(grass, dir + "/grond.mat");

                // Grond 60 x 60 m (een Unity-Plane is 10 x 10 m)
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "Grond";
                ground.transform.SetParent(root.transform, false);
                ground.transform.localScale = new Vector3(6f, 1f, 6f);
                ground.GetComponent<MeshRenderer>().sharedMaterial = grass;
                ground.isStatic = true;

                var sun = new GameObject("Zon").AddComponent<Light>();
                sun.transform.SetParent(root.transform, false);
                sun.type = LightType.Directional;
                sun.color = new Color(1f, 0.95f, 0.86f);
                sun.intensity = 1.5f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

                var markers = new GameObject("Markers").transform;
                markers.SetParent(root.transform, false);
                Marker(markers, "Spectator start", MapMarker.Kind.Spectator, new Vector3(0, 12, -28), 0f);
                for (int t = 0; t < 2; t++)
                {
                    var group = new GameObject(t == 0 ? "Spawns Team 1" : "Spawns Team 2").transform;
                    group.SetParent(markers, false);
                    float z = t == 0 ? -24f : 24f;
                    for (int i = 0; i < 12; i++)
                        Marker(group, "Spawn " + (i + 1), t == 0 ? MapMarker.Kind.SpawnTeam1 : MapMarker.Kind.SpawnTeam2,
                            new Vector3(-7.5f + (i % 6) * 3f, 0.05f, z + (i / 6) * (t == 0 ? -2.5f : 2.5f)), t == 0 ? 0f : 180f);
                }
                var bots = new GameObject("Botpunten").transform;
                bots.SetParent(markers, false);
                for (int i = 0; i < 9; i++)
                    Marker(bots, "Botpunt " + (i + 1), MapMarker.Kind.BotPoint, new Vector3(-15f + (i % 3) * 15f, 0f, -15f + (i / 3) * 15f), 0f);

                string path = PrefabDir + "/" + id + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[FF] Nieuwe map: " + path + ". Hernoem het bestand om de id te veranderen.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                env.Restore();
            }
            AssetDatabase.SaveAssets();
            WriteIndex();
            Open(id);
        }

        // ------------------------------------------------------------ maplijst

        static bool _writing;

        /// <summary>
        /// Schrijft Resources/FFMaps/maps.txt (id|naam|omschrijving) uit alle map-prefabs.
        /// De id is altijd de bestandsnaam van de prefab. Gebeurt ook vanzelf bij bewaren en bouwen.
        /// </summary>
        public static int WriteIndex()
        {
            if (_writing) return 0;
            _writing = true;
            int count = 0;
            try
            {
                EnsureFolder(PrefabDir);
                var lines = new List<string> { "# Gemaakt door Frontline Forge > Maps. Niet met de hand bewerken." };
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var info = prefab != null ? prefab.GetComponent<MapInfo>() : null;
                    if (info == null) continue;
                    string id = Path.GetFileNameWithoutExtension(path);
                    if (info.Id != id)
                    {
                        info.Id = id;
                        EditorUtility.SetDirty(prefab);
                        PrefabUtility.SavePrefabAsset(prefab);
                    }
                    lines.Add(id + "|" + Clean(info.DisplayName) + "|" + Clean(info.Description));
                    count++;
                }
                string file = PrefabDir + "/maps.txt";
                string text = string.Join("\n", lines) + "\n";
                if (!File.Exists(file) || File.ReadAllText(file) != text)
                {
                    File.WriteAllText(file, text);
                    AssetDatabase.ImportAsset(file);
                }
                MapRegistry.Reload();
            }
            finally { _writing = false; }
            return count;
        }

        static string Clean(string s) => (s ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim();

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Omgevingslicht en mist van de open scene terugzetten na het bouwen.</summary>
        class EnvBackup
        {
            readonly AmbientMode _mode = RenderSettings.ambientMode;
            readonly Color _sky = RenderSettings.ambientSkyColor, _eq = RenderSettings.ambientEquatorColor, _gr = RenderSettings.ambientGroundColor;
            readonly bool _fog = RenderSettings.fog;
            readonly FogMode _fogMode = RenderSettings.fogMode;
            readonly Color _fogColor = RenderSettings.fogColor;
            readonly float _fs = RenderSettings.fogStartDistance, _fe = RenderSettings.fogEndDistance;
            readonly Light _sun = RenderSettings.sun;

            public void Restore()
            {
                RenderSettings.ambientMode = _mode;
                RenderSettings.ambientSkyColor = _sky; RenderSettings.ambientEquatorColor = _eq; RenderSettings.ambientGroundColor = _gr;
                RenderSettings.fog = _fog; RenderSettings.fogMode = _fogMode; RenderSettings.fogColor = _fogColor;
                RenderSettings.fogStartDistance = _fs; RenderSettings.fogEndDistance = _fe;
                RenderSettings.sun = _sun;
            }
        }
    }

    /// <summary>Maplijst bijwerken als er een map-prefab bewaard wordt.</summary>
    class FFMapIndexWatcher : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool touched = false;
            foreach (var list in new[] { imported, deleted, moved, movedFrom })
                foreach (var p in list)
                    if (p.StartsWith(FFMapTools.PrefabDir) && p.EndsWith(".prefab")) touched = true;
            if (touched) EditorApplication.delayCall += () => FFMapTools.WriteIndex();
        }
    }

    /// <summary>Voor elke build de maplijst bijwerken.</summary>
    class FFMapIndexPreBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => FFMapTools.WriteIndex();
    }
}
