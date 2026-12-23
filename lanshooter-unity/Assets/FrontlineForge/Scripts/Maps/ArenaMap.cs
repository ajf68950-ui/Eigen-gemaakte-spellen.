using UnityEngine;
using UnityEngine.Rendering;

namespace FF
{
    /// <summary>Kleine testarena (zoals de "arena" in de Godot-versie): open veld met dekking.</summary>
    public class ArenaMap : MapBase
    {
        public override string Id => "arena";
        public override string DisplayName => "Testarena";
        public override string Description => "Ommuurd opslagterrein met containers, kratten en betonblokken. Klein en snel.";

        protected override void BuildInto(MapKit k, Transform root, bool visuals)
        {
            var I = Matrix4x4.identity;
            k.Box(I, new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60), "concrete", 0, 0, true);
            // Rijstrook van asfalt in het midden, met lijnen
            for (int i = -10; i < 10; i++)
            {
                k.Box(I, new Vector3(i * 3f + 1.5f, 0.004f, 0), new Vector3(3f, 0.012f, 7f), "asphalt", 0);
                if (i % 2 == 0) k.Box(I, new Vector3(i * 3f + 1.5f, 0.011f, 2.6f), new Vector3(1.6f, 0.004f, 0.12f), "line_white", 1);
                if (i % 2 == 0) k.Box(I, new Vector3(i * 3f + 1.5f, 0.011f, -2.6f), new Vector3(1.6f, 0.004f, 0.12f), "line_white", 1);
            }
            // Randmuren
            foreach (var s in new[] { -1, 1 })
            {
                k.Box(I, new Vector3(s * 30.25f, 1.5f, 0), new Vector3(0.5f, 3, 61), "brick", 0, 0, true);
                k.Box(I, new Vector3(0, 1.5f, s * 30.25f), new Vector3(61, 3, 0.5f), "brick", 0, 0, true);
                // Betonnen afdekband, plint en steunberen
                k.Box(I, new Vector3(s * 30.25f, 3.05f, 0), new Vector3(0.66f, 0.12f, 61.2f), "concrete", 0, 0.02f);
                k.Box(I, new Vector3(0, 3.05f, s * 30.25f), new Vector3(61.2f, 0.12f, 0.66f), "concrete", 0, 0.02f);
                k.Box(I, new Vector3(s * 29.97f, 0.16f, 0), new Vector3(0.08f, 0.32f, 60f), "concrete", 0);
                k.Box(I, new Vector3(0, 0.16f, s * 29.97f), new Vector3(60f, 0.32f, 0.08f), "concrete", 0);
                for (int i = -5; i <= 5; i++)
                {
                    k.Box(I, new Vector3(s * 29.9f, 1.5f, i * 6f), new Vector3(0.25f, 3f, 0.5f), "brick", 0);
                    k.Box(I, new Vector3(i * 6f, 1.5f, s * 29.9f), new Vector3(0.5f, 3f, 0.25f), "brick", 0);
                }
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

            // Aankleding, ook gespiegeld. Naast de looproutes van de bots (rooster van 10 m).
            foreach (var s in new[] { -1, 1 })
            {
                float r = s > 0 ? 0f : 180f;
                Matrix4x4 At(float x, float z, float yaw = 0f) => MapKit.TRS(new Vector3(x * s, 0, z * s), yaw + r);
                Props.SeaContainer(k, At(27.2f, 12f, 90), "container_blue");
                Props.SeaContainer(k, At(27.2f, 5.2f, 90), "container_red");
                Props.SeaContainer(k, At(-26.5f, 15f, 90), "container_green");
                Props.SeaContainer(k, At(5f, 15f, 0), s > 0 ? "container_red" : "container_blue");
                Props.Van(k, At(-15f, 26.6f, 90));
                Props.Barrier(k, At(-5f, 5.2f, 8), 2f);
                Props.Barrier(k, At(-7.1f, 5.4f, -4), 2f);
                Props.Barrier(k, At(15f, 8.5f, 90), 2f);
                Props.Barrier(k, At(15f, 6.4f, 86), 2f);
                for (int i = 0; i < 4; i++) Props.Pallet(k, At(23.4f, 23.5f, i * 3f) * MapKit.Move(new Vector3(0, i * 0.145f, 0)));
                Props.Pallet(k, At(24.9f, 24.6f, 40f));
                Props.Keg(k, At(26.2f, 22.0f)); Props.Keg(k, At(26.7f, 22.1f));
                Props.BoxCarton(k, At(24.2f, 21.3f, 15f), new Vector3(0.6f, 0.5f, 0.5f));
                Props.LampPost(k, At(28.8f, 28.8f, 225)); Props.LampPost(k, At(-28.8f, 28.8f, 135));
                Props.LampPost(k, At(28.8f, 0.8f, 270));
                // Bomen buiten de muur
                for (int i = 0; i < 6; i++) Props.Tree(k, At(-27f + i * 10.7f, 34f + (i % 2) * 2.5f, i * 50f), 6.5f + (i % 3) * 0.8f);
                for (int i = 0; i < 4; i++) Props.Tree(k, At(34.5f + (i % 2) * 2f, -20f + i * 12f, i * 70f), 7f - (i % 2));
                k.Box(I, new Vector3(0, -0.55f, s * 45f), new Vector3(120f, 1f, 30f), "grass", 0);
                k.Box(I, new Vector3(s * 45f, -0.55f, 0), new Vector3(30f, 1f, 60f), "grass", 0);
            }
            if (visuals)
                for (int i = 0; i < 160; i++)   // onkruid langs de muren
                {
                    float a = k.Rand(-29f, 29f), b = 29.75f - k.Rand(0f, 0.35f);
                    var pos = i % 4 == 0 ? new Vector3(a, 0, b) : i % 4 == 1 ? new Vector3(a, 0, -b) : i % 4 == 2 ? new Vector3(b, 0, a) : new Vector3(-b, 0, a);
                    Props.GrassTuft(k, MapKit.TRS(pos, k.Rand(0f, 360f)), k.Rand(0.5f, 0.9f));
                }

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
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.55f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.38f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.66f, 0.70f, 0.75f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 220f;
        }
    }
}
