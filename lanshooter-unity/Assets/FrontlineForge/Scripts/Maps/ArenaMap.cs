using UnityEngine;
using UnityEngine.Rendering;

namespace FF
{
    /// <summary>Kleine testarena (zoals de "arena" in de Godot-versie): open veld met dekking.</summary>
    public class ArenaMap : MapBase
    {
        public override string Id => "arena";
        public override string DisplayName => "Testarena";
        public override string Description => "Kleine buitenarena met kratten en muurtjes. Handig om te testen.";

        protected override void BuildInto(MapKit k, Transform root, bool visuals)
        {
            var I = Matrix4x4.identity;
            k.Box(I, new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60), "pavement", 0, 0, true);
            // Randmuren
            foreach (var s in new[] { -1, 1 })
            {
                k.Box(I, new Vector3(s * 30.25f, 1.5f, 0), new Vector3(0.5f, 3, 61), "brick", 0, 0, true);
                k.Box(I, new Vector3(0, 1.5f, s * 30.25f), new Vector3(61, 3, 0.5f), "brick", 0, 0, true);
            }
            // Dekking, gespiegeld zodat het eerlijk is
            var rnd = new System.Random(3);
            for (int i = 0; i < 10; i++)
            {
                float x = (float)rnd.NextDouble() * 40f - 20f, z = (float)rnd.NextDouble() * 18f + 2f;
                foreach (var s in new[] { -1, 1 })
                    Props.Crate(k, MapKit.TRS(new Vector3(x * s, 0, z * s), (float)rnd.NextDouble() * 90f), new Vector3(1.2f, 1.2f, 1.2f));
            }
            k.Box(I, new Vector3(0, 0.6f, 0), new Vector3(8, 1.2f, 0.4f), "plaster_warm", 0, 0, true);
            k.Box(I, new Vector3(-12, 1f, 0), new Vector3(0.4f, 2f, 6f), "brick", 0, 0, true);
            k.Box(I, new Vector3(12, 1f, 0), new Vector3(0.4f, 2f, 6f), "brick", 0, 0, true);

            for (int i = 0; i < 12; i++)
            {
                float x = -5f + (i % 4) * 3.3f, z = 25f + (i / 4) * 1.5f;
                Spawns[0].Add((MapKit.ToUnity(new Vector3(x, 0.05f, -z)), 180f));
                Spawns[1].Add((MapKit.ToUnity(new Vector3(x, 0.05f, z)), 0f));
            }
            for (int x = -20; x <= 20; x += 10)
                for (int z = -20; z <= 20; z += 10)
                    BotPoints.Add(new Vector3(x, 0, z));
            SpectatorStart = new Vector3(0, 12, -32);
        }

        protected override void SetupLighting(Transform root)
        {
            var sun = new GameObject("Zon").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.92f, 0.8f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.55f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.38f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.15f);
            RenderSettings.fog = false;
        }
    }
}
