using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FF.EditorTools
{
    /// <summary>
    /// Bakt het licht van een bewerkbare map (prefab) en bewaart het in die prefab.
    /// De vorm van de map verandert niet: eigen aanpassingen blijven staan. Doe dit opnieuw
    /// na het verschuiven van muren of lampen (Frontline Forge > Maps > Licht bakken).
    ///
    /// - gebouw en terrein: lightmap + zonschaduw (shadowmask);
    /// - meubels, auto's, groen: licht per hoekpunt (FF/VertexLit), berekend uit de light probes;
    /// - spelers en wapens: light probes;
    /// - gladde vloeren, ruiten, lak: reflection probe per ruimte.
    /// Tijdens het spelen staan de lampen uit, dus het is ook sneller dan voorheen.
    /// </summary>
    public static class FFLightBake
    {
        const string DataDir = "Assets/FrontlineForge/Maps";
        const string MainScene = "Assets/FrontlineForge/Scenes/Main.unity";
        const string SkyDir = "Assets/FrontlineForge/Sky";

        [MenuItem("Frontline Forge/Maps/Licht bakken: Dagbesteding", false, 110)]
        static void MenuDag() => BakeAsk("dagbesteding");
        [MenuItem("Frontline Forge/Maps/Licht bakken: Testarena", false, 111)]
        static void MenuArena() => BakeAsk("arena");
        [MenuItem("Frontline Forge/Maps/Licht bakken: Verlaten ziekenhuis", false, 112)]
        static void MenuHospital() => BakeAsk("ziekenhuis");
        [MenuItem("Frontline Forge/Maps/Licht bakken: gekozen map (prefab)", false, 113)]
        static void MenuSelected()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null) path = stage.assetPath;
            if (path.StartsWith(FFMapTools.PrefabDir) && path.EndsWith(".prefab")) BakeAsk(Path.GetFileNameWithoutExtension(path));
            else EditorUtility.DisplayDialog("Frontline Forge", "Kies eerst een map in " + FFMapTools.PrefabDir + ".", "OK");
        }

        static void BakeAsk(string id)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            StageUtility.GoToMainStage();
            BakeLight(id);
        }

        /// <summary>Opdrachtregel: alles uit de code bouwen en het licht bakken.</summary>
        public static void BakeEverythingCli()
        {
            FFMapTools.BakeAll();
        }

        /// <summary>Opdrachtregel: een map uit de code bouwen en het licht bakken (-bakmap dagbesteding).</summary>
        public static void BakeOneCli()
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-bakmap");
            if (i < 0 || i + 1 >= a.Length) { Debug.LogError("[Licht] Geef -bakmap <id> mee."); return; }
            FFMapTools.Bake(a[i + 1]);
            BakeLight(a[i + 1]);
        }

        /// <summary>Opdrachtregel: alleen het licht van alle map-prefabs.</summary>
        public static void BakeLightCli()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { FFMapTools.PrefabDir }))
                BakeLight(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)));
        }

        public static void BakeLight(string id)
        {
            string prefabPath = FFMapTools.PrefabDir + "/" + id + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogError("[Licht] Map ontbreekt: " + prefabPath); return; }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string dir = DataDir + "/" + id + "/Licht";
            Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var info = root.GetComponent<MapInfo>();
            var baked = root.GetComponent<BakedLight>();
            if (baked == null) baked = root.AddComponent<BakedLight>();
            baked.Color = new Texture2D[0];

            if (info.Sky == null) info.Sky = SkyMaterial(id);
            EnsureVolume(root);

            // ---- lampen
            var lamps = new List<Light>();
            Light sun = null;
            foreach (var l in root.GetComponentsInChildren<Light>(true))
            {
                l.enabled = true;
                if (l.type == LightType.Directional && sun == null)
                {
                    sun = l;
                    l.lightmapBakeType = LightmapBakeType.Mixed;
                    l.shadows = LightShadows.Soft;
                    l.shadowAngle = 1.2f;
                    continue;
                }
                l.lightmapBakeType = LightmapBakeType.Baked;
                l.shadows = LightShadows.Soft;
                if (l.type == LightType.Point || l.type == LightType.Spot) l.shadowRadius = 0.22f;
                lamps.Add(l);
            }
            info.ApplyEnvironment();
            if (info.Sky != null)
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1f;
            }

            // ---- wat krijgt een lightmap
            Physics.SyncTransforms();
            var mapped = new List<MeshRenderer>();
            var vertex = new List<MeshRenderer>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || r.sharedMaterial == null) continue;
                bool vlit = r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "FF/VertexLit";
                bool glass = r.sharedMaterial.renderQueue >= (int)RenderQueue.Transparent;
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                flags = glass ? flags & ~StaticEditorFlags.ContributeGI : flags | StaticEditorFlags.ContributeGI;
                flags |= StaticEditorFlags.ReflectionProbeStatic;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
                if (glass) continue;
                if (vlit) { r.receiveGI = ReceiveGI.LightProbes; vertex.Add(r); continue; }
                var mesh = mf.sharedMesh;
                if (mesh.uv2 == null || mesh.uv2.Length != mesh.vertexCount)
                {
                    // Alleen onze eigen meshes; een geimporteerd model zet je op "Generate Lightmap UVs".
                    if (!AssetDatabase.GetAssetPath(mesh).EndsWith(".asset")) { r.receiveGI = ReceiveGI.LightProbes; continue; }
                    UnwrapParam.SetDefaults(out var up);
                    up.packMargin = 0.006f;
                    Unwrapping.GenerateSecondaryUVSet(mesh, up);
                    EditorUtility.SetDirty(mesh);
                }
                r.receiveGI = ReceiveGI.Lightmaps;
                r.stitchLightmapSeams = true;
                // Buiten is een kleinere resolutie genoeg
                r.scaleInLightmap = Roofed(r.bounds.center + Vector3.up * 0.3f) || r.bounds.size.y > 1f ? 1f : 0.45f;
                // Grasland buiten het hek: bijna geen lightmap nodig
                if (Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 120f) r.scaleInLightmap = 0.03f;
                mapped.Add(r);
            }

            var bounds = PlayBounds(root, info);
            var probeGo = PlaceProbes(root, bounds);
            var reflect = PlaceReflections(root, bounds);

            // ---- instellingen
            var ls = new LightingSettings
            {
                name = "licht_" + id,
                bakedGI = true,
                realtimeGI = false,
                mixedBakeMode = MixedLightingMode.Shadowmask,
                lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
                directionalityMode = LightmapsMode.NonDirectional,
                lightmapResolution = 20f,
                lightmapPadding = 4,
                lightmapMaxSize = 2048,
                directSampleCount = 64,
                indirectSampleCount = 512,
                environmentSampleCount = 256,
                maxBounces = 4,
                ao = true,
                aoMaxDistance = 0.6f,
                aoExponentIndirect = 1.2f,
                aoExponentDirect = 0.4f,
                filteringMode = LightingSettings.FilterMode.Auto,
                lightProbeSampleCountMultiplier = 2f,
            };
            AssetDatabase.CreateAsset(ls, dir + "/instellingen.lighting");
            Lightmapping.lightingSettings = ls;
            EditorSceneManager.SaveScene(scene, dir + "/licht.unity");

            Debug.Log($"[Licht] {id}: {mapped.Count} met lightmap, {vertex.Count} per hoekpunt, {probeGo.probePositions.Length} probes, {reflect.Count} spiegelpunten. Bakken...");
            if (!Lightmapping.Bake()) { Debug.LogError("[Licht] Bakken mislukt voor " + id); return; }

            // ---- bewaren in de prefab
            var maps = LightmapSettings.lightmaps;
            baked.Color = maps.Select(m => m.lightmapColor).ToArray();
            baked.ShadowMask = maps.Select(m => m.shadowMask).ToArray();
            var ok = mapped.Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < maps.Length).ToArray();
            baked.Renderers = ok;
            baked.Index = ok.Select(r => r.lightmapIndex).ToArray();
            baked.ScaleOffset = ok.Select(r => r.lightmapScaleOffset).ToArray();
            baked.BakedLamps = lamps.ToArray();
            baked.Sun = sun;
            if (sun != null)
            {
                baked.SunMaskChannel = sun.bakingOutput.occlusionMaskChannel;
                baked.SunProbeIndex = sun.bakingOutput.probeOcclusionLightIndex;
            }
            var probes = LightmapSettings.lightProbes;
            if (probes != null)
            {
                var copy = Object.Instantiate(probes);
                copy.name = "probes_" + id;
                string pp = dir + "/probes.asset";
                AssetDatabase.DeleteAsset(pp);
                AssetDatabase.CreateAsset(copy, pp);
                baked.Probes = copy;
                BakeVertices(vertex, sun);
            }
            foreach (var rp in reflect)
            {
                var tex = rp.bakedTexture;
                if (tex == null) continue;
                rp.mode = ReflectionProbeMode.Custom;
                rp.customBakedTexture = tex;
            }
            EditorUtility.SetDirty(baked);
            PrefabUtility.ApplyPrefabInstance(root, InteractionMode.AutomatedAction);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            long px = baked.Color.Where(c => c != null).Sum(c => (long)c.width * c.height);
            Debug.Log($"[Licht] {id} klaar in {clock.Elapsed.TotalSeconds:0} s: {baked.Color.Length} lightmap(s), {px / 1048576f:0.0} Mpixel.");
            if (File.Exists(MainScene)) EditorSceneManager.OpenScene(MainScene);
        }

        // ------------------------------------------------------------ licht per hoekpunt

        static void BakeVertices(List<MeshRenderer> list, Light sun)
        {
            var toSun = sun != null ? -sun.transform.forward : Vector3.up;
            // URP leest de zonschaduw in probes uit het kanaal van de shadowmask; probeOcclusionLightIndex is een lampnummer (kan > 3 zijn).
            int channel = sun != null ? Mathf.Clamp(sun.bakingOutput.occlusionMaskChannel, 0, 3) : 0;
            var res = new Color[1];
            var dirs = new Vector3[1];
            foreach (var r in list)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var v = mesh.vertices; var n = mesh.normals;
                var m = r.transform.localToWorldMatrix;
                bool leaf = r.sharedMaterial.IsKeywordEnabled("_ALPHATEST_ON");
                var pos = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    n[i] = m.MultiplyVector(n[i]).normalized;
                    v[i] = m.MultiplyPoint3x4(v[i]);
                    pos[i] = v[i] + n[i] * 0.12f;
                }
                var sh = new SphericalHarmonicsL2[v.Length];
                var occ = new Vector4[v.Length];
                LightProbes.CalculateInterpolatedLightAndOcclusionProbes(pos, sh, occ);
                var col = new Color[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    dirs[0] = n[i];
                    sh[i].Evaluate(dirs, res);
                    // Dicht bij de vloer of onder een blad komt minder licht: goedkope contactschaduw
                    float near = Physics.Raycast(pos[i], Vector3.down, out var hit, 0.5f) ? Mathf.Lerp(0.6f, 1f, hit.distance / 0.5f) : 1f;
                    if (n[i].y > 0.5f) near = 1f;
                    float s = Physics.Raycast(v[i] + n[i] * 0.05f + toSun * 0.05f, toSun, 60f) && !leaf ? Mathf.Clamp01(occ[i][channel]) : 1f;
                    if (leaf && Roofed(pos[i])) s = Mathf.Clamp01(occ[i][channel]);
                    var c = res[0] * near;
                    col[i] = new Color(Mathf.Max(0, c.r), Mathf.Max(0, c.g), Mathf.Max(0, c.b), s);
                }
                if (leaf || r.sharedMaterial.name.EndsWith("leaves_core")) FillDark(v, col);
                mesh.colors = col;
                EditorUtility.SetDirty(mesh);
                r.sharedMaterial.SetFloat("_BakedVertex", 1f);
                EditorUtility.SetDirty(r.sharedMaterial);
            }
        }

        /// <summary>Punten midden in een struik krijgen geen licht: neem het gemiddelde van verlichte punten binnen 0,5 m.</summary>
        static void FillDark(Vector3[] v, Color[] col)
        {
            const float R = 0.5f, Dark = 0.03f;
            var grid = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < v.Length; i++)
            {
                if (col[i].maxColorComponent < Dark) continue;
                var c = Vector3Int.FloorToInt(v[i] / R);
                if (!grid.TryGetValue(c, out var l)) grid[c] = l = new List<int>();
                l.Add(i);
            }
            var old = (Color[])col.Clone();
            for (int i = 0; i < v.Length; i++)
            {
                if (old[i].maxColorComponent >= Dark) continue;
                var c = Vector3Int.FloorToInt(v[i] / R);
                var sum = Vector3.zero; int n = 0;
                for (int k = 0; k < 27; k++)
                    if (grid.TryGetValue(c + new Vector3Int(k % 3 - 1, k / 3 % 3 - 1, k / 9 - 1), out var l))
                        foreach (int j in l)
                            if ((v[j] - v[i]).sqrMagnitude < R * R) { sum += new Vector3(old[j].r, old[j].g, old[j].b); n++; }
                if (n > 0) col[i] = new Color(sum.x / n, sum.y / n, sum.z / n, old[i].a);
            }
        }

        // ------------------------------------------------------------ probes

        static bool Roofed(Vector3 p) => Physics.Raycast(p, Vector3.up, 6f);

        static Bounds PlayBounds(GameObject root, MapInfo info)
        {
            var cs = root.GetComponentsInChildren<Collider>();
            var b = new Bounds(root.transform.position, Vector3.one);
            foreach (var c in cs) b.Encapsulate(c.bounds);
            // Niet verder dan het speelveld plus een rand (de grond loopt vaak door)
            foreach (var m in root.GetComponentsInChildren<MapMarker>()) b.Encapsulate(m.transform.position);
            return b;
        }

        static LightProbeGroup PlaceProbes(GameObject root, Bounds b)
        {
            var pts = new List<Vector3>();
            void Add(Vector3 p) { if (!Physics.CheckSphere(p, 0.09f)) pts.Add(p); }
            for (float x = b.min.x + 0.5f; x < b.max.x; x += 1.25f)
                for (float z = b.min.z + 0.5f; z < b.max.z; z += 1.25f)
                {
                    var p = new Vector3(x, 0.25f, z);
                    if (Roofed(p)) { Add(p); Add(new Vector3(x, 1.2f, z)); Add(new Vector3(x, 2.6f, z)); }
                }
            // Kelder: de laagste markering geeft de vloerhoogte; alleen waar daar echt een vloer ligt
            float low = root.GetComponentsInChildren<MapMarker>().Select(m => m.transform.position.y).DefaultIfEmpty(0f).Min();
            if (low < -1f)
                for (float x = b.min.x + 0.5f; x < b.max.x; x += 1.25f)
                    for (float z = b.min.z + 0.5f; z < b.max.z; z += 1.25f)
                    {
                        var p = new Vector3(x, low + 0.25f, z);
                        if (Physics.Raycast(p + Vector3.up, Vector3.down, 1.6f) && Roofed(p)) { Add(p); Add(p + Vector3.up * 0.95f); Add(p + Vector3.up * 2.35f); }
                    }
            for (float x = b.min.x + 0.5f; x < b.max.x; x += 3.5f)
                for (float z = b.min.z + 0.5f; z < b.max.z; z += 3.5f)
                    if (!Roofed(new Vector3(x, 0.25f, z)))
                        foreach (var y in new[] { 0.25f, 1.5f, 4.5f, 9f }) Add(new Vector3(x, y, z));
            var g = new GameObject("Probes").AddComponent<LightProbeGroup>();
            g.probePositions = pts.ToArray();
            return g;
        }

        static List<ReflectionProbe> PlaceReflections(GameObject root, Bounds b)
        {
            var old = root.transform.Find("Weerspiegeling");
            if (old != null && PrefabUtility.IsAddedGameObjectOverride(old.gameObject)) Object.DestroyImmediate(old.gameObject);
            Transform parent = old != null ? old : new GameObject("Weerspiegeling").transform;
            parent.SetParent(root.transform, false);
            var list = new List<ReflectionProbe>(parent.GetComponentsInChildren<ReflectionProbe>(true));
            foreach (var p in list) p.mode = ReflectionProbeMode.Baked;
            if (list.Count > 0) return list;   // zelf verplaatst of toegevoegd: zo laten

            ReflectionProbe Make(string name, Vector3 pos, Bounds box, int importance, bool boxProj)
            {
                var p = new GameObject(name).AddComponent<ReflectionProbe>();
                p.transform.SetParent(parent, false);
                p.transform.position = pos;
                p.mode = ReflectionProbeMode.Baked;
                p.resolution = 128;
                p.hdr = true;
                p.boxProjection = boxProj;
                p.center = box.center - pos;
                p.size = box.size;
                p.importance = importance;
                p.blendDistance = 0.4f;
                p.nearClipPlane = 0.05f;
                p.farClipPlane = 120f;
                list.Add(p);
                return p;
            }
            var open = b.center; open.y = 2.5f;
            // Buiten: op een plek zonder dak
            for (int i = 0; i < 400 && Roofed(open); i++) open = new Vector3(b.min.x + 4f + (i * 7.3f) % (b.size.x - 8f), 2.5f, b.min.z + 4f + (i * 3.1f) % (b.size.z - 8f));
            Make("Buiten", open, new Bounds(b.center, b.size + Vector3.one * 40f), 0, false);
            var used = new List<Bounds>();
            foreach (var m in root.GetComponentsInChildren<MapMarker>())
            {
                if (m.Type != MapMarker.Kind.BotPoint) continue;
                var p = m.transform.position + Vector3.up * 1.5f;
                if (!Roofed(p) || used.Any(u => u.Contains(p))) continue;
                float D(Vector3 d) => Physics.Raycast(p + Vector3.up * 0.9f, d, out var h, 14f) ? h.distance : 14f;
                float e = D(Vector3.right), w = D(Vector3.left), n = D(Vector3.forward), s = D(Vector3.back);
                var box = new Bounds();
                box.SetMinMax(new Vector3(p.x - w, p.y - 1.5f, p.z - s), new Vector3(p.x + e, p.y + 1.5f, p.z + n));
                used.Add(box);
                Make("Ruimte " + used.Count, p, box, 1, true);
            }
            return list;
        }

        // ------------------------------------------------------------ lucht en beeld

        /// <summary>Foto-lucht als Sky/lucht.hdr of .exr er is, anders Unity's berekende lucht. Een map met een eigen lucht (Sky/lucht_[id].hdr) krijgt die.</summary>
        public static Material SkyMaterial(string id = "")
        {
            Directory.CreateDirectory(SkyDir);
            string name = id != "" && File.Exists(SkyDir + "/lucht_" + id + ".hdr") ? "/lucht_" + id : "/lucht";
            string path = SkyDir + name + ".mat";
            // Zonder mipmaps: anders loopt er een lichte streep door de lucht waar de foto rond is
            foreach (var ext in new[] { ".hdr", ".exr" })
                if (AssetImporter.GetAtPath(SkyDir + name + ext) is TextureImporter ti && ti.mipmapEnabled) { ti.mipmapEnabled = false; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyDir + name + ".hdr") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(SkyDir + name + ".exr");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(tex != null ? "Skybox/Panoramic" : "Skybox/Procedural");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            if (tex != null)
            {
                m.SetTexture("_MainTex", tex);
                m.SetFloat("_Exposure", 1f);
            }
            else
            {
                m.SetFloat("_SunSize", 0.03f);
                m.SetFloat("_AtmosphereThickness", 0.9f);
                m.SetColor("_SkyTint", new Color(0.52f, 0.52f, 0.5f));
                m.SetColor("_GroundColor", new Color(0.36f, 0.35f, 0.32f));
                m.SetFloat("_Exposure", 1.15f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureVolume(GameObject root)
        {
            if (root.GetComponentInChildren<Volume>(true) != null) return;
            string path = DataDir + "/beeld.asset";
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (prof == null)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(prof, path);
                T Add<T>() where T : VolumeComponent
                {
                    var c = prof.Add<T>(true);
                    c.name = typeof(T).Name;
                    AssetDatabase.AddObjectToAsset(c, prof);
                    return c;
                }
                var tone = Add<Tonemapping>(); tone.mode.Override(TonemappingMode.Neutral);
                var ca = Add<ColorAdjustments>(); ca.postExposure.Override(0.25f); ca.contrast.Override(10f); ca.saturation.Override(-4f);
                var wb = Add<WhiteBalance>(); wb.temperature.Override(6f);
                var bl = Add<Bloom>(); bl.intensity.Override(0.25f); bl.threshold.Override(1.1f); bl.scatter.Override(0.6f);
                var vg = Add<Vignette>(); vg.intensity.Override(0.18f); vg.smoothness.Override(0.5f);
                EditorUtility.SetDirty(prof);
            }
            var go = new GameObject("Beeldkwaliteit");
            go.transform.SetParent(root.transform, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.sharedProfile = prof;
        }

        // ------------------------------------------------------------ foto's van de map (controle)

        /// <summary>
        /// Opdrachtregel: maakt schermfoto's van een map met de spelcamera-instellingen.
        /// -mapfoto dagbesteding -uit C:\map   (zonder -nographics)
        /// </summary>
        public static void PhotosCli()
        {
            var a = System.Environment.GetCommandLineArgs();
            string Arg(string k, string d) { int i = System.Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }
            Photos(Arg("-mapfoto", "dagbesteding"), Arg("-uit", "Temp/fotos"));
        }

        static readonly (string name, Vector3 pos, Vector3 look)[] Shots =
        {
            // plattegrond-meters: x, hoogte, z
            ("gang", new Vector3(8f, 1.65f, 10.6f), new Vector3(24f, 1.3f, 10.3f)), ("zaal", new Vector3(8.8f, 1.7f, 6.9f), new Vector3(15f, 0.9f, 2f)),
            ("bar", new Vector3(36f, 1.7f, 11.5f), new Vector3(47f, 1f, 17f)), ("kantoor", new Vector3(38.6f, 1.7f, 7.4f), new Vector3(33f, 0.8f, 1f)),
            ("zuid", new Vector3(25f, 1.7f, 27f), new Vector3(4f, 1.6f, 20f)), ("parkeer", new Vector3(-0.6f, 1.6f, 33.2f), new Vector3(4f, 0.7f, 37f)),
            ("wc", new Vector3(31.6f, 1.65f, 18.4f), new Vector3(33.4f, 1f, 12f)), ("lounge", new Vector3(22.2f, 1.6f, 19.8f), new Vector3(19.4f, 0.8f, 14f)),
            ("erker", new Vector3(44f, 1.7f, 27f), new Vector3(37f, 1.5f, 20.5f)), ("lucht", new Vector3(62f, 26f, 48f), new Vector3(24f, 0f, 14f)),
        };

        static readonly (string name, Vector3 pos, Vector3 look)[] HospitalShots =
        {
            ("gang", new Vector3(18f, 1.65f, 18f), new Vector3(3f, 1.4f, 18f)), ("zaal", new Vector3(1f, 1.7f, 8f), new Vector3(14f, 0.8f, 2f)),
            ("balie", new Vector3(30f, 1.65f, 35.4f), new Vector3(28f, 1.1f, 28.5f)), ("kinderzaal", new Vector3(42f, 1.7f, 5f), new Vector3(56f, 0.7f, 3f)),
            ("ok", new Vector3(21f, 1.7f, 9f), new Vector3(24f, 1.2f, 3f)), ("kapel", new Vector3(43f, 1.7f, 34.5f), new Vector3(56f, 1.2f, 30f)),
            ("ketelhuis", new Vector3(23.4f, -1.65f, 29f), new Vector3(34f, -2f, 26f)), ("mortuarium", new Vector3(21f, -1.65f, 29f), new Vector3(12f, -2.2f, 34f)),
            ("binnentuin", new Vector3(23f, 1.7f, 22f), new Vector3(33f, 1.5f, 15f)), ("voorkant", new Vector3(20f, 1.8f, 45f), new Vector3(31f, 2.2f, 36f)),
        };

        public static void Photos(string id, string outDir)
        {
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var map = MapRegistry.Create(id);
            map.Build(true);
            var cam = new GameObject("cam").AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.03f;
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.farClipPlane = 220f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            var shots = id == "dagbesteding" ? Shots.Select(s => (s.name, new Vector3(s.pos.x - 25.8f, s.pos.y, 10.42f - s.pos.z), new Vector3(s.look.x - 25.8f, s.look.y, 10.42f - s.look.z)))
                : id == "ziekenhuis" ? HospitalShots.Select(s => (s.name, new Vector3(s.pos.x - 30f, s.pos.y, 18f - s.pos.z), new Vector3(s.look.x - 30f, s.look.y, 18f - s.look.z)))
                : new[] { ("overzicht", map.SpectatorStart, Vector3.zero), ("spawn", map.Spawns[0][0].pos + Vector3.up * 1.6f, Vector3.up), ("midden", new Vector3(5f, 1.7f, -9f), new Vector3(-6f, 1f, 4f)), ("hoek", new Vector3(-24f, 1.7f, 20f), new Vector3(6f, 1f, -4f)) };
            foreach (var (name, pos, look) in shots)
            {
                cam.transform.position = pos;
                cam.transform.LookAt(look);
                cam.Render(); cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, id + "_" + name + ".jpg"), tex.EncodeToJPG(90));
            }
            RenderTexture.active = null;
            Debug.Log("[Foto] " + outDir);
        }
    }
}
