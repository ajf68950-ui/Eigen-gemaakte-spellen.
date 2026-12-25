using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FF
{
    /// <summary>Houdt bij welke map er geladen is (client en host delen dezelfde).</summary>
    public static class World
    {
        public static MapBase Current { get; private set; }

        public static MapBase LoadMap(string id)
        {
            if (Current != null && Current.Id == id && Current.Root != null) return Current;
            Unload();
            Current = MapRegistry.Create(id);
            Current.Build(!App.Headless);
            Physics.SyncTransforms();
            if (!App.Headless) foreach (var cam in Camera.allCameras) GraphicsQuality.ApplyCamera(cam);
            return Current;
        }

        public static void Unload()
        {
            if (Current != null && Current.Root != null) Object.Destroy(Current.Root);
            Current = null;
            RenderSettings.skybox = null;
        }
    }

    /// <summary>
    /// Grafische kwaliteit Laag / Midden / Hoog. Doel: ongeveer America's Army
    /// Proving Grounds op low op een OptiPlex 3070 (Intel UHD 630) bij Laag.
    /// </summary>
    public static class GraphicsQuality
    {
        public static readonly string[] Names = { "Laag", "Midden", "Hoog" };

        public static void Apply()
        {
            int q = Settings.Quality;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Settings.HasFlag("geenlimiet") ? -1 : 144;   // -geenlimiet: beeldsnelheid meten
            QualitySettings.lodBias = new[] { 0.7f, 1f, 1.5f }[q];
#if UNITY_2022_2_OR_NEWER
            QualitySettings.globalTextureMipmapLimit = q == 0 ? 1 : 0;   // Laag: halve texturen
#else
            QualitySettings.masterTextureLimit = q == 0 ? 1 : 0;
#endif
            QualitySettings.anisotropicFiltering = q == 2 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                try
                {
                    urp.renderScale = new[] { 0.8f, 1f, 1f }[q];
                    urp.msaaSampleCount = new[] { 1, 1, 2 }[q];
                    // Via reflectie: deze namen verschillen per URP-versie (geen compileerfout als ze ontbreken).
                    SetProp(urp, "shadowDistance", new[] { 25f, 40f, 70f }[q]);
                    SetProp(urp, "shadowCascadeCount", new[] { 1, 2, 4 }[q]);
                    urp.maxAdditionalLightsCount = new[] { 2, 4, 8 }[q];   // lampen zitten in de lightmap; dit is voor mondingsvuur
                    urp.supportsHDR = q > 0;
                    urp.supportsCameraDepthTexture = q == 2;
                    urp.supportsCameraOpaqueTexture = false;
                    // Laag: zonschaduw van het gebouw uit de lightmap, alleen spelers geven echte schaduw
                    QualitySettings.shadowmaskMode = q == 2 ? ShadowmaskMode.DistanceShadowmask : ShadowmaskMode.Shadowmask;
                    SetFeature(urp, "ScreenSpaceAmbientOcclusion", q == 2);
                }
                catch (System.Exception e) { Debug.LogWarning("[Beeld] URP-instelling niet gelukt: " + e.Message); }
            }
            Screen.fullScreenMode = Settings.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        /// <summary>Zet een renderer-onderdeel (zoals SSAO, zwaar op een UHD 630) aan of uit.</summary>
        static void SetFeature(UniversalRenderPipelineAsset urp, string name, bool on)
        {
            foreach (var data in urp.rendererDataList)
            {
                if (data == null) continue;
                foreach (var f in data.rendererFeatures)
                    if (f != null && (f.name == name || f.GetType().Name == name)) f.SetActive(on);
            }
        }

        static void SetProp(object target, string name, object value)
        {
            var p = target.GetType().GetProperty(name);
            if (p != null && p.CanWrite) p.SetValue(target, value);
            else Debug.Log("[Beeld] URP heeft geen instelbare " + name + ".");
        }

        /// <summary>Per camera: anti-aliasing, nabewerking, kijkafstand van kleine spulletjes.</summary>
        public static void ApplyCamera(Camera cam)
        {
            if (cam == null) return;
            int q = Settings.Quality;
            var dist = new float[32];
            dist[MapKit.LayerTier1] = new[] { 30f, 45f, 80f }[q];
            dist[MapKit.LayerTier2] = new[] { 14f, 22f, 40f }[q];
            cam.layerCullDistances = dist;
            // (layerCullSpherical werkt alleen in de ingebouwde renderer, niet in URP: weggelaten.)
            cam.farClipPlane = 220f;
            if (RenderSettings.skybox != null) cam.clearFlags = CameraClearFlags.Skybox;
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.profile != null && v.profile.TryGet<Bloom>(out var bloom)) bloom.active = q > 0;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.antialiasing = q == 0 ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
                data.renderPostProcessing = true;   // kleurcorrectie (goedkoop); gloed staat uit op Laag
                data.renderShadows = true;
            }
        }
    }
}
