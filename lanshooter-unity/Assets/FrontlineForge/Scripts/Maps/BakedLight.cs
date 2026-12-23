using UnityEngine;

namespace FF
{
    /// <summary>
    /// Gebakken licht van een map (lightmaps, light probes, zon-schaduw). Unity koppelt dat
    /// normaal aan een scene; onze maps zijn prefabs, dus we bewaren de koppeling hier en
    /// zetten hem terug bij het laden. Gemaakt door "Frontline Forge > Maps > Licht bakken".
    /// </summary>
    [DisallowMultipleComponent]
    public class BakedLight : MonoBehaviour
    {
        public Texture2D[] Color = new Texture2D[0];
        public Texture2D[] ShadowMask = new Texture2D[0];
        public LightProbes Probes;
        [HideInInspector] public Renderer[] Renderers = new Renderer[0];
        [HideInInspector] public int[] Index = new int[0];
        [HideInInspector] public Vector4[] ScaleOffset = new Vector4[0];
        public Light Sun;
        public int SunMaskChannel = -1, SunProbeIndex = -1;
        [Tooltip("Lampen die al in de lightmap zitten: uit tijdens het spelen (scheelt veel op oude pc's).")]
        public Light[] BakedLamps = new Light[0];

        public bool Valid => Color.Length > 0 && Color[0] != null;

        /// <summary>Zet het gebakken licht aan. Aanroepen direct na het neerzetten van de map.</summary>
        public void Apply()
        {
            if (!Valid) return;
            var maps = new LightmapData[Color.Length];
            for (int i = 0; i < maps.Length; i++)
                maps[i] = new LightmapData { lightmapColor = Color[i], shadowMask = i < ShadowMask.Length ? ShadowMask[i] : null };
            LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
            LightmapSettings.lightmaps = maps;
            for (int i = 0; i < Renderers.Length; i++)
            {
                if (Renderers[i] == null) continue;   // door Aljan weggehaald: prima
                Renderers[i].lightmapIndex = Index[i];
                Renderers[i].lightmapScaleOffset = ScaleOffset[i];
            }
            if (Probes != null) LightmapSettings.lightProbes = Probes;
            if (Sun != null)
                Sun.bakingOutput = new LightBakingOutput
                {
                    isBaked = true,
                    lightmapBakeType = LightmapBakeType.Mixed,
                    mixedLightingMode = MixedLightingMode.Shadowmask,
                    occlusionMaskChannel = SunMaskChannel,
                    probeOcclusionLightIndex = SunProbeIndex,
                };
            foreach (var l in BakedLamps) if (l != null) l.enabled = false;
        }

        void OnDestroy()
        {
            // Andere map of terug naar het menu: niet met het oude licht doorgaan
            if (!Valid || LightmapSettings.lightmaps.Length == 0 || LightmapSettings.lightmaps[0].lightmapColor != Color[0]) return;
            LightmapSettings.lightmaps = new LightmapData[0];
            LightmapSettings.lightProbes = null;
        }
    }
}
