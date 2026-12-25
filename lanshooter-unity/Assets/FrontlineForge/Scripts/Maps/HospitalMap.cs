using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FF
{
    /// <summary>
    /// Map "Verlaten ziekenhuis": begane grond (60 x 36 m) rond een binnentuin, met een kelder eronder.
    /// West en oost zijn elkaars spiegelbeeld qua muren en deuren, zodat het eerlijk is voor beide teams.
    /// Coördinaten in de lijsten zijn plattegrond-meters: x vanaf west, z vanaf noord. De kelder ligt op -3,3 m.
    /// </summary>
    public class HospitalMap : MapBase
    {
        public override string Id => "ziekenhuis";
        public override string DisplayName => "Verlaten ziekenhuis";
        public override string Description => "Vervallen ziekenhuis met zalen, operatiekamers, een kapel en een donkere kelder. Veel hoeken om je te verstoppen of iemand te vinden. Team 1 start west, Team 2 oost.";

        const float OX = 30f, OZ = 18f;
        const float H = 3.2f, PARAPET = 3.9f, DOOR_H = 2.15f, SILL = 0.95f, WIN_TOP = 2.55f;
        const float CELLAR = -3.3f, SLAB = 0.3f;

        // ------------------------------------------------------------ plattegrond

        /// <summary>Opening in een muur: midden, breedte, soort.
        /// d = deur, x = deur eruit, o = open doorgang, s = doorgeefluik, w = raam met scherven, g = heel raam, b = dichtgetimmerd raam.</summary>
        struct Gap { public float Mid, Width; public char Kind; }
        static Gap G(char kind, float mid, float width = 0f) =>
            new Gap { Kind = kind, Mid = mid, Width = width > 0 ? width : kind == 'd' || kind == 'x' ? 1.2f : 1.8f };

        struct Wall
        {
            public bool Hor; public float C, A, B, Thick; public Gap[] Gaps;
        }
        static Wall Hz(float z, float x0, float x1, float thick, params Gap[] g) => new Wall { Hor = true, C = z, A = x0, B = x1, Thick = thick, Gaps = g };
        static Wall Vt(float x, float z0, float z1, float thick, params Gap[] g) => new Wall { Hor = false, C = x, A = z0, B = z1, Thick = thick, Gaps = g };

        const float E = 0.36f, I = 0.2f;     // dikte buitenmuur en binnenmuur

        static readonly Wall[] Ground =
        {
            // buitengevels
            Hz(0, 0, 60, E, G('w', 2.8f), G('g', 6.2f), G('w', 9.6f), G('b', 13f), G('w', 16.4f), G('b', 21.6f), G('w', 25.4f), G('o', 30f, 1.6f),
                G('w', 34.6f), G('b', 38.4f), G('w', 43.6f), G('b', 47f), G('w', 50.4f), G('g', 53.8f), G('w', 57.2f)),
            Hz(36, 0, 60, E, G('w', 3f), G('b', 6.4f), G('x', 9.8f, 1.4f), G('g', 13.2f), G('w', 16.4f), G('w', 21.4f), G('g', 25f), G('o', 30f, 2.8f),
                G('g', 35f), G('w', 38.6f), G('w', 43.6f), G('g', 46.8f), G('x', 50.2f, 1.4f), G('b', 53.6f), G('w', 57f)),
            Vt(0, 0, 36, E, G('w', 2.6f), G('g', 6.2f), G('w', 12.7f), G('o', 18f, 1.8f), G('b', 22f, 1.2f), G('w', 25.4f, 1.2f), G('w', 30.4f), G('w', 33.6f)),
            Vt(60, 0, 36, E, G('w', 2.6f), G('g', 6.2f), G('w', 12.7f), G('o', 18f, 1.8f), G('b', 22f, 1.2f), G('w', 25.4f, 1.2f), G('w', 30.4f), G('w', 33.6f)),
            // binnentuin
            Hz(13, 22, 38, E, G('w', 24.6f), G('g', 27.2f), G('x', 30f, 1.8f), G('w', 32.8f), G('g', 35.4f)),
            Hz(23, 22, 38, E, G('g', 24.6f), G('w', 27.2f), G('x', 30f, 1.8f), G('g', 32.8f), G('w', 35.4f)),
            Vt(22, 13, 23, E, G('w', 15.2f), G('g', 18f), G('w', 20.8f)),
            Vt(38, 13, 23, E, G('w', 15.2f), G('g', 18f), G('w', 20.8f)),
            // binnenmuren, west en oost gespiegeld
            Hz(9, 0, 19, I, G('d', 9.3f, 1.8f)), Hz(9, 41, 60, I, G('d', 50.7f, 1.8f)),
            Hz(10, 19, 41, I, G('d', 23.5f, 1.7f), G('d', 30f), G('d', 36.5f, 1.7f)),
            Hz(16.5f, 0, 19, I, G('d', 4f), G('o', 9.3f, 2.0f), G('x', 15f)), Hz(16.5f, 41, 60, I, G('x', 45f), G('o', 50.7f, 2.0f), G('d', 56f)),
            Hz(19.5f, 0, 19, I, G('d', 3.5f), G('o', 8.2f, 1.7f), G('d', 14.2f)), Hz(19.5f, 41, 60, I, G('d', 45.8f), G('o', 51.8f, 1.7f), G('d', 56.5f)),
            Hz(26, 19, 41, I, G('o', 23.4f, 2.6f), G('o', 30f, 3.2f), G('o', 36.6f, 2.6f)),
            Hz(28, 0, 19, I, G('x', 3.5f), G('s', 13f, 2.6f), G('d', 17.2f)), Hz(28, 41, 60, I, G('d', 42.8f), G('x', 56.5f)),
            Vt(19, 0, 36, I, G('d', 4.6f, 1.7f), G('d', 11.6f), G('o', 18f, 2.4f), G('x', 21.4f), G('d', 31f, 1.8f)),
            Vt(41, 0, 36, I, G('d', 4.6f, 1.7f), G('x', 11.6f), G('o', 18f, 2.4f), G('d', 21.4f), G('d', 31f, 1.8f)),
            Vt(8, 9, 16.5f, I, G('d', 12.4f)), Vt(52, 9, 16.5f, I, G('x', 12.4f)),
            Vt(10.6f, 9, 16.5f, I, G('x', 14.2f)), Vt(49.4f, 9, 16.5f, I, G('d', 14.2f)),
            Vt(28, 0, 10, I, G('d', 7f)), Vt(32, 0, 10, I, G('d', 3.2f)),
            Vt(7, 19.5f, 28, I), Vt(9.4f, 19.5f, 28, I), Vt(50.6f, 19.5f, 28, I), Vt(53, 19.5f, 28, I),
        };

        static readonly Wall[] Cellar =
        {
            Hz(19, 12, 22, I), Hz(19, 38, 48, I),
            Hz(21.2f, 7, 9.4f, I), Hz(21.2f, 50.6f, 53, I),
            Hz(23.2f, 22, 38, I),
            Hz(25.6f, 9.4f, 22, I, G('d', 17f)), Hz(25.6f, 38, 50.6f, I, G('d', 43f)),
            Hz(28, 7, 22, I, G('d', 13f, 1.6f), G('x', 19.6f)), Hz(28, 38, 53, I, G('x', 40.4f), G('d', 47f, 1.6f)),
            Hz(35.5f, 9.4f, 50.6f, I),
            Vt(7, 21.2f, 28, I), Vt(53, 21.2f, 28, I),
            Vt(9.4f, 21.2f, 35.5f, I, G('o', 27.24f, 1.3f)), Vt(50.6f, 21.2f, 35.5f, I, G('o', 27.24f, 1.3f)),
            Vt(12, 19, 25.6f, I), Vt(48, 19, 25.6f, I),
            Vt(22, 19, 35.5f, I, G('o', 26.8f, 1.7f), G('d', 32.4f)), Vt(38, 19, 35.5f, I, G('o', 26.8f, 1.7f), G('d', 32.4f)),
        };

        /// <summary>Ruimte: vloer, onderkant en bovenkant van de muren. Hole = gat in het dak (x0, z0, x1, z1).</summary>
        class Room
        {
            public float X0, Z0, X1, Z1; public string Floor, Low, High; public float Split; public float[] Hole; public bool Under;
            public bool Has(float x, float z) => x > X0 && x < X1 && z > Z0 && z < Z1;
        }
        static Room R(float x0, float z0, float x1, float z1, string floor, string low, string high, float split = 1.2f, float[] hole = null) =>
            new Room { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Floor = floor, Low = low, High = high, Split = split, Hole = hole };
        static Room K(float x0, float z0, float x1, float z1, string wall, string low = null) =>
            new Room { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Floor = "zh_beton", Low = low ?? wall, High = wall, Split = low != null ? 1.6f : 0f, Under = true };

        static readonly Room[] Rooms =
        {
            R(0, 0, 19, 9, "zh_lino", "zh_lambris", "zh_wand", 1.2f, new[] { 11.6f, 5.2f, 15.4f, 8.2f }),       // zaal A
            R(41, 0, 60, 9, "zh_lino", "zh_lambris_geel", "zh_wand_blauw"),                                      // zaal B (kinderen)
            R(0, 9, 8, 16.5f, "zh_lino", "zh_lambris", "zh_wand"),                                               // onderzoekkamer
            R(52, 9, 60, 16.5f, "zh_lino", "zh_kaal", "zh_kaal", 0f),                                            // isoleerkamer
            R(8, 9, 10.6f, 16.5f, "zh_vloer", "zh_lambris", "zh_wand"), R(49.4f, 9, 52, 16.5f, "zh_vloer", "zh_lambris", "zh_wand"),
            R(10.6f, 9, 19, 16.5f, "zh_lino", "zh_lambris", "zh_wand"),                                          // röntgen
            R(41, 9, 49.4f, 16.5f, "zh_tegelvloer", "zh_tegel", "zh_wand", 1.6f),                                // laboratorium
            R(19, 0, 28, 10, "zh_tegelvloer", "zh_tegel", "zh_tegel", 0f), R(32, 0, 41, 10, "zh_tegelvloer", "zh_tegel", "zh_tegel", 0f, new[] { 37f, 0.4f, 40.6f, 3.4f }), // OK 1 en 2
            R(28, 0, 32, 10, "zh_tegelvloer", "zh_tegel", "zh_wand", 1.6f),                                      // wasruimte tussen de OK's
            R(0, 16.5f, 19, 19.5f, "zh_vloer", "zh_lambris", "zh_wand"), R(41, 16.5f, 60, 19.5f, "zh_vloer", "zh_lambris", "zh_wand"),
            R(19, 10, 41, 13, "zh_vloer", "zh_lambris", "zh_wand", 1.2f, new[] { 32.2f, 10.4f, 34.6f, 12.6f }), R(19, 23, 41, 26, "zh_vloer", "zh_lambris", "zh_wand"),
            R(19, 13, 22, 23, "zh_vloer", "zh_lambris", "zh_wand"), R(38, 13, 41, 23, "zh_vloer", "zh_lambris", "zh_wand"),
            R(0, 19.5f, 7, 28, "zh_tegelvloer", "zh_tegel", "zh_schimmel", 2.0f),                                // toiletten en douches
            R(53, 19.5f, 60, 28, "zh_lino", "zh_wand", "zh_wand", 0f),                                           // kantoor
            R(7, 19.5f, 9.4f, 28, "", "zh_lambris", "zh_schimmel"), R(50.6f, 19.5f, 53, 28, "", "zh_lambris", "zh_schimmel"),   // trappenhuizen
            R(9.4f, 19.5f, 19, 28, "zh_tegelvloer", "zh_tegel", "zh_schimmel", 1.6f),                            // keuken
            R(41, 19.5f, 50.6f, 28, "zh_lino", "zh_wand", "zh_kaal", 1.2f),                                      // archief
            R(0, 28, 19, 36, "zh_vloer", "zh_lambris_geel", "zh_kaal", 1.2f, new[] { 1.2f, 32f, 4.4f, 35f }),    // kantine
            R(41, 28, 60, 36, "planks", "zh_wand", "zh_wand", 0f, new[] { 52f, 30f, 55.4f, 33.4f }),             // kapel
            R(19, 26, 41, 36, "zh_vloer", "zh_lambris", "zh_wand"),                                              // hal
        };

        static readonly Room[] Below =
        {
            K(7, 21.2f, 9.4f, 28, "zh_schimmel"), K(50.6f, 21.2f, 53, 28, "zh_schimmel"),
            K(9.4f, 25.6f, 22, 28, "zh_schimmel"), K(38, 25.6f, 50.6f, 28, "zh_schimmel"),
            K(9.4f, 28, 22, 35.5f, "zh_schimmel", "zh_tegel"),   // mortuarium
            K(38, 28, 50.6f, 35.5f, "zh_beton"),                 // opslag
            K(12, 19, 22, 25.6f, "zh_schimmel", "zh_tegel"),     // wasserij
            K(38, 19, 48, 25.6f, "zh_kaal"),                     // kolenhok
            K(22, 23.2f, 38, 35.5f, "zh_beton"),                 // ketelhuis
        };

        /// <summary>Lampen die het nog doen: x, z, hoogte, felheid, bereik, soort (0 = TL koud, 1 = bouwlamp warm).</summary>
        static readonly float[][] Lamps =
        {
            new[] { 5f, 18f, 0f, 2.0f, 7f, 0f }, new[] { 55f, 18f, 0f, 2.0f, 7f, 0f }, new[] { 14f, 18f, 0f, 1.6f, 6f, 0f }, new[] { 46f, 18f, 0f, 1.6f, 6f, 0f },
            new[] { 24f, 6f, 0f, 2.2f, 7f, 0f }, new[] { 36f, 6f, 0f, 1.8f, 7f, 0f }, new[] { 30f, 24.5f, 0f, 2.0f, 7f, 0f }, new[] { 22.5f, 11.5f, 0f, 1.6f, 6f, 0f },
            new[] { 5f, 4f, 0f, 1.5f, 7f, 0f }, new[] { 46f, 4.5f, 0f, 1.5f, 7f, 0f }, new[] { 54.4f, 4.5f, 0f, 1.5f, 7f, 0f }, new[] { 14.8f, 12.4f, 0f, 1.5f, 6f, 0f }, new[] { 45.2f, 12.6f, 0f, 1.8f, 7f, 0f },
            new[] { 3.6f, 24f, 0f, 1.4f, 6f, 0f }, new[] { 14.2f, 24f, 0f, 1.6f, 7f, 0f }, new[] { 45.8f, 24f, 0f, 1.6f, 7f, 0f }, new[] { 12f, 32f, 0f, 1.8f, 8f, 0f },
            new[] { 25f, 31f, 0f, 1.7f, 8f, 0f }, new[] { 35f, 31f, 0f, 1.7f, 8f, 0f }, new[] { 8.2f, 20.4f, 0f, 1.6f, 6f, 0f }, new[] { 51.8f, 20.4f, 0f, 1.6f, 6f, 0f },
            new[] { 4f, 12.6f, 0f, 1.3f, 6f, 0f }, new[] { 56.4f, 24f, 0f, 1.4f, 6f, 0f }, new[] { 46f, 32f, 0f, 1.6f, 8f, 1f },
            // kelder
            new[] { 14f, 26.8f, CELLAR, 1.9f, 7f, 0f }, new[] { 46f, 26.8f, CELLAR, 1.9f, 7f, 0f }, new[] { 15f, 32f, CELLAR, 2.0f, 8f, 0f }, new[] { 45f, 32f, CELLAR, 1.7f, 8f, 1f },
            new[] { 17f, 22.4f, CELLAR, 1.6f, 7f, 0f }, new[] { 43f, 22.4f, CELLAR, 1.5f, 7f, 1f }, new[] { 26f, 27f, CELLAR, 2.2f, 9f, 1f }, new[] { 34f, 31.6f, CELLAR, 2.2f, 9f, 1f },
        };

        MapKit _k;
        float _y;                 // vloerhoogte waar nu gebouwd wordt
        Room[] _rooms;
        readonly List<(bool hor, float face, bool plus, float b0, float b1, float y)> _faces = new List<(bool, float, bool, float, float, float)>();

        // ------------------------------------------------------------ helpers

        static Vector3 W(float x, float z, float y = 0f) => new Vector3(x - OX, y, z - OZ);
        static Matrix4x4 T(float x, float z, float yaw = 0f, float y = 0f) => MapKit.TRS(W(x, z, y), yaw);
        static Vector3 U(float x, float z, float y = 0f) => MapKit.ToUnity(W(x, z, y));
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        void PBox(float x0, float z0, float x1, float z1, float y0, float y1, string mat, int tier = 0, bool solid = false, float bevel = 0f)
        {
            _k.Box(Matrix4x4.Translate(W((x0 + x1) / 2f, (z0 + z1) / 2f, (y0 + y1) / 2f)), Vector3.zero, V(Mathf.Abs(x1 - x0), y1 - y0, Mathf.Abs(z1 - z0)), mat, tier, bevel, solid);
        }

        /// <summary>Groot vlak in stukken van hooguit 'max' m, zonder zijvlakken tussen de stukken.</summary>
        void Plate(float x0, float z0, float x1, float z1, float y0, float y1, string mat, float max = 4f)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / max)), nz = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / max));
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    _k.SkipXMin = i > 0; _k.SkipXMax = i < nx - 1; _k.SkipZMin = j > 0; _k.SkipZMax = j < nz - 1;
                    PBox(Mathf.Lerp(x0, x1, (float)i / nx), Mathf.Lerp(z0, z1, (float)j / nz), Mathf.Lerp(x0, x1, (float)(i + 1) / nx), Mathf.Lerp(z0, z1, (float)(j + 1) / nz), y0, y1, mat);
                }
            _k.SkipXMin = _k.SkipXMax = _k.SkipZMin = _k.SkipZMax = false;
        }

        void Solid(float x0, float z0, float x1, float z1, float y0, float y1) =>
            _k.Collide(Matrix4x4.Translate(W((x0 + x1) / 2f, (z0 + z1) / 2f, (y0 + y1) / 2f)), V(x1 - x0, y1 - y0, z1 - z0));

        /// <summary>Rechthoek met een gat erin: de (hooguit vier) stukken eromheen.</summary>
        static IEnumerable<float[]> Around(float x0, float z0, float x1, float z1, float[] h)
        {
            if (h == null) { yield return new[] { x0, z0, x1, z1 }; yield break; }
            yield return new[] { x0, z0, x1, h[1] };
            yield return new[] { x0, h[1], h[0], h[3] };
            yield return new[] { h[2], h[1], x1, h[3] };
            yield return new[] { x0, h[3], x1, z1 };
        }

        /// <summary>Model met een botsblok (grootte en hoogte van het midden); s.x = 0 is zonder botsing.</summary>
        void Put(string model, float x, float z, float yaw, Vector3 s, float cy = -1f, int tier = 1, float cz = 0f, float cx = 0f)
        {
            var t = T(x, z, yaw, _y);
            _k.Model(t, model, tier);
            if (s.x > 0f) _k.Collide(t * MapKit.Move(V(cx, cy >= 0 ? cy : s.y / 2f, cz)), s);
        }

        // ------------------------------------------------------------ bouwen

        protected override void BuildInto(MapKit kit, Transform root, bool visuals)
        {
            _k = kit; _faces.Clear();
            Outside();
            _y = 0f; _rooms = Rooms;
            Floors();
            foreach (var w in Ground) BuildWall(w, Ground, 0f, H);
            Roof();
            _y = CELLAR; _rooms = Below;
            CellarShell();
            foreach (var w in Cellar) BuildWall(w, Cellar, CELLAR, -SLAB);
            _y = 0f;
            foreach (var x in new[] { 7.1f, 50.7f }) Stairs(x);
            Courtyard();
            FurnishWest(); FurnishEast(); FurnishMiddle();
            _y = CELLAR; FurnishCellar(); _y = 0f;
            Decay();
            LampModels();
            Markers();
        }

        void Floors()
        {
            foreach (var r in Rooms) if (r.Floor != "") Plate(r.X0, r.Z0, r.X1, r.Z1, -0.02f, 0f, r.Floor);
            Plate(7, 19.5f, 9.4f, 21.2f, -0.02f, 0f, "zh_vloer"); Plate(50.6f, 19.5f, 53, 21.2f, -0.02f, 0f, "zh_vloer");
            // Vloerplaat met twee trapgaten; boven de kelder ook zichtbaar (plafond van de kelder)
            float[][] slabs = { new[] { 0f, 0f, 60f, 21.2f }, new[] { 0f, 21.2f, 7.1f, 27.9f }, new[] { 9.3f, 21.2f, 50.7f, 27.9f }, new[] { 52.9f, 21.2f, 60f, 27.9f }, new[] { 0f, 27.9f, 60f, 36f } };
            foreach (var s in slabs) Solid(s[0], s[1], s[2], s[3], -SLAB, 0f);
            float[][] seen = { new[] { 6.9f, 18.9f, 53.1f, 21.2f }, new[] { 6.9f, 21.2f, 7.1f, 27.9f }, new[] { 9.3f, 21.2f, 50.7f, 27.9f }, new[] { 52.9f, 21.2f, 53.1f, 27.9f }, new[] { 6.9f, 27.9f, 53.1f, 35.7f } };
            foreach (var s in seen) Plate(s[0], s[1], s[2], s[3], -SLAB, -0.021f, "zh_beton");
        }

        void CellarShell()
        {
            Solid(6.8f, 18.8f, 53.2f, 35.8f, CELLAR - 0.4f, CELLAR);
            foreach (var r in Below) Plate(r.X0, r.Z0, r.X1, r.Z1, CELLAR - 0.1f, CELLAR, r.Floor);
        }

        void Roof()
        {
            foreach (var r in Rooms)
                foreach (var p in Around(r.X0, r.Z0, r.X1, r.Z1, r.Hole))
                {
                    if (p[2] - p[0] < 0.05f || p[3] - p[1] < 0.05f) continue;
                    Plate(p[0], p[1], p[2], p[3], H, H + 0.2f, "zh_plafond");
                    Plate(p[0], p[1], p[2], p[3], H + 0.2f, H + 0.32f, "gravel", 8f);
                    Solid(p[0], p[1], p[2], p[3], H, H + 0.32f);
                }
            // Gaten in het dak: gebroken balken, puin eronder, begroeiing over de rand
            foreach (var r in Rooms)
            {
                if (r.Hole == null) continue;
                var h = r.Hole; float cx = (h[0] + h[2]) / 2f, cz = (h[1] + h[3]) / 2f;
                for (float x = h[0] + 0.5f; x < h[2]; x += 1.1f)
                {
                    float len = _k.Rand(0.5f, 1.3f);
                    PBox(x - 0.05f, h[1] - 0.1f, x + 0.05f, h[1] + len, H + 0.02f, H + 0.18f, "zh_plank", 1);
                    if (_k.Rand(0, 1) < 0.6f) PBox(x - 0.05f, h[3] - _k.Rand(0.3f, 0.9f), x + 0.05f, h[3] + 0.1f, H + 0.02f, H + 0.18f, "zh_plank", 1);
                }
                Put("zh_puin_a", cx, cz, cx * 40f, V(1.3f, 0.5f, 1.3f));
                Put("zh_platen", cx + 1.1f, cz - 0.6f, 30f, Vector3.zero);
                foreach (var g in new[] { V(-1.0f, 0, 0.8f), V(0.9f, 0, 0.9f), V(0.2f, 0.45f, 0.1f), V(-0.8f, 0, -0.9f) }) Props.GrassTuft(_k, T(cx + g.x, cz + g.z, g.x * 90f, g.y), 0.9f);
            }
        }

        void Stairs(float x0)
        {
            float x1 = x0 + 2.2f; const int n = 18; const float run = 5.4f, z0 = 21.2f;
            float rise = -CELLAR / n;
            for (int i = 0; i < n - 1; i++)
                PBox(x0, z0 + i * run / n, x1, z0 + (i + 1) * run / n, -(i + 1) * rise - 0.45f, -(i + 1) * rise, "zh_beton", 1);
            float len = Mathf.Sqrt(run * run + CELLAR * CELLAR), a = Mathf.Atan2(-CELLAR, run);
            var ramp = Matrix4x4.Translate(W((x0 + x1) / 2f, z0 + run / 2f, CELLAR / 2f)) * MapKit.Rot(Vector3.right, a);
            _k.Collide(ramp * MapKit.Move(V(0, -0.15f, 0)), V(2.2f, 0.3f, len));
            foreach (var x in new[] { -1.02f, 1.02f })   // leuningen
            {
                _k.Cyl(ramp * MapKit.Move(V(x, 0.82f, 0)) * MapKit.Rot(Vector3.right, Mathf.PI / 2f), Vector3.zero, 0.022f, 0.022f, len, "zh_roest", 1, 7);
                for (int i = 0; i < 4; i++) _k.Box(ramp, V(x * 1.035f, 0.78f, -len / 2f + 0.6f + i * 1.7f), V(0.08f, 0.02f, 0.02f), "zh_roest", 2);
            }
        }

        // ------------------------------------------------------------ muren

        /// <summary>Hoe ver het uiteinde moet inspringen (+) of doorsteken (-) bij een dwarsmuur.</summary>
        static float Trim(Wall w, float end, bool start, Wall[] all)
        {
            foreach (var o in all)
            {
                if (o.Hor == w.Hor || Mathf.Abs(o.C - end) > 0.01f || w.C < o.A - 0.01f || w.C > o.B + 0.01f) continue;
                bool through = w.C > o.A + 0.01f && w.C < o.B - 0.01f;
                if (through) return o.Thick / 2f;
                return w.Hor ? -o.Thick / 2f : o.Thick / 2f;     // hoek: de horizontale muur loopt door
            }
            return 0f;
        }

        Room RoomAt(Wall w, float along, int side)
        {
            float c = w.C + side * (w.Thick / 2f + 0.2f);
            foreach (var r in _rooms) if (w.Hor ? r.Has(along, c) : r.Has(c, along)) return r;
            return null;
        }

        void WallBox(Wall w, float c0, float c1, float b0, float b1, float y0, float y1, string mat, int tier = 0)
        {
            if (b1 - b0 < 0.004f || y1 - y0 < 0.004f) return;
            if (w.Hor) PBox(b0, c0, b1, c1, y0, y1, mat, tier); else PBox(c0, b0, c1, b1, y0, y1, mat, tier);
        }
        void WallSolid(Wall w, float b0, float b1, float y0, float y1)
        {
            float c0 = w.C - w.Thick / 2f, c1 = w.C + w.Thick / 2f;
            if (b1 - b0 < 0.01f || y1 - y0 < 0.01f) return;
            if (w.Hor) Solid(b0, c0, b1, c1, y0, y1); else Solid(c0, b0, c1, b1, y0, y1);
        }

        void BuildWall(Wall w, Wall[] all, float y0, float y1)
        {
            float a = w.A + Trim(w, w.A, true, all), b = w.B - Trim(w, w.B, false, all);
            bool under = y0 < -1f, outer = !under && w.Thick > 0.3f;
            float top = outer ? PARAPET : y1;
            float cur = a;
            foreach (var g in w.Gaps)
            {
                float g0 = g.Mid - g.Width / 2f, g1 = g.Mid + g.Width / 2f;
                Piece(w, cur, g0, y0, y0, y1, top, cur > a, true);
                WallSolid(w, cur, g0, y0, top);
                Opening(w, g, g0, g1, y0, y1, top);
                cur = g1;
            }
            Piece(w, cur, b, y0, y0, y1, top, cur > a, false);
            WallSolid(w, cur, b, y0, top);
            if (outer)
            {
                float c0 = w.C - w.Thick / 2f - 0.05f, c1 = w.C + w.Thick / 2f + 0.05f;
                for (float s = a; s < b - 0.01f; s += 3f) WallBox(w, c0, c1, s, Mathf.Min(b, s + 3f), PARAPET, PARAPET + 0.08f, "zh_beton");
            }
        }

        /// <summary>Stuk dichte muur. Elke kant krijgt de afwerking van de ruimte die eraan grenst.</summary>
        void Piece(Wall w, float b0, float b1, float floor, float y0, float y1, float top, bool endMin, bool endMax)
        {
            if (b1 - b0 < 0.01f) return;
            foreach (int side in new[] { -1, 1 })
            {
                // Opdelen waar aan deze kant een andere ruimte begint, en in stukken van hooguit 3 m
                var cuts = new List<float> { b0, b1 };
                foreach (var r in _rooms)
                    foreach (var e in w.Hor ? new[] { r.X0, r.X1 } : new[] { r.Z0, r.Z1 })
                        if (e > b0 + 0.02f && e < b1 - 0.02f && !cuts.Exists(q => Mathf.Abs(q - e) < 0.02f)) cuts.Add(e);
                cuts.Sort();
                for (int i = cuts.Count - 2; i >= 0; i--)
                {
                    int n = Mathf.CeilToInt((cuts[i + 1] - cuts[i]) / 3f);
                    float s0 = cuts[i], s1 = cuts[i + 1];
                    for (int j = 1; j < n; j++) cuts.Add(Mathf.Lerp(s0, s1, (float)j / n));
                }
                cuts.Sort();
                float c0 = side < 0 ? w.C - w.Thick / 2f : w.C, c1 = side < 0 ? w.C : w.C + w.Thick / 2f;
                for (int i = 0; i + 1 < cuts.Count; i++)
                {
                    float s0 = cuts[i], s1 = cuts[i + 1];
                    var r = RoomAt(w, (s0 + s1) / 2f, side);
                    if (r == null && floor < -1f) continue;       // kelder: buitenkant zit in de grond
                    // Vlakken die niemand ziet overslaan: midden van de muur en tussen de stukken
                    bool lo = i > 0, hi = i + 2 < cuts.Count;
                    if (w.Hor) { _k.SkipZMin = side > 0; _k.SkipZMax = side < 0; _k.SkipXMin = lo; _k.SkipXMax = hi; }
                    else { _k.SkipXMin = side > 0; _k.SkipXMax = side < 0; _k.SkipZMin = lo; _k.SkipZMax = hi; }
                    if (r == null)
                    {
                        float p = Mathf.Max(y0, Mathf.Min(top, floor + 0.55f));
                        WallBox(w, c0, c1, s0, s1, y0, p, "zh_schimmel");
                        WallBox(w, c0, c1, s0, s1, p, top, "zh_gevel");
                    }
                    else
                    {
                        float p = Mathf.Clamp(floor + r.Split, y0, y1);
                        WallBox(w, c0, c1, s0, s1, y0, p, r.Low);
                        WallBox(w, c0, c1, s0, s1, p, y1, r.High);
                        if (top > y1 + 0.01f) WallBox(w, c0, c1, s0, s1, y1, top, "zh_gevel");
                        _k.SkipXMin = _k.SkipXMax = _k.SkipZMin = _k.SkipZMax = false;
                        float f = side < 0 ? c0 : c1;
                        if (y0 <= floor + 0.01f && y1 - y0 > 2f)
                        {
                            WallBox(w, side < 0 ? f - 0.014f : f, side < 0 ? f : f + 0.014f, s0, s1, floor, floor + 0.11f, r.Low == "zh_tegel" ? "zh_tegelvloer" : "trim", 1);
                            if (r.Split > 0.5f && r.Low != r.High) WallBox(w, side < 0 ? f - 0.008f : f, side < 0 ? f : f + 0.008f, s0, s1, floor + r.Split - 0.02f, floor + r.Split + 0.03f, "wall_low", 1);
                        }
                    }
                    _k.SkipXMin = _k.SkipXMax = _k.SkipZMin = _k.SkipZMax = false;
                    if (y1 - y0 > 2f && s1 - s0 > 0.5f) _faces.Add((w.Hor, side < 0 ? c0 : c1, side > 0, s0, s1, floor));
                }
            }
        }

        void Opening(Wall w, Gap g, float g0, float g1, float y0, float y1, float top)
        {
            bool window = g.Kind == 'w' || g.Kind == 'g' || g.Kind == 'b' || g.Kind == 's';
            float lo = window ? y0 + (g.Kind == 's' ? 1.05f : SILL) : y0, hi = y0 + (g.Kind == 'o' ? 2.5f : window ? (g.Kind == 's' ? 2.1f : WIN_TOP) : DOOR_H);
            if (window) { Piece(w, g0, g1, y0, y0, lo, lo, true, true); WallSolid(w, g0, g1, y0, lo); }
            Piece(w, g0, g1, y0, hi, y1, top, true, true);
            WallSolid(w, g0, g1, hi, top);
            float c = w.C, t = w.Thick / 2f, mid = (g0 + g1) / 2f, width = g1 - g0;
            if (window)
            {
                bool shutter = g.Kind == 's';
                // Dorpel en kozijn
                WallBox(w, c - t - 0.05f, c + t + 0.05f, g0 - 0.03f, g1 + 0.03f, lo - 0.005f, lo + 0.035f, shutter ? "metal" : "zh_beton", 1);
                foreach (var e in new[] { g0, g1 - 0.06f }) WallBox(w, c - 0.05f, c + 0.05f, e, e + 0.06f, lo, hi, "zh_deur", 1);
                WallBox(w, c - 0.05f, c + 0.05f, g0 + 0.06f, g1 - 0.06f, hi - 0.06f, hi, "zh_deur", 1);
                if (shutter) return;
                WallBox(w, c - 0.05f, c + 0.05f, g0 + 0.06f, g1 - 0.06f, lo, lo + 0.07f, "zh_deur", 1);
                WallBox(w, c - 0.04f, c + 0.04f, mid - 0.03f, mid + 0.03f, lo, hi, "zh_deur", 1);
                WallBox(w, c - 0.03f, c + 0.03f, g0, g1, hi - 0.5f, hi - 0.45f, "zh_deur", 1);
                WallSolid(new Wall { Hor = w.Hor, C = c, Thick = 0.08f }, mid - 0.04f, mid + 0.04f, lo, hi);
                bool plus = RoomAt(w, mid, 1) != null;       // binnenkant
                if (g.Kind == 'g') { WallBox(w, c - 0.004f, c + 0.004f, g0 + 0.06f, g1 - 0.06f, lo + 0.07f, hi - 0.06f, "zh_ruit"); WallSolid(w, g0, g1, lo, hi); }
                else
                {
                    foreach (float s in new[] { -0.25f, 0.25f })   // scherven in de sponning
                    {
                        var p = w.Hor ? T(mid + s * width, c, 0, (lo + hi - 0.45f) / 2f) : T(c, mid + s * width, 90, (lo + hi - 0.45f) / 2f);
                        _k.Model(p * Matrix4x4.Scale(V(width / 2f - 0.06f, hi - lo - 0.55f, 1f)), "zh_scherven", 2);
                    }
                    if (g.Kind == 'b')
                    {
                        WallSolid(w, g0, g1, lo, hi);
                        for (int i = 0; i < 6; i++)
                        {
                            var p = w.Hor ? T(mid, c + (plus ? -1 : 1) * (t - 0.02f), 0, lo + 0.13f + i * 0.275f) : T(c + (plus ? -1 : 1) * (t - 0.02f), mid, 90, lo + 0.13f + i * 0.275f);
                            _k.Box(p * MapKit.Rot(Vector3.forward, _k.Rand(-0.05f, 0.05f)), Vector3.zero, V(width - 0.03f, 0.23f, 0.03f), "zh_plank", 1, 0.004f);
                        }
                    }
                }
                return;
            }
            // Deurkozijn
            if (g.Kind != 'o' || width < 2.3f)
            {
                foreach (var e in new[] { g0, g1 - 0.07f }) WallBox(w, c - t - 0.02f, c + t + 0.02f, e, e + 0.07f, y0, hi, "zh_deur", 1);
                WallBox(w, c - t - 0.02f, c + t + 0.02f, g0 + 0.07f, g1 - 0.07f, hi - 0.07f, hi, "zh_deur", 1);
            }
            if (g.Kind == 'o') return;
            // Deurbladen: plat tegen de muur opengeklapt (d) of eruit en ernaast gezet (x). Altijd met botsing en
            // nooit in de doorgang; is er naast de opening geen dichte muur, dan is de deur weg.
            int leaves = width > 1.5f ? 2 : 1; float lw = (width - 0.14f) / leaves;
            for (int i = 0; i < leaves; i++)
            {
                bool first = i == 0; int want = Mathf.RoundToInt(g.Mid * 10f) % 2 == 0 ? 1 : -1;
                foreach (int side in new[] { want, -want })
                {
                    float s0 = first ? g0 - lw - 0.08f : g1 + 0.03f, s1 = first ? g0 - 0.03f : g1 + lw + 0.08f;
                    if (!Free(w, s0, s1, side)) continue;
                    float at = (s0 + s1) / 2f, face = c + side * (t + (g.Kind == 'x' ? 0.2f : 0.05f));
                    var p = w.Hor ? T(at, face, side > 0 ? 0 : 180, y0) : T(face, at, side > 0 ? 90 : -90, y0);
                    if (g.Kind == 'x') p = p * MapKit.Rot(Vector3.right, -0.15f);
                    Leaf(p * MapKit.Move(V(0, 1.03f, 0)), lw);
                    break;
                }
                if (g.Kind == 'x') break;
            }
        }

        /// <summary>Is dit stuk muur aan die kant dicht, zonder andere opening of dwarsmuur?</summary>
        bool Free(Wall w, float s0, float s1, int side)
        {
            if (s0 < w.A + 0.1f || s1 > w.B - 0.1f || RoomAt(w, (s0 + s1) / 2f, side) == null) return false;
            foreach (var g in w.Gaps) if (g.Mid + g.Width / 2f > s0 + 0.09f && g.Mid - g.Width / 2f < s1 - 0.09f) return false;
            foreach (var o in _rooms == Rooms ? Ground : Cellar)
                if (o.Hor != w.Hor && o.C > s0 - 0.12f && o.C < s1 + 0.12f && w.C + side * 0.4f > o.A && w.C + side * 0.4f < o.B) return false;
            return true;
        }

        void Leaf(Matrix4x4 t, float w)
        {
            _k.Box(t, Vector3.zero, V(w, 2.03f, 0.045f), "zh_deur", 1, 0.006f, true);
            _k.Box(t, V(0, -0.86f, 0), V(w - 0.06f, 0.26f, 0.052f), "metal", 2);
            _k.Box(t, V(0, 0.52f, 0), V(0.30f, 0.44f, 0.05f), "car_glass", 2);
            foreach (var z in new[] { -0.045f, 0.045f }) _k.Box(t, V(w / 2f - 0.09f, 0.0f, z), V(0.12f, 0.02f, 0.02f), "chrome", 2);
        }

        // ------------------------------------------------------------ buiten

        void Outside()
        {
            // Terrein rond het gebouw; onder het gebouw ligt de vloerplaat
            float[][] land = { new[] { -24f, -16f, 84f, 0f }, new[] { -24f, 36f, 84f, 52f }, new[] { -24f, 0f, 0f, 36f }, new[] { 60f, 0f, 84f, 36f } };
            foreach (var l in land) { Plate(l[0], l[1], l[2], l[3], -SLAB, 0f, "grass", 12f); Solid(l[0], l[1], l[2], l[3], -SLAB, 0f); }
            float[][] far = { new[] { -170f, -160f, 230f, -16f }, new[] { -170f, 52f, 230f, 196f }, new[] { -170f, -16f, -24f, 52f }, new[] { 84f, -16f, 230f, 52f } };
            _k.SkipXMin = _k.SkipXMax = _k.SkipZMin = _k.SkipZMax = true;
            foreach (var l in far) PBox(l[0], l[1], l[2], l[3], -0.5f, -0.02f, "grass");
            _k.SkipXMin = _k.SkipXMax = _k.SkipZMin = _k.SkipZMax = false;
            float[][] road =
            {
                new[] { -15f, 6f, -4f, 38.6f }, new[] { 64f, 6f, 75f, 38.6f }, new[] { -15f, 38.6f, 75f, 45f },   // opritten en straatje voor het gebouw
                new[] { -4f, 16.4f, -0.18f, 19.6f }, new[] { 60.18f, 16.4f, 64f, 19.6f },
            };
            foreach (var p in road) Plate(p[0], p[1], p[2], p[3], 0f, 0.015f, "asphalt", 6f);
            float[][] path =
            {
                new[] { -1.6f, -1.6f, 61.6f, -0.18f }, new[] { -1.6f, -0.18f, -0.18f, 16.4f }, new[] { -1.6f, 19.6f, -0.18f, 37.6f }, new[] { 60.18f, -0.18f, 61.6f, 16.4f }, new[] { 60.18f, 19.6f, 61.6f, 37.6f },
                new[] { -0.18f, 36.18f, 60.18f, 37.6f }, new[] { 26.6f, 37.6f, 33.4f, 38.6f }, new[] { 29f, -8f, 31f, -1.6f },
            };
            foreach (var p in path) Plate(p[0], p[1], p[2], p[3], 0f, 0.013f, "pavement", 6f);
            // Hek met een onzichtbare grens erboven
            Props.Fence(_k, T(30, -11), 98f, 2.2f); Props.Fence(_k, T(30, 46.4f), 98f, 2.2f);
            Props.Fence(_k, T(-19, 17.7f, 90), 57.4f, 2.2f); Props.Fence(_k, T(79, 17.7f, 90), 57.4f, 2.2f);
            _k.Collide(T(30, -11, 0, 4), V(98, 8, 0.4f)); _k.Collide(T(30, 46.4f, 0, 4), V(98, 8, 0.4f));
            _k.Collide(T(-19, 17.7f, 0, 4), V(0.4f, 8, 57.4f)); _k.Collide(T(79, 17.7f, 0, 4), V(0.4f, 8, 57.4f));

            // Luifel boven de hoofdingang
            Plate(25.4f, 36.18f, 34.6f, 40.2f, 2.95f, 3.2f, "zh_beton"); Solid(25.4f, 36.18f, 34.6f, 40.2f, 2.95f, 3.2f);
            foreach (var x in new[] { 26f, 34f }) { PBox(x - 0.2f, 39.4f, x + 0.2f, 39.8f, 0f, 2.95f, "zh_schimmel", 0, true); PBox(x - 0.28f, 39.32f, x + 0.28f, 39.88f, 0f, 0.3f, "zh_beton", 1); }
            Props.Picture(_k, T(30, 40.2f, 0, 3.55f), 7.6f, 0.7f, "art_zh_gevel", "zh_roest");
            foreach (var x in new[] { 27f, 33f }) _k.Box(T(x, 40.1f, 0, 3.25f), Vector3.zero, V(0.08f, 0.2f, 0.08f), "zh_roest", 1);

            foreach (bool east in new[] { false, true })
            {
                float X(float x) => east ? 60f - x : x; float Y(float yaw) => east ? -yaw : yaw;
                // Ambulance bij de zij-ingang (ophaalpunt) en luifel "spoedeisende hulp"
                Ambulance(X(-6.6f), 9.4f, Y(8f));
                Plate(Mathf.Min(X(-3.4f), X(-0.18f)), 15.6f, Mathf.Max(X(-3.4f), X(-0.18f)), 20.4f, 2.8f, 3.0f, "zh_beton"); Solid(Mathf.Min(X(-3.4f), X(-0.18f)), 15.6f, Mathf.Max(X(-3.4f), X(-0.18f)), 20.4f, 2.8f, 3.0f);
                foreach (var z in new[] { 15.9f, 20.1f }) { _k.Cyl(T(X(-3.1f), z), V(0, 1.4f, 0), 0.07f, 0.07f, 2.8f, "zh_roest", 1, 10); _k.CollideCyl(T(X(-3.1f), z, 0, 1.4f), 0.08f, 2.8f); }
                Props.Picture(_k, T(X(-3.4f), 18f, Y(-90f), 3.2f), 4.2f, 0.62f, "art_zh_spoed", "zh_roest");
                // Dekking tussen de start en het gebouw
                Props.Car(_k, T(X(-10.6f), 27.6f, Y(168f)), east ? "car_red" : "car_grey");
                Props.Car(_k, T(X(5.5f), 41.6f, Y(82f)), east ? "car_black" : "car_white");
                Props.Barrier(_k, T(X(-4.8f), 13.6f, Y(94f))); Props.Barrier(_k, T(X(-4.9f), 22.4f, Y(86f)));
                Props.Sandbags(_k, T(X(-7.6f), 18f, Y(90f)));
                Props.SeaContainer(_k, T(X(-13.4f), 33.2f, Y(90f)), east ? "container_green" : "container_blue");
                Props.LampPost(_k, T(X(-3.2f), 24.6f, Y(-90f))); Props.LampPost(_k, T(X(18f), 38.4f, 180));
                Put("zh_rolstoel", X(-2.4f), 21.2f, Y(130f), V(0.6f, 0.9f, 0.8f));
                Put("zh_puin_b", X(-2.2f), 11.4f, 20f, V(0.7f, 0.25f, 0.7f));
                Props.Pallet(_k, T(X(2.4f), 39.6f, Y(20f))); Props.Drum(_k, T(X(-2.4f), 31.4f), east); Props.Drum(_k, T(X(-2.6f), 32.1f), !east);
                Props.ParkBench(_k, T(X(22.2f), 38.0f, 0));
                // Bomen en struiken
                foreach (var tr in new[] { V(-16.5f, 0, -7.5f), V(-9f, 0, -8f), V(4f, 0, -6.5f), V(12.5f, 0, -8.4f), V(21f, 0, -6.2f), V(-17f, 0, 3f), V(-17.2f, 0, 26f), V(-16.8f, 0, 42.4f), V(16f, 0, 49.5f), V(1f, 0, 50f) })
                    Props.Tree(_k, T(X(tr.x), tr.z, tr.x * 53f), 6.2f + Mathf.Abs(tr.x + tr.z) % 2.4f);
                foreach (var b in new[] { V(-3.4f, 1.1f, 2.5f), V(-3.2f, 0.8f, 5.4f), V(2.2f, 0.9f, -2.9f), V(7.8f, 1.1f, -3.4f), V(15.2f, 0.8f, -2.8f), V(24.8f, 1f, -3.2f), V(8f, 1.2f, -8.6f), V(17f, 1f, -9.2f), V(-3f, 0.9f, 35.2f), V(-12.4f, 1.1f, 2.2f) })
                    Props.Bush(_k, T(X(b.x), b.z, b.x * 70f), b.y);
                // Klimop tegen de gevels
                foreach (var v in new[] { V(4.5f, 1.05f, 0f), V(11.3f, 0.95f, 0f), V(19.2f, 1.1f, 0f), V(23.5f, 0.9f, 0f) }) _k.Model(T(X(v.x), -0.18f, 180), "zh_klimop_a", 1, null, null, v.y);
                foreach (var v in new[] { V(4.7f, 0.95f, 0f), V(18.8f, 1.05f, 0f), V(23.2f, 0.95f, 0f) }) _k.Model(T(X(v.x), 36.18f, 0), "zh_klimop_a", 1, null, null, v.y);
                foreach (var z in new[] { 4.4f, 9.4f, 28f, 35f }) _k.Model(T(X(-0.18f), z, Y(-90f)), z > 20f ? "zh_klimop_b" : "zh_klimop_a", 1, null, null, 1.0f);
            }
            if (!_k.Visuals) return;
            for (int i = 0, n = 0; i < 6000 && n < 900; i++)   // hoog gras, het dichtst bij gevels, hek en verharding
            {
                float x = _k.Rand(-18.6f, 78.6f), z = _k.Rand(-10.6f, 46f);
                if (x > -1.7f && x < 61.7f && z > -1.7f && z < 37.7f) continue;
                bool hard = false;
                foreach (var p in road) if (x > p[0] - 0.1f && x < p[2] + 0.1f && z > p[1] - 0.1f && z < p[3] + 0.1f) hard = true;
                if (hard && _k.Rand(0, 1) > 0.05f) continue;
                Props.GrassTuft(_k, T(x, z, _k.Rand(0, 360)), _k.Rand(0.9f, 1.7f)); n++;
            }
            for (int i = 0; i < 150; i++)   // onkruid tussen de tegels langs het gebouw
            {
                float s = _k.Rand(0, 192); float x, z;
                if (s < 60) { x = s; z = -0.35f; } else if (s < 120) { x = s - 60; z = 36.35f; } else if (s < 156) { x = -0.35f; z = s - 120; } else { x = 60.35f; z = s - 156; }
                Props.GrassTuft(_k, T(x, z, s * 31f), _k.Rand(0.5f, 1.0f));
            }
        }

        void Ambulance(float x, float z, float yaw)
        {
            var t = T(x, z, yaw);
            Props.Van(_k, t, "car_white");
            foreach (int s in new[] { -1, 1 })
            {
                _k.Box(t, V(s * 0.984f, 1.02f, -0.75f), V(0.012f, 0.16f, 3.2f), "red", 1);
                _k.Box(t, V(s * 0.984f, 0.84f, -0.75f), V(0.012f, 0.05f, 3.2f), "plate", 1);
                _k.Box(t, V(s * 0.45f, 2.19f, 0.55f), V(0.5f, 0.12f, 0.2f), "shell_blue", 1, 0.03f);
            }
            _k.Box(t, V(0, 2.15f, 0.55f), V(1.5f, 0.05f, 0.26f), "plastic", 1, 0.01f);
        }

        void Courtyard()
        {
            Plate(22, 13, 38, 23, -0.02f, 0f, "grass");
            Plate(29f, 13.18f, 31f, 22.82f, 0f, 0.012f, "pavement"); Plate(22.18f, 17.2f, 37.82f, 18.8f, 0f, 0.011f, "pavement");
            // Vervallen fontein in het midden
            var f = T(30, 18);
            _k.Cyl(f, V(0, 0.22f, 0), 1.75f, 1.75f, 0.44f, "zh_schimmel", 1, 24, false, false); _k.Cyl(f, V(0, 0.47f, 0), 1.85f, 1.80f, 0.08f, "zh_beton", 1, 24);
            _k.Cyl(f, V(0, 0.85f, 0), 0.24f, 0.18f, 0.8f, "zh_schimmel", 1, 14); _k.Cyl(f, V(0, 1.32f, 0), 0.18f, 0.7f, 0.16f, "zh_beton", 1, 20); _k.Cyl(f, V(0, 1.55f, 0), 0.1f, 0.05f, 0.4f, "zh_schimmel", 1, 10);
            for (int i = 0; i < 3; i++) _k.Collide(f * MapKit.Rot(Vector3.up, i * Mathf.PI / 6f) * MapKit.Move(V(0, 0.255f, 0)), V(3.1f, 0.51f, 3.1f));
            _k.Collide(f * MapKit.Move(V(0, 0.95f, 0)), V(0.9f, 0.9f, 0.9f));
            for (int i = 0; i < 9; i++) Props.GrassTuft(_k, f * MapKit.TRS(V(Mathf.Cos(i * 0.7f) * (0.7f + i % 3 * 0.35f), 0.51f, Mathf.Sin(i * 0.7f) * (0.7f + i % 3 * 0.35f)), i * 40f), 0.8f);
            Props.Tree(_k, T(25.2f, 15.6f, 40), 7.4f); Props.Tree(_k, T(34.8f, 20.6f, 200), 6.6f);
            foreach (var b in new[] { V(23.4f, 0.9f, 21.6f), V(26.8f, 0.7f, 21.9f), V(36.6f, 0.9f, 14.4f), V(33.2f, 0.7f, 14.1f) }) Props.Bush(_k, T(b.x, b.z, b.x * 40f), b.y);
            Props.ParkBench(_k, T(25.4f, 19.5f, 180)); Props.ParkBench(_k, T(34.6f, 16.5f, 0));
            foreach (var v in new[] { V(26f, 13.18f, 0), V(34.1f, 13.18f, 0), V(28.6f, 22.82f, 180), V(36.8f, 22.82f, 180), V(22.18f, 16.6f, 90), V(37.82f, 19.4f, -90) }) _k.Model(T(v.x, v.y, v.z), "zh_klimop_a", 1);
            if (_k.Visuals) for (int i = 0; i < 90; i++)
                {
                    float x = _k.Rand(22.5f, 37.5f), z = _k.Rand(13.5f, 22.5f);
                    if (Mathf.Abs(x - 30) < 1.1f || Mathf.Abs(z - 18) < 0.9f) continue;
                    Props.GrassTuft(_k, T(x, z, _k.Rand(0, 360)), _k.Rand(0.9f, 1.5f));
                }
        }

        // ------------------------------------------------------------ inrichting

        static readonly Vector3 None = Vector3.zero, BedBox = new Vector3(0.94f, 0.30f, 2.04f);

        void Bed(float x, float z, float yaw, string kind = "zh_bed_a")
        {
            var t = T(x, z, yaw, _y); _k.Model(t, kind);
            _k.Collide(t * MapKit.Move(V(0, 0.53f, 0)), BedBox);          // eronder is het open: liggend past er iemand onder
            _k.Collide(t * MapKit.Move(V(0, 0.52f, -1f)), V(0.94f, 1.04f, 0.06f)); _k.Collide(t * MapKit.Move(V(0, 0.4f, 1f)), V(0.94f, 0.8f, 0.06f));
        }
        void BedTipped(float x, float z, float yaw, string kind = "zh_bed_kaal")    // op zijn kant: goede dekking
        {
            var t = T(x, z, yaw, _y);
            _k.Model(t * MapKit.Move(V(0.45f, 0.46f, 0)) * MapKit.Rot(Vector3.forward, Mathf.PI / 2f), kind);
            _k.Collide(t * MapKit.Move(V(0, 0.47f, 0)), V(0.35f, 0.94f, 2.04f));
        }
        void Stand(float x, float z, float yaw = 0) => Put("zh_nachtkast", x, z, yaw, V(0.44f, 0.8f, 0.42f));
        void Drip(float x, float z, float yaw = 0) => Put("zh_infuus", x, z, yaw, None);
        void Chair(float x, float z, float yaw) => Put("zh_rolstoel", x, z, yaw, V(0.6f, 0.9f, 0.8f));
        void Gurney(float x, float z, float yaw) => Put("zh_brancard", x, z, yaw, V(0.64f, 0.2f, 2.0f), 0.82f);
        void Curtain(float x, float z, float yaw, bool wide = true)
        {
            Put(wide ? "zh_gordijn_a" : "zh_gordijn_b", x, z, yaw, None);
            _k.Box(T(x, z, yaw, _y), V(0, 2.215f, 0), V(wide ? 2.0f : 1.1f, 0.025f, 0.025f), "chrome", 1);
            foreach (int s in new[] { -1, 1 }) _k.Box(T(x, z, yaw, _y), V(s * (wide ? 0.98f : 0.53f), (H + 2.2f) / 2f, 0), V(0.015f, H - 2.2f, 0.015f), "chrome", 2);
        }
        void Heap(string m, float x, float z, float yaw, float s, float h) => Put(m, x, z, yaw, V(s, h, s));
        void Shelf(float x, float z, float yaw, float w)      // stellingkast met dozen
        {
            var t = T(x, z, yaw, _y);
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) _k.Box(t, V(sx * (w / 2f - 0.02f), 1.0f, sz * 0.2f), V(0.04f, 2.0f, 0.04f), "zh_roest", 1);
            for (int i = 0; i < 5; i++)
            {
                float y = 0.12f + i * 0.46f; _k.Box(t, V(0, y, 0), V(w, 0.025f, 0.44f), "zh_metaal", 1);
                if (i == 4) break;
                float x0 = -w / 2f + 0.06f;
                while (x0 < w / 2f - 0.3f)
                {
                    float bw = _k.Rand(0.2f, 0.42f), bh = _k.Rand(0.16f, 0.36f);
                    if (_k.Rand(0, 1) < 0.72f) _k.Box(t, V(x0 + bw / 2f, y + 0.013f + bh / 2f, _k.Rand(-0.03f, 0.03f)), V(Mathf.Min(bw, w / 2f - 0.05f - x0), bh, 0.34f), _k.Rand(0, 1) < 0.6f ? "cork" : "paper", 2, 0.006f);
                    x0 += bw + 0.03f;
                }
            }
            _k.Collide(t * MapKit.Move(V(0, 1.0f, 0)), V(w, 2.0f, 0.46f));
        }

        void FurnishWest()
        {
            // Zaal A: bedden met het hoofdeind tegen de noordmuur, een paar verschoven of omgegooid
            Bed(1.9f, 1.35f, 0); Stand(1.0f, 0.5f); Bed(4.6f, 1.35f, 4, "zh_bed_b"); Stand(5.5f, 0.5f); Drip(3.7f, 0.9f);
            Bed(8.0f, 1.4f, -3); Curtain(6.4f, 2.0f, 90); Bed(11.2f, 1.35f, 0, "zh_bed_kaal"); Stand(12.1f, 0.5f); Curtain(9.6f, 1.6f, 90, false);
            Bed(14.6f, 1.35f, 0, "zh_bed_b"); Curtain(16.4f, 1.6f, 90); Stand(15.6f, 0.5f); BedTipped(4.0f, 6.4f, 70); Bed(1.5f, 7.4f, 180, "zh_bed_b"); Stand(2.5f, 8.6f, 180);
            Bed(16.6f, 7.45f, 180); Chair(7.0f, 6.2f, 40); Drip(15.6f, 8.3f); Curtain(2.9f, 6.9f, 90, false);
            Props.Radiator(_k, T(6.2f, 0.24f, 0, 0.12f), 1.2f); Props.Radiator(_k, T(9.6f, 0.24f, 0, 0.12f), 1.2f);
            // Onderzoekkamer
            Put("zh_brancard", 1.4f, 13.8f, 0, V(0.64f, 0.2f, 2.0f), 0.82f); Curtain(2.6f, 14.6f, 90); Props.DeskPc(_k, T(5.6f, 9.6f, 0), 1.4f); Props.OfficeChair(_k, T(5.2f, 10.7f, 150));
            Put("zh_archiefkast", 7.5f, 15.9f, 180, V(0.46f, 1.32f, 0.6f)); Put("zh_archiefkast", 7.0f, 15.9f, 180, V(0.46f, 1.32f, 0.6f)); Props.Sink(_k, T(0.42f, 11.2f, 90)); Stand(0.6f, 15.9f, 90);
            Props.Cabinet(_k, T(2.2f, 9.36f, 0), 1.6f, 1.9f, 0.42f, "zh_metaal");
            // Röntgen: bedieningshokje achter een loodscherm
            Put("zh_rontgen", 15.0f, 11.6f, 90, V(0.8f, 0.8f, 2.15f)); Put("zh_brancard", 12.0f, 10.4f, 85, V(0.64f, 0.2f, 2.0f), 0.82f);
            PBox(16.6f, 14.4f, 18.9f, 14.5f, 0f, 2.1f, "zh_metaal", 0, true); PBox(17.2f, 14.38f, 18.2f, 14.52f, 1.25f, 1.75f, "car_glass", 1);
            Props.Cabinet(_k, T(18.55f, 13.6f, -90), 1.4f, 0.9f, 0.5f, "zh_metaal"); Props.Tv(_k, T(12.6f, 9.1f, 0, 1.6f), 0.9f); Chair(11.6f, 15.5f, 30);
            // Toiletten: hokjes tegen de westmuur, douches aan de oostkant
            for (int i = 0; i < 4; i++)
            {
                float z = 21.0f + i * 1.75f;
                PBox(0.18f, z + 0.85f, 1.75f, z + 0.89f, 0.15f, 2.05f, "zh_deur", 1, true);
                PBox(1.73f, z - 0.86f, 1.77f, z - 0.42f, 0.15f, 2.05f, "zh_deur", 1, true);
                if (i != 1) Props.Toilet(_k, T(0.62f, z, 90));
            }
            PBox(0.18f, 20.1f, 1.75f, 20.14f, 0.15f, 2.05f, "zh_deur", 1, true);
            for (int i = 0; i < 3; i++) { float z = 22.4f + i * 1.7f; PBox(5.3f, z, 6.9f, z + 0.1f, 0f, 2.0f, "zh_tegel", 0, true); _k.Cyl(T(6.86f, z - 0.8f), V(0, 1.6f, 0), 0.015f, 0.015f, 1.1f, "chrome", 2, 6); _k.Box(T(6.74f, z - 0.8f), V(0, 2.12f, 0), V(0.26f, 0.03f, 0.1f), "chrome", 2); }
            foreach (var x in new[] { 5.0f, 5.9f }) Props.Sink(_k, T(x, 19.85f, 0));
            // Keuken
            Props.Kitchen(_k, T(10.0f, 23.0f, 90), 2.8f); PBox(12.6f, 22.6f, 15.8f, 23.7f, 0f, 0.88f, "zh_metaal", 1, true, 0.02f); PBox(12.5f, 22.5f, 15.9f, 23.8f, 0.88f, 0.93f, "metal", 1, false, 0.01f);
            Props.Fridge(_k, T(18.5f, 25.6f, -90)); Props.Fridge(_k, T(18.5f, 26.4f, -90)); Shelf(16.6f, 19.85f, 0, 1.6f); foreach (var x in new[] { 13.2f, 14.0f, 14.9f }) _k.Cyl(T(x, 23.1f), V(0, 1.02f, 0), 0.14f, 0.15f, 0.18f, "metal", 2, 14);
            Props.Crate(_k, T(11.6f, 26.9f, 12), V(0.8f, 0.7f, 0.7f)); Props.BoxCarton(_k, T(12.5f, 27.3f, 30), V(0.5f, 0.4f, 0.4f));
            // Kantine
            foreach (var tc in new[] { V(7.4f, 30.6f, 6), V(11.8f, 30.8f, -8), V(8.0f, 33.6f, -4), V(15.4f, 33.2f, 80) })
            {
                Props.Table(_k, T(tc.x, tc.y, tc.z), 1.8f, 0.8f, 0.75f, "zh_plank", "zh_roest");
                foreach (var o in new[] { V(-0.5f, 0, -0.75f), V(0.5f, 0, 0.8f) }) Props.Chair(_k, T(tc.x, tc.y, tc.z) * MapKit.TRS(o, o.z > 0 ? 170 : 15), "fabric_red");
            }
            BoxTable(13.4f, 34.4f, 20); Heap("zh_puin_b", 17.8f, 35.0f, 0, 0.8f, 0.25f); Props.Cabinet(_k, T(1.0f, 28.5f, 0), 1.4f, 1.9f, 0.5f, "zh_metaal");
            // Gang
            Gurney(12.0f, 16.98f, 90); Chair(1.6f, 19.0f, 200); Put("zh_wachtstoelen", 11.6f, 19.12f, 180, V(2.2f, 0.8f, 0.5f)); Heap("zh_puin_b", 17.6f, 19.0f, 50, 0.6f, 0.25f);
            Drip(6.2f, 17.0f); Gurney(9.0f + 0.9f, 10.4f, 2);
        }

        /// <summary>Omgegooide tafel: het blad staat rechtop.</summary>
        void BoxTable(float x, float z, float yaw)
        {
            var t = T(x, z, yaw, _y);
            _k.Box(t, V(0, 0.42f, 0), V(1.8f, 0.82f, 0.05f), "zh_plank", 1, 0.01f, true);
            foreach (int s in new[] { -1, 1 }) foreach (var y in new[] { 0.08f, 0.76f }) _k.Box(t, V(s * 0.82f, y, 0.36f), V(0.04f, 0.04f, 0.7f), "zh_roest", 1);
        }

        void FurnishEast()
        {
            // Zaal B: kinderbedjes, speelgoed en een speelhoek
            foreach (var c in new[] { V(43.0f, 1.1f, 0), V(45.4f, 1.1f, 6), V(48.6f, 1.2f, -8), V(52.0f, 1.1f, 0), V(55.6f, 1.1f, 3), V(58.6f, 1.1f, 0) }) Put("zh_kinderbed", c.x, c.y, c.z, V(0.68f, 1.1f, 1.26f));
            Bed(43.2f, 7.45f, 180, "zh_bed_b"); BedTipped(55.8f, 6.2f, 110, "zh_bed_b"); Bed(58.6f, 7.4f, 180, "zh_bed_kaal"); Curtain(44.6f, 7.4f, 90); Curtain(57.4f, 7.7f, 90, false); Stand(57.2f, 0.5f); Stand(50.4f, 0.5f); Curtain(47.0f, 1.4f, 90, false);
            Props.RoundTable(_k, T(48.0f, 5.4f), 0.55f, 0.5f, "red"); foreach (var a in new[] { 20f, 150f, 260f }) Props.Stool(_k, T(48f + 0.95f * Mathf.Sin(a * Mathf.Deg2Rad), 5.4f + 0.95f * Mathf.Cos(a * Mathf.Deg2Rad)), 0.32f, "zh_kuip");
            for (int i = 0; i < 7; i++) _k.Box(T(52.8f + _k.Rand(-0.9f, 0.9f), 5.0f + _k.Rand(-0.8f, 0.8f), _k.Rand(0, 90)), V(0, 0.05f, 0), V(0.1f, 0.1f, 0.1f), new[] { "red", "poster_b", "plate", "poster_d" }[i % 4], 2, 0.008f);
            _k.Sphere(T(53.6f, 6.2f), V(0, 0.13f, 0), V(0.13f, 0.13f, 0.13f), "red", 2, 8, 12);
            // Laboratorium
            Props.Kitchen(_k, T(43.9f, 9.42f, 0), 3.0f); PBox(43.6f, 12.4f, 47.0f, 13.4f, 0f, 0.88f, "zh_metaal", 1, true, 0.02f); PBox(43.5f, 12.3f, 47.1f, 13.5f, 0.88f, 0.92f, "ceramic", 1, false, 0.01f);
            foreach (var x in new[] { 44f, 44.4f, 45.1f, 46.2f, 46.6f }) Props.Bottle(_k, T(x, 12.8f), V(0, 0.92f, 0), x < 45 ? "bottle_brown" : "bottle_clear");
            Props.BottleShelf(_k, T(47.9f, 9.11f, 0), 1.6f); Shelf(41.42f, 14.9f, 90, 1.8f); Props.Stool(_k, T(45.6f, 14.1f), 0.62f); Props.Cabinet(_k, T(48.9f, 11.4f, -90), 1.4f, 1.9f, 0.45f, "zh_metaal");
            // Isoleerkamer: kale muren, twee cellen
            PBox(55.0f, 9.1f, 55.12f, 11.4f, 0f, 2.4f, "zh_kaal", 0, true); PBox(55.0f, 11.4f, 58.3f, 11.52f, 0f, 2.4f, "zh_kaal", 0, true); Bed(56.0f, 10.3f, 0, "zh_bed_kaal"); Bed(59.2f, 15.2f, 180, "zh_bed_b"); Stand(58.2f, 16.1f, 180); Chair(53.4f, 10.4f, -30);
            // Kantoor
            Props.DeskPc(_k, T(58.9f, 23.4f, -90), 1.6f); Props.OfficeChair(_k, T(57.7f, 23.0f, 60)); foreach (var x in new[] { 53.5f, 54.0f, 54.5f }) Put("zh_archiefkast", x, 27.4f, 180, V(0.46f, 1.32f, 0.6f)); Props.Bookshelf(_k, T(53.32f, 23.2f, 90), 2.0f); Props.Sofa(_k, T(59.3f, 26.6f, -90), 1.7f, "fabric_green");
            // Archief: rijen kasten als doolhof
            foreach (var z in new[] { 22.0f, 24.2f, 26.2f }) { Shelf(44.6f, z, 0, 2.4f); Shelf(47.9f, z, 0, 2.4f); }
            for (int i = 0; i < 3; i++) Put("zh_archiefkast", 50.18f, 20.6f + i * 0.5f, -90, V(0.46f, 1.32f, 0.6f)); Props.BoxCarton(_k, T(42.2f, 25.4f, 20), V(0.5f, 0.4f, 0.4f)); Props.BoxCarton(_k, T(42.1f, 26.0f, -8), V(0.6f, 0.45f, 0.45f));
            // Kapel: banken met het gezicht naar het oosten
            foreach (var x in new[] { 45.4f, 47.2f, 49.0f, 50.8f }) foreach (var z in new[] { 30.2f, 33.8f })
                {
                    if (x > 50f && z > 33f) { Put("zh_kerkbank", x + 0.5f, z - 0.2f, 64, V(2.4f, 0.9f, 0.5f)); continue; }
                    if (x > 48f && x < 50f && z > 33f) continue;       // hier is een bank weg, bij de zijdeur
                    Put("zh_kerkbank", x, z, 90, V(2.4f, 0.9f, 0.5f));
                }
            Plate(56.8f, 28.1f, 59.82f, 35.82f, 0f, 0.16f, "zh_plank"); Solid(56.8f, 28.1f, 59.82f, 35.82f, 0f, 0.16f);
            PBox(57.7f, 31.0f, 58.6f, 33.0f, 0.16f, 1.12f, "wood_dark", 1, true, 0.02f); PBox(57.6f, 30.9f, 58.7f, 33.1f, 1.12f, 1.18f, "wood_dark", 1, false, 0.01f);
            PBox(59.6f, 31.92f, 59.7f, 32.08f, 0.9f, 3.0f, "wood_dark", 1); PBox(59.6f, 31.4f, 59.7f, 32.6f, 2.25f, 2.41f, "wood_dark", 1);
            foreach (var z in new[] { 31.2f, 32.8f }) _k.Cyl(T(58.1f, z), V(0, 1.27f, 0), 0.03f, 0.03f, 0.18f, "paper", 2, 8); Props.Crate(_k, T(42.0f, 35.0f, 5), V(0.8f, 0.9f, 0.8f));
            // Gang
            Gurney(48.4f, 16.98f, 90); Chair(58.4f, 16.98f, 20); Put("zh_wachtstoelen", 48.6f, 19.12f, 180, V(2.2f, 0.8f, 0.5f)); Heap("zh_puin_b", 42.4f, 19.0f, 10, 0.6f, 0.25f); Drip(54.0f, 19.1f); Put("zh_brancard", 49.9f + 0.1f, 10.4f, 0, V(0.64f, 0.2f, 2.0f), 0.82f);
        }

        void FurnishMiddle()
        {
            // Operatiekamers
            Put("zh_oktafel", 23.4f, 4.6f, 20, V(0.6f, 0.86f, 1.9f)); _k.Model(T(23.0f, 4.4f, 0, H), "zh_oklamp"); Put("zh_oktafel", 36.6f, 4.8f, -15, V(0.6f, 0.86f, 1.9f)); _k.Model(T(36.2f, 5.2f, 140, H), "zh_oklamp");
            foreach (bool e in new[] { false, true })
            {
                float X(float x) => e ? 60f - x : x; float Y(float a) => e ? -a : a;
                Props.Cabinet(_k, T(X(27.3f), 2.4f, Y(-90)), 2.2f, 1.9f, 0.45f, "zh_metaal"); PBox(X(21.4f) - 0.45f, 3.0f, X(21.4f) + 0.45f, 3.5f, 0.82f, 0.86f, "metal", 1, false, 0.008f);
                foreach (int sx in new[] { -1, 1 }) foreach (var z in new[] { 3.05f, 3.45f }) PBox(X(21.4f) + sx * 0.42f - 0.012f, z - 0.012f, X(21.4f) + sx * 0.42f + 0.012f, z + 0.012f, 0f, 0.82f, "chrome", 1);
                Solid(X(21.4f) - 0.45f, 3.0f, X(21.4f) + 0.45f, 3.5f, 0.4f, 0.86f); Drip(X(24.8f), 3.4f); Gurney(X(20.2f), 7.9f, Y(6)); Heap("zh_puin_b", X(26.8f), 9.0f, 80, 0.7f, 0.25f); Curtain(X(25.4f), 7.4f, Y(35), false);
                foreach (var z in new[] { e ? 6.0f : 1.6f, e ? 7.2f : 2.8f, e ? 8.4f : 4.0f }) Props.Sink(_k, T(X(28.36f), z, Y(90)));
            }
            // Hal: balie, wachtbanken, omgevallen kast
            PBox(27.2f, 28.6f, 32.8f, 29.2f, 0f, 1.08f, "zh_plank", 1, true, 0.02f); PBox(27.1f, 28.5f, 32.9f, 29.4f, 1.08f, 1.14f, "granite", 1, false, 0.01f);
            PBox(27.2f, 27.4f, 27.8f, 28.6f, 0f, 1.08f, "wood_dark", 1, true, 0.02f); PBox(32.2f, 27.4f, 32.8f, 28.6f, 0f, 1.08f, "wood_dark", 1, true, 0.02f); Props.OfficeChair(_k, T(29.2f, 27.9f, 40));
            foreach (bool e in new[] { false, true })
            {
                float X(float x) => e ? 60f - x : x; float Y(float a) => e ? -a : a;
                Put("zh_wachtstoelen", X(22.4f), 32.0f, Y(90), V(2.2f, 0.8f, 0.5f)); Put("zh_wachtstoelen", X(24.4f), 34.9f, 180, V(2.2f, 0.8f, 0.5f)); PBox(X(25.6f) - 0.25f, 31.0f, X(25.6f) + 0.25f, 31.5f, 0f, H, "zh_wand", 0, true);
                Props.Sofa(_k, T(X(20.0f), 27.6f, Y(90)), 1.8f, "fabric_red"); Heap("zh_puin_b", X(27.6f), 33.8f, 120, 0.7f, 0.25f); Props.Plant(_k, T(X(20.2f), 35.0f), 0.8f);
                // Ringgang
                Gurney(X(19.7f), 15.4f, 0); Put("zh_wachtstoelen", X(27.0f), 10.42f, 0, V(2.2f, 0.8f, 0.5f)); Chair(X(21.2f), 22.0f, Y(-120)); Props.Bookshelf(_k, T(X(24.4f), 25.7f, 180), e ? 0.9f : 0.9f);
            }
            BedTipped(27.8f, 24.2f, 80); BedTipped(32.6f, 24.9f, 100);
        }

        void FurnishCellar()
        {
            // Mortuarium: koelwand met lades en twee sectietafels
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 3; j++)
                {
                    float x = 10.6f + i * 0.86f + 0.43f, y = CELLAR + 0.1f + j * 0.72f + 0.36f; bool open = i == 1 && j == 1 || i == 3 && j == 0;
                    if (!open) _k.Box(T(x, 34.72f, 0, y), Vector3.zero, V(0.82f, 0.68f, 0.05f), "metal", 1, 0.012f); else { _k.Box(T(x, 34.74f, 0, y), Vector3.zero, V(0.8f, 0.66f, 0.01f), "black", 1); _k.Model(T(x, 34.74f, 180, y - 0.1f), "zh_lade"); _k.Collide(T(x, 33.9f, 0, y), V(0.62f, 0.3f, 1.8f)); }
                    if (!open) _k.Box(T(x + 0.3f, 34.67f, 0, y), Vector3.zero, V(0.05f, 0.16f, 0.05f), "chrome", 2, 0.008f);
                }
            PBox(10.55f, 34.75f, 14.95f, 35.4f, CELLAR, CELLAR + 2.36f, "zh_metaal", 1, true);
            Put("zh_sectietafel", 14.2f, 31.0f, 90, V(0.85f, 0.88f, 2.15f)); Put("zh_sectietafel", 18.4f, 31.2f, 90, V(0.85f, 0.88f, 2.15f)); Gurney(20.9f, 33.8f, 5); Props.Cabinet(_k, T(17.6f, 35.1f, 180, CELLAR), 1.8f, 1.9f, 0.5f, "zh_metaal"); Gurney(10.4f, 29.9f, 0); Props.Sink(_k, T(9.76f, 32.2f, 90, CELLAR));
            // Wasserij
            foreach (var x in new[] { 13.0f, 14.2f, 15.4f }) { _k.Box(T(x, 19.7f, 0, CELLAR), V(0, 0.6f, 0), V(1.0f, 1.2f, 0.9f), "zh_metaal", 1, 0.03f, true); _k.Cyl(T(x, 20.16f, 0, CELLAR + 0.65f) * MapKit.Rot(Vector3.right, Mathf.PI / 2f), Vector3.zero, 0.3f, 0.3f, 0.05f, "chrome", 1, 20); _k.Cyl(T(x, 20.19f, 0, CELLAR + 0.65f) * MapKit.Rot(Vector3.right, Mathf.PI / 2f), Vector3.zero, 0.24f, 0.24f, 0.03f, "car_glass", 1, 20); }
            Props.Table(_k, T(19.4f, 21.6f, 90, CELLAR), 2.4f, 1.0f, 0.85f, "zh_plank", "zh_roest"); Props.BigBag(_k, T(13.0f, 24.6f, 10, CELLAR)); Props.BigBag(_k, T(21.0f, 19.8f, -15, CELLAR)); Curtain(16.2f, 23.6f, 0);
            // Kolenhok en opslag
            _k.Model(T(41.0f, 21.4f, 30, CELLAR), "zh_puin_c"); _k.Collide(T(41.0f, 21.4f, 0, CELLAR + 0.35f), V(2.6f, 0.7f, 2.6f)); _k.Collide(T(41.0f, 21.4f, 45, CELLAR + 0.8f), V(1.3f, 0.5f, 1.3f)); Props.Drum(_k, T(46.9f, 20.0f, 0, CELLAR)); Props.Drum(_k, T(46.2f, 19.8f, 0, CELLAR), true); Props.Crate(_k, T(46.8f, 24.4f, 8, CELLAR), V(1.1f, 1.0f, 1.0f)); Props.Crate(_k, T(38.9f, 24.8f, 3, CELLAR), V(0.9f, 0.9f, 0.9f));
            foreach (var x in new[] { 40.6f, 43.4f, 46.4f, 49.2f }) Shelf(x, 33.9f, 90, 2.4f); foreach (var x in new[] { 42.0f, 45.0f }) Shelf(x, 30.4f, 90, 1.9f); BedTipped(48.6f, 30.6f, 12); Bed(39.2f, 30.4f, 0, "zh_bed_kaal"); Props.Crate(_k, T(50.0f, 28.9f, 0, CELLAR), V(0.8f, 0.8f, 0.8f));
            // Ketelhuis
            Put("zh_ketel", 26.6f, 31.6f, 180, V(1.6f, 1.9f, 2.9f), 0.95f); Put("zh_ketel", 30.0f, 31.6f, 180, V(1.6f, 1.9f, 2.9f), 0.95f); Put("zh_ketel", 33.4f, 28.4f, 90, V(1.6f, 1.9f, 2.9f), 0.95f);
            foreach (var p in new[] { V(26.2f, 0, 26.0f), V(33.8f, 0, 25.2f), V(35.6f, 0, 32.6f) }) PBox(p.x - 0.22f, p.z - 0.22f, p.x + 0.22f, p.z + 0.22f, CELLAR, -SLAB, "zh_beton", 0, true);
            Props.Drum(_k, T(23.0f, 34.6f, 0, CELLAR)); Props.Drum(_k, T(23.7f, 34.8f, 0, CELLAR), true); Props.Crate(_k, T(23.2f, 24.2f, 0, CELLAR), V(1.1f, 1.1f, 1.1f)); Props.Crate(_k, T(37.2f, 34.6f, 0, CELLAR), V(1.1f, 1.2f, 1.1f)); Heap("zh_puin_a", 29.6f, 24.6f, 0, 1.3f, 0.5f);
            // Leidingen langs het plafond
            foreach (var pipe in new[] { new[] { 9.6f, 25.95f, 50.4f, 0.09f, 0.22f }, new[] { 9.6f, 26.2f, 50.4f, 0.05f, 0.16f }, new[] { 22.2f, 34.9f, 37.8f, 0.14f, 0.3f }, new[] { 12.2f, 25.2f, 21.8f, 0.06f, 0.2f }, new[] { 38.2f, 25.2f, 47.8f, 0.06f, 0.2f } })
                for (float x = pipe[0]; x < pipe[2] - 0.05f; x += 4f)
                {
                    float x1 = Mathf.Min(pipe[2], x + 4f);
                    var t = T((x + x1) / 2f, pipe[1], 0, -SLAB - pipe[4]) * MapKit.Rot(Vector3.forward, Mathf.PI / 2f);
                    _k.Cyl(t, Vector3.zero, pipe[3], pipe[3], x1 - x, "zh_roest", 1, 10); _k.Cyl(t, Vector3.zero, pipe[3] + 0.025f, pipe[3] + 0.025f, 0.05f, "zh_metaal", 2, 10);
                }
            // Gang
            Chair(15.6f, 27.4f, 100); Gurney(41.6f, 26.2f, 88); Heap("zh_puin_b", 20.6f, 26.2f, 0, 0.7f, 0.25f); Heap("zh_puin_b", 49.6f, 26.3f, 40, 0.7f, 0.25f);
        }

        // ------------------------------------------------------------ verval, bordjes en lampen

        /// <summary>Is er op die plek een dicht stuk muur? Dan ophangen (x, z = punt op het muurvlak, yaw = kijkrichting).</summary>
        bool Hang(float x, float z, float yaw, float width, float y, System.Action<Matrix4x4> build)
        {
            bool hor = Mathf.Abs(Mathf.Abs(yaw) % 180f) < 1f, plus = hor ? Mathf.Abs(yaw) < 1f : yaw > 0f;
            float face = hor ? z : x, along = hor ? x : z, lo = float.MaxValue, hi = float.MinValue;
            foreach (var f in _faces)
                if (f.hor == hor && f.plus == plus && Mathf.Abs(f.face - face) < 0.03f && Mathf.Abs(f.y - _y) < 0.1f && f.b0 < along + width / 2f && f.b1 > along - width / 2f) { lo = Mathf.Min(lo, f.b0); hi = Mathf.Max(hi, f.b1); }
            if (lo > along - width / 2f || hi < along + width / 2f) { Debug.LogWarning($"[Ziekenhuis] Geen muur voor ophangen op {x}, {z}"); return false; }
            build(T(x, z, yaw, _y + y)); return true;
        }

        void Decay()
        {
            void Sign(float x, float z, float yaw, string art, float y = 2.62f, float w = 1.9f) => Props.Picture(_k, T(x, z, yaw, _y + y), w, w * 0.156f + 0.05f, "art_zh_" + art, "zh_roest");
            Sign(9.3f, 16.6f, 0, "a", 2.75f); Sign(50.7f, 16.6f, 0, "b", 2.75f); Sign(8.2f, 19.4f, 180, "kelder", 2.75f); Sign(51.8f, 19.4f, 180, "kelder", 2.75f); Sign(15f, 16.6f, 0, "rontgen"); Sign(45f, 16.6f, 0, "lab"); Sign(3.5f, 19.4f, 180, "wc"); Sign(45.8f, 19.4f, 180, "archief");
            Sign(30f, 10.1f, 0, "ok"); Sign(19.1f, 31f, 90, "kantine"); Sign(40.9f, 31f, -90, "kapel"); Sign(30f, 29.21f, 0, "receptie", 0.66f, 2.6f);
            Hang(9.9f, 28.1f, 0, 1.2f, 1.5f, t => Props.NoticeBoard(_k, t)); Hang(24.0f, 10.1f, 0, 0f, 2.5f, t => Props.Clock(_k, t)); Hang(31.9f, 6.4f, -90, 1.2f, 1.5f, t => Props.Whiteboard(_k, t, 1.2f, 0.8f)); Hang(40.9f, 14.6f, -90, 1.2f, 1.5f, t => Props.NoticeBoard(_k, t));
            Hang(19.1f, 8.9f, 90, 0.3f, 0f, t => { }); Hang(6.4f, 16.6f, 0, 0.3f, 0f, t => Props.Extinguisher(_k, t)); Hang(53.6f, 16.6f, 0, 0.3f, 0f, t => Props.Extinguisher(_k, t));
            if (!_k.Visuals) return;
            // Gaten in het stucwerk, verdeeld over de dichte muren (niet op tegels of buiten)
            var rng = new System.Random(61); float R01() => (float)rng.NextDouble(); int holes = 0;
            foreach (var f in _faces)
            {
                float len = f.b1 - f.b0; if (len < 1.9f || R01() > 0.42f) continue;
                float at = f.b0 + 0.9f + R01() * (len - 1.8f), px = f.hor ? at : f.face, pz = f.hor ? f.face : at, o = f.plus ? 0.3f : -0.3f; bool ok = false;
                foreach (var r in f.y < -1f ? Below : Rooms) if (r.Has(f.hor ? px : px + o, f.hor ? pz + o : pz) && !r.High.StartsWith("zh_tegel") && r.High != "zh_kaal") ok = true;
                if (!ok) continue;
                _k.Model(T(px, pz, f.hor ? (f.plus ? 0 : 180) : (f.plus ? 90 : -90), f.y + 1.75f + R01() * 0.6f), "zh_gat" + rng.Next(4), 1, null, null, 0.75f + R01() * 0.35f); holes++;
            }
            // Papieren, gevallen platen en gruis op de vloer
            foreach (var p in new[] { V(6.6f, 4.2f, 1), V(12.6f, 3.4f, 2), V(4.4f, 11.4f, 1), V(5.8f, 13.2f, 2), V(9.4f, 12.4f, 2), V(13.0f, 13.4f, 1), V(17.6f, 18.4f, 1), V(3.4f, 17.6f, 2), V(20.6f, 12.0f, 1), V(26f, 11.6f, 2), V(20.6f, 18.6f, 1), V(29f, 24.4f, 2), V(29.8f, 27.8f, 1), V(31.6f, 30.4f, 1), V(23.6f, 29.8f, 2), V(37f, 33f, 2), V(39.4f, 17f, 1), V(44f, 18.4f, 2), V(52f, 17.6f, 1),
                                      V(46.3f, 20.8f, 1), V(43f, 23.2f, 1), V(46.2f, 25.2f, 1), V(49.4f, 23.1f, 2), V(56.6f, 21.4f, 1), V(57.2f, 24.6f, 1), V(55f, 13.6f, 2), V(47.6f, 14.8f, 1), V(43.4f, 5.2f, 2), V(10f, 32f, 2) }) _k.Model(T(p.x, p.y, p.x * 77f), p.z > 1.5f ? "zh_papier_b" : "zh_papier_a", 2);
            foreach (var p in new[] { V(8.6f, 18.7f, 0), V(17.2f, 4.2f, 0), V(20.7f, 20.2f, 0), V(28.6f, 11.4f, 0), V(39.6f, 21f, 0), V(47f, 7.6f, 0), V(50.8f, 14.6f, 0), V(6.8f, 29.4f, 0), V(35.6f, 27.6f, 0), V(21.6f, 29.6f, 0), V(5.8f, 26.8f, 0), V(54.8f, 25.2f, 0) }) _k.Model(T(p.x, p.y, p.x * 31f), "zh_platen", 1);
        }

        void LampModels()
        {
            foreach (var l in Lamps)
            {
                bool cellar = l[2] < -1f; float ceil = cellar ? -SLAB : H;
                if (l[5] > 0.5f)      // bouwlamp op een statief, laag bij de grond
                {
                    var t = T(l[0], l[1], l[0] * 50f, l[2]);
                    for (int i = 0; i < 3; i++) _k.Box(t * MapKit.Rot(Vector3.up, i * Mathf.PI * 2f / 3f) * MapKit.Move(V(0, 0.6f, 0.22f)) * MapKit.Rot(Vector3.right, -0.36f), Vector3.zero, V(0.025f, 1.3f, 0.025f), "plate", 1);
                    _k.Box(t, V(0, 1.32f, 0), V(0.34f, 0.24f, 0.10f), "plate", 1, 0.01f); _k.Box(t, V(0, 1.32f, 0.055f), V(0.30f, 0.20f, 0.012f), "lamp", 0); _k.CollideCyl(t * MapKit.Move(V(0, 0.7f, 0)), 0.16f, 1.4f);
                    continue;
                }
                var c = T(l[0], l[1], l[0] > 12f && l[0] < 48f && l[1] < 13f ? 0 : 90, ceil);
                _k.Model(c, "zh_tl", 1); _k.Box(c, V(0, -0.103f, -0.05f), V(1.16f, 0.03f, 0.03f), "zh_tl_aan", 0);
            }
            foreach (var p in new[] { V(8.6f, 6.4f, 20), V(10.8f, 18f, 80), V(17.6f, 17.8f, 0), V(28.4f, 11.6f, 0), V(20.6f, 20f, 90), V(39.5f, 14.6f, 70), V(50.8f, 12.4f, 90), V(50.2f, 6.4f, 15), V(8f, 34.4f, 0), V(38.4f, 28.4f, 30), V(22f, 34f, 0), V(52.4f, 18f, 90) }) _k.Model(T(p.x, p.y, p.z, H), "zh_tl_los", 1);
        }

        void Markers()
        {
            foreach (var z in new[] { 13.6f, 16.4f, 19.6f, 22.4f }) foreach (var x in new[] { -9.4f, -11.2f, -13f })
                {
                    Spawns[0].Add((U(x, z, 0.05f), 90f)); Spawns[1].Add((U(60f - x, z, 0.05f), -90f));
                }
            foreach (var p in new[] { V(9.4f, 4.6f, 0), V(3.8f, 11.8f, 0), V(9.3f, 14.4f, 0), V(13.4f, 14.4f, 0), V(6f, 18f, 0), V(16f, 18f, 0), V(3.6f, 22.4f, 0), V(11.4f, 21.4f, 0), V(17f, 25f, 0), V(10f, 32.4f, 0), V(21.8f, 6.4f, 0), V(20.6f, 11.5f, 0), V(20.9f, 18f, 0), V(21f, 24.6f, 0), V(24f, 30f, 0) })
            {
                BotPoints.Add(U(p.x, p.y)); BotPoints.Add(U(60f - p.x, p.y));
            }
            foreach (var p in new[] { V(30, 11.5f, 0), V(30, 8f, 0), V(27.4f, 18f, 0), V(30, 26.4f, 0), V(30, 31.4f, 0), V(-2.4f, 18f, 0), V(62.4f, 18f, 0), V(30, 37.4f, 0), V(30, -3f, 0) }) BotPoints.Add(U(p.x, p.y));
            foreach (var p in new[] { V(12f, 27f, 0), V(47.4f, 27.2f, 0), V(16f, 29.4f, 0), V(47f, 29.2f, 0), V(17f, 22.4f, 0), V(44f, 23.6f, 0), V(24.4f, 27f, 0), V(30f, 27f, 0), V(28.3f, 34.2f, 0) }) BotPoints.Add(U(p.x, p.y, CELLAR));
            SpectatorStart = U(24f, 24.5f, 2.2f);

            // Plekken voor vermisten: achter bedden, gordijnen, in hokjes, onder de grond. Ook handig om zelf te schuilen.
            void Hide(float x, float z, float yawPlan, string pose, float y = 0f) => Survivors.Add((U(x, z, y), 180f - yawPlan, pose));
            Hide(0.75f, 5.6f, 90, "zit"); Hide(17.9f, 0.9f, -45, "hurk"); Hide(3.4f, 15.7f, 180, "zit"); Hide(17.8f, 15.6f, 180, "hurk"); Hide(26.0f, 0.9f, 0, "zit"); Hide(1.3f, 22.75f, 90, "zit"); Hide(10.1f, 26.6f, 90, "hurk"); Hide(18.3f, 29.2f, -90, "zit");
            Hide(12.9f, 21.6f, 0, "lig", CELLAR); Hide(16.2f, 34.6f, 180, "hurk", CELLAR); Hide(21.4f, 29.0f, -90, "zit", CELLAR);
            Hide(59.2f, 3.6f, -90, "zit"); Hide(42.0f, 5.9f, 90, "hurk"); Hide(57.8f, 10.0f, -90, "zit"); Hide(48.7f, 15.8f, 180, "zit"); Hide(39.6f, 9.2f, 180, "lig"); Hide(59.2f, 20.4f, -90, "hurk"); Hide(49.7f, 27.2f, 180, "zit"); Hide(59.2f, 29.0f, -90, "hurk", 0.16f);
            Hide(46.9f, 21.4f, 180, "lig", CELLAR); Hide(41.9f, 34.8f, 180, "zit", CELLAR);
            Hide(28.4f, 27.8f, 0, "hurk"); Hide(23.0f, 14.2f, 45, "zit"); Hide(31.7f, 34.6f, 180, "hurk", CELLAR);
            // Zones (modus Zones): A west, B midden, C oost
            Zones.Add((U(9.4f, 32.2f), "A")); Zones.Add((U(30f, 25f), "B")); Zones.Add((U(50.6f, 32f), "C"));
            // Ophaalpunten naast de ambulances
            RescueZones.Add((U(-7.4f, 14.0f), 2.5f)); RescueZones.Add((U(67.4f, 14.0f), 2.5f));
        }

        // ------------------------------------------------------------ licht

        protected override void SetupLighting(Transform root)
        {
            var lights = new GameObject("Lampen").transform;
            lights.SetParent(root, false);
            foreach (var l in Lamps)
            {
                var go = new GameObject("Lamp");
                go.transform.SetParent(lights, false);
                bool cellar = l[2] < -1f, flood = l[5] > 0.5f;
                go.transform.position = U(l[0], l[1], flood ? l[2] + 1.75f : (cellar ? -SLAB : H) - 0.3f);
                var p = go.AddComponent<Light>();
                p.type = LightType.Point; p.color = flood ? new Color(1f, 0.74f, 0.44f) : new Color(0.80f, 0.94f, 1f);
                p.intensity = l[3] * (flood ? 1.25f : 1.7f); p.range = l[4] * 1.2f; p.shadows = LightShadows.None; p.renderMode = LightRenderMode.ForcePixel;
            }
            // Bewolkte middag: zwakke zon, veel zacht licht uit de lucht
            var sun = new GameObject("Zon").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.90f, 0.74f); sun.intensity = 0.9f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.38f, 0.41f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.26f, 0.27f, 0.27f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.12f, 0.11f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.60f, 0.63f, 0.64f); RenderSettings.fogStartDistance = 30f; RenderSettings.fogEndDistance = 220f;
        }
    }
}
