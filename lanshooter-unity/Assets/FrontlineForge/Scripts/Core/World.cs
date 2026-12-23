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
            return Current;
        }

        public static void Unload()
        {
            if (Current != null && Current.Root != null) Object.Destroy(Current.Root);
            Current = null;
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
            Application.targetFrameRate = 144;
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
                    urp.maxAdditionalLightsCount = new[] { 4, 6, 8 }[q];
                    urp.supportsHDR = q > 0;
                }
                catch (System.Exception e) { Debug.LogWarning("[Beeld] URP-instelling niet gelukt: " + e.Message); }
            }
            Screen.fullScreenMode = Settings.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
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
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.antialiasing = q == 0 ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
                data.renderPostProcessing = q == 2;
                data.renderShadows = true;
            }
        }
    }
}
