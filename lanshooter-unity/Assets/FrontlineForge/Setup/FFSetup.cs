using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FF.Setup
{
    /// <summary>
    /// Eenmalige projectinrichting, los van de spelcode (eigen assembly), zodat
    /// dit ook werkt als Netcode nog niet geïnstalleerd is en de spelcode dus
    /// nog niet compileert.
    ///
    /// 1. Bij openen: ontbrekende packages (Netcode for GameObjects, Input System)
    ///    automatisch toevoegen.
    /// 2. Menu "Frontline Forge > Project opzetten": texturen goedzetten,
    ///    sjabloon-materialen, lege startscene, build-instellingen, invoer.
    /// </summary>
    [InitializeOnLoad]
    public static class FFSetup
    {
        static readonly string[] RequiredPackages =
        {
            "com.unity.netcode.gameobjects",
            "com.unity.inputsystem",
            "com.unity.render-pipelines.universal",
            "com.unity.ugui",
        };

        const string Root = "Assets/FrontlineForge";
        const string MatDir = Root + "/Resources/FFMaterials";
        const string TexDir = Root + "/Resources/FFTextures";
        public const string ScenePath = Root + "/Scenes/Main.unity";

        static ListRequest _list;
        static AddAndRemoveRequest _add;

        static FFSetup()
        {
            if (SessionState.GetBool("ff.checkedPackages", false)) return;
            SessionState.SetBool("ff.checkedPackages", true);
            _list = Client.List(true, false);
            EditorApplication.update += WaitList;
        }

        static void WaitList()
        {
            if (_list == null || !_list.IsCompleted) return;
            EditorApplication.update -= WaitList;
            if (_list.Status != StatusCode.Success) { Debug.LogWarning("[Frontline Forge] Packages lezen mislukt: " + _list.Error?.message); return; }
            var have = _list.Result.Select(p => p.name).ToHashSet();
            var missing = RequiredPackages.Where(p => !have.Contains(p)).ToArray();
            if (missing.Length == 0)
            {
                if (!File.Exists(ScenePath))
                    Debug.Log("[Frontline Forge] Packages zijn er. Kies nu in het menu: Frontline Forge > Project opzetten.");
                return;
            }
            Debug.Log("[Frontline Forge] Packages toevoegen: " + string.Join(", ", missing));
            _add = Client.AddAndRemove(missing, null);
            EditorApplication.update += WaitAdd;
        }

        static void WaitAdd()
        {
            if (_add == null || !_add.IsCompleted) return;
            EditorApplication.update -= WaitAdd;
            if (_add.Status == StatusCode.Success)
                Debug.Log("[Frontline Forge] Packages toegevoegd. Unity vraagt misschien om te herstarten (nieuwe invoer). Daarna: Frontline Forge > Project opzetten.");
            else
                Debug.LogError("[Frontline Forge] Packages toevoegen mislukt: " + _add.Error?.message +
                               "\nVoeg ze handmatig toe via Window > Package Manager: " + string.Join(", ", RequiredPackages));
        }

        [MenuItem("Frontline Forge/Project opzetten", priority = 1)]
        public static void SetupProject()
        {
            ImportTextures();
            CreateTemplateMaterials();
            CreateScene();
            ConfigurePlayer();
            ConfigureGraphics();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Frontline Forge",
                "Project is klaar.\n\nDruk op Play om te spelen in de editor,\nof bouw via Frontline Forge > Bouw Windows-spel / Bouw Linux-server.", "Top");
        }

        /// <summary>Opdrachtregel: texturen, materialen en beeldinstellingen bijwerken (zonder vensters).</summary>
        public static void UpdateGraphicsCli()
        {
            ImportTextures();
            CreateTemplateMaterials();
            ConfigureGraphics();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Gebakken licht in de build houden (maps zijn prefabs, dus Unity ziet zelf niet dat het
        /// nodig is) en de renderer lichter maken voor pc's zonder videokaart.
        /// </summary>
        static void ConfigureGraphics()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (gs != null)
            {
                var so = new SerializedObject(gs);
                void I(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; else Debug.LogWarning("[Frontline Forge] Instelling ontbreekt: " + n); }
                void B(string n, bool v) { var p = so.FindProperty(n); if (p == null) return; if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v; else p.intValue = v ? 1 : 0; }
                I("m_LightmapStripping", 1);
                B("m_LightmapKeepPlain", true); B("m_LightmapKeepShadowMask", true);
                B("m_LightmapKeepDirCombined", false); B("m_LightmapKeepDynamicPlain", false);
                B("m_LightmapKeepDynamicDirCombined", false); B("m_LightmapKeepSubtractive", false);
                I("m_FogStripping", 1);
                B("m_FogKeepLinear", true); B("m_FogKeepExp", false); B("m_FogKeepExp2", false);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            // Gewone Forward: snelst met weinig losse lampen (de rest is gebakken)
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" }))
            {
                var data = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                var so = new SerializedObject(data);
                var mode = so.FindProperty("m_RenderingMode");
                if (mode != null) { mode.intValue = 0; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(data); }
            }
        }

        // ------------------------------------------------------------ texturen

        static void ImportTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                string file = Path.GetFileNameWithoutExtension(path);
                bool normal = file.EndsWith("_n"), mask = file.EndsWith("_m"), card = file.EndsWith("card");
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = !normal && !mask;
                imp.alphaIsTransparency = card;
                imp.mipMapsPreserveCoverage = card;
                imp.alphaTestReferenceValue = 0.4f;
                imp.wrapMode = (file.StartsWith("art") || card) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.anisoLevel = 4;
                imp.maxTextureSize = 1024;
                imp.textureCompression = TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------ materialen

        static void CreateTemplateMaterials()
        {
            Directory.CreateDirectory(MatDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null || unlit == null)
            {
                Debug.LogError("[Frontline Forge] URP-shaders niet gevonden. Maak het project met het 'Universal 3D'-sjabloon.");
                return;
            }
            var anyNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/brick_n.jpg");
            var anyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/brick.jpg");

            var m = Mat("_lit", lit);
            m.SetTexture("_BaseMap", anyTex);

            m = Mat("_lit_normal", lit);
            m.SetTexture("_BaseMap", anyTex);
            m.SetTexture("_BumpMap", anyNormal);
            m.EnableKeyword("_NORMALMAP");

            m = Mat("_lit_mask", lit);
            m.SetTexture("_BaseMap", anyTex);
            m.SetTexture("_BumpMap", anyNormal);
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");

            m = Mat("_cutout", lit);
            m.SetFloat("_AlphaClip", 1);
            m.SetFloat("_Cutoff", 0.4f);
            m.SetFloat("_Cull", 0);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;

            m = Mat("_lit_emissive", lit);
            m.SetColor("_EmissionColor", Color.white);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

            m = Mat("_glass", lit);
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.7f, 0.85f, 0.95f, 0.25f));
            m.SetFloat("_Smoothness", 0.95f);

            m = Mat("_unlit", unlit);
            m.SetColor("_BaseColor", Color.white);

            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name, Shader shader)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------ scene en instellingen

        static void CreateScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!File.Exists(ScenePath))
            {
                // Lege scene: het spel bouwt zichzelf in code (App.Boot).
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            EditorSceneManager.OpenScene(ScenePath);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Frontline Forge";
            PlayerSettings.companyName = "LanParty";
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Server, ScriptingImplementation.Mono2x);
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Invoer: nieuw Input System (en oud, voor de zekerheid) aan.
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (ps != null)
            {
                var so = new SerializedObject(ps);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue == 0)
                {
                    prop.intValue = 2;
                    so.ApplyModifiedProperties();
                    Debug.Log("[Frontline Forge] Invoer gezet op 'Both'. Herstart Unity als daarom gevraagd wordt.");
                }
            }
        }
    }
}
