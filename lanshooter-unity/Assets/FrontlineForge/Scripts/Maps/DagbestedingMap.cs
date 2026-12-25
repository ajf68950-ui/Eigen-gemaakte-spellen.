using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FF
{
    /// <summary>
    /// Map "Dagbesteding", naar de plattegrond van de dagbesteding (51,6 x 20,8 m).
    /// Overgezet van dagbesteding_builder.gd: zelfde muurlijsten, ruimtes, deuren,
    /// ramen, inrichting en lampen. Coördinaten in de lijsten zijn
    /// PLATTEGROND-coördinaten: x = meters vanaf west, z = meters vanaf noord.
    /// </summary>
    public class DagbestedingMap : MapBase
    {
        public override string Id => "dagbesteding";
        public override string DisplayName => "Dagbesteding";
        public override string Description => "Naar de plattegrond: gangen, zalen, kantoren, toiletten en een bar, plus buitenterrein met auto's, schuren en hek. Team 1 start in kamer 1 (noordwest), Team 2 in de bar (oost).";

        const float OX = 25.8f, OZ = 10.42f;
        const float WALL_H = 3.0f;     // GOK: plafondhoogte staat niet op de tekening
        const float PARAPET_H = 3.5f;
        const float DOOR_H = 2.15f;
        const float DOOR = 1.2f;       // GOK: deuren 1,2 m breed voor doorloop
        const float SILL = 0.9f;
        const float WIN_TOP = 2.35f;

        struct Door { public float Mid, Width; public int Side; public Door(float m, float w, int s) { Mid = m; Width = w; Side = s; } }
        struct Wall
        {
            public float A0, A1, B0, B1; public Door[] Doors; public int Out;
            public Wall(float a0, float a1, float b0, float b1, Door[] doors, int @out) { A0 = a0; A1 = a1; B0 = b0; B1 = b1; Doors = doors; Out = @out; }
        }
        static Door D(float m, float w = 0, int s = 1) => new Door(m, w, s);
        static readonly Door[] No = new Door[0];

        // horizontaal: a = z (dikte), b = x (lengte)
        static readonly Wall[] WallsH =
        {
            new Wall(0.0f, 0.32f, 0.0f, 47.59f, No, -1),
            new Wall(8.40f, 8.60f, 0.32f, 47.39f, new[] { D(1.8f,0,-1), D(5.0f,0,-1), D(8.2f,0,-1), D(16.9f,0,-1), D(20.2f,0,-1), D(25.6f,0,-1),
                D(29.6f,0,-1), D(33.6f,0,-1), D(37.6f,0,-1), D(41.3f,0,-1), D(45.4f,0,-1) }, 0),
            new Wall(11.30f, 11.40f, 0.32f, 6.25f, new[] { D(3.2f) }, 0),
            new Wall(13.85f, 13.95f, 0.32f, 6.25f, new[] { D(4.6f) }, 0),
            new Wall(16.87f, 16.97f, 0.32f, 6.25f, new[] { D(4.6f) }, 0),
            new Wall(12.30f, 12.50f, 6.59f, 27.09f, new[] { D(7.6f), D(13.2f), D(16.6f), D(19.9f), D(24.2f) }, 0),
            new Wall(20.52f, 20.84f, 0.0f, 27.09f, No, 1),
            new Wall(16.35f, 16.45f, 27.09f, 30.85f, new[] { D(28.97f, 2.0f) }, 0),
            new Wall(18.90f, 19.22f, 26.75f, 34.95f, new[] { D(28.97f, 1.8f) }, 1),   // voordeur (open, naar buiten)
            new Wall(10.40f, 10.60f, 30.85f, 34.61f, new[] { D(32.0f) }, 0),
            new Wall(10.40f, 10.60f, 34.61f, 47.39f, new[] { D(36.4f, 1.6f) }, 0),   // kantine: één deur (feedback Aljan)
            new Wall(10.40f, 10.60f, 47.39f, 51.60f, No, -1),
            new Wall(20.40f, 20.72f, 41.10f, 51.60f, No, 1),
            new Wall(12.80f, 12.90f, 47.59f, 51.28f, new[] { D(50.2f, 1.0f, -1) }, 0),
            new Wall(2.80f, 2.90f, 43.49f, 47.39f, new[] { D(44.6f, 1.0f) }, 0),
            new Wall(3.30f, 3.40f, 24.40f, 26.75f, new[] { D(25.5f, 0.9f) }, 0),
        };

        // Hoeken: verticale muren stoppen tegen de horizontale, anders liggen vlakken op elkaar
        // (flikkeren, zwarte vlekken in het gebakken licht).
        // verticaal: a = x (dikte), b = z (lengte)
        static readonly Wall[] WallsV =
        {
            new Wall(0.0f, 0.32f, 0.32f, 20.52f, No, -1),
            new Wall(6.25f, 6.59f, 0.32f, 8.40f, No, 0),
            new Wall(18.55f, 18.89f, 0.32f, 8.40f, No, 0),
            new Wall(26.75f, 27.09f, 0.32f, 8.40f, No, 0),
            new Wall(30.85f, 31.19f, 0.32f, 8.40f, No, 0),
            new Wall(39.05f, 39.39f, 0.32f, 8.40f, No, 0),
            new Wall(43.15f, 43.49f, 0.32f, 8.40f, No, 0),
            new Wall(47.39f, 47.59f, 0.32f, 10.40f, No, 1),
            new Wall(24.30f, 24.40f, 0.32f, 3.40f, No, 0),
            new Wall(6.25f, 6.59f, 11.30f, 20.52f, new[] { D(19.1f) }, 0),
            new Wall(14.57f, 14.67f, 12.50f, 20.52f, new[] { D(16.6f) }, 0),   // GOK: extra deur zaal 8 <-> kamer 9
            new Wall(18.55f, 18.89f, 12.50f, 20.52f, No, 0),
            new Wall(22.65f, 22.99f, 12.50f, 20.52f, No, 0),
            new Wall(26.75f, 27.09f, 12.50f, 18.90f, new[] { D(13.9f, 0, -1) }, 0),
            new Wall(26.75f, 27.09f, 19.22f, 20.52f, No, 1),
            new Wall(15.95f, 16.05f, 8.60f, 12.30f, new[] { D(10.45f, 1.8f) }, 0),   // glazen tussendeuren gang
            new Wall(18.67f, 18.77f, 8.60f, 12.30f, new[] { D(10.45f, 1.8f, -1) }, 0),
            new Wall(30.85f, 31.19f, 10.60f, 18.90f, new[] { D(13.0f) }, 0),
            new Wall(34.61f, 34.95f, 10.60f, 18.90f, No, 0),
            new Wall(34.61f, 34.95f, 19.22f, 20.40f, No, -1),
            new Wall(51.28f, 51.60f, 10.60f, 20.40f, new[] { D(15.6f, 1.2f) }, 1),   // nooduitgang bar (open)
            new Wall(47.39f, 47.59f, 10.60f, 12.80f, No, 0),
        };

        // Dichte buitendeuren (alleen beeld): horizontaal?, a0, a1, midden, breedte.
        // Leeg: op verzoek van Aljan zijn de buitendeuren open, zodat je om het pand heen kunt.
        static readonly (bool h, float a0, float a1, float c, float w)[] ClosedDoors =
            new (bool h, float a0, float a1, float c, float w)[0];
        static readonly float[] GlassDoorWalls = { 15.95f, 18.67f, 16.35f, 10.40f, 18.90f, 51.28f };

        struct Room { public float X0, Z0, X1, Z1; public string Floor; public Vector2[] Lamps; }
        static Room R(float x0, float z0, float x1, float z1, string floor, params float[] lamps)
        {
            var l = new Vector2[lamps.Length / 2];
            for (int i = 0; i < l.Length; i++) l[i] = new Vector2(lamps[i * 2], lamps[i * 2 + 1]);
            return new Room { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Floor = floor, Lamps = l };
        }

        static readonly Room[] Rooms =
        {
            R(0.0f, 0.0f, 6.42f, 8.50f, "vinyl", 3.3f, 4.4f),                       // kamer 1 (spawn Team 1)
            R(6.42f, 0.0f, 18.72f, 8.50f, "vinyl", 9.6f, 4.4f, 15.5f, 4.4f),        // grote zaal
            R(18.72f, 0.0f, 26.92f, 8.50f, "vinyl", 21.6f, 5.2f),                   // kamer 3
            R(26.92f, 0.0f, 31.02f, 8.50f, "carpet", 29.0f, 4.2f),                  // kamer 4
            R(31.02f, 0.0f, 39.22f, 8.50f, "carpet", 33.2f, 4.2f, 37.0f, 4.2f),     // kantoor
            R(39.22f, 0.0f, 43.32f, 8.50f, "carpet", 41.3f, 4.2f),                  // vergaderkamer
            R(43.32f, 0.0f, 47.59f, 8.50f, "vinyl", 45.4f, 5.6f),                   // kamer 7
            R(0.0f, 8.50f, 6.59f, 11.35f, "tiles_corridor", 3.2f, 9.9f),            // gang west
            R(6.59f, 8.50f, 30.85f, 12.40f, "tiles_corridor", 10.6f, 10.4f, 17.3f, 10.4f, 23.5f, 10.4f, 29.0f, 11.6f),
            R(30.85f, 8.50f, 47.59f, 10.50f, "tiles_corridor", 35.0f, 9.5f, 42.0f, 9.5f),
            R(0.0f, 11.35f, 6.59f, 13.90f, "vinyl", 3.3f, 12.6f),                   // linker kolom
            R(0.0f, 13.90f, 6.59f, 16.92f, "carpet", 3.3f, 15.4f),
            R(0.0f, 16.92f, 6.59f, 20.84f, "vinyl", 3.3f, 18.7f),
            R(6.59f, 12.40f, 14.62f, 20.84f, "vinyl", 8.8f, 16.5f, 12.4f, 16.5f),   // zaal 8
            R(14.62f, 12.40f, 18.72f, 20.84f, "carpet", 16.6f, 16.5f),              // kamer 9
            R(18.72f, 12.40f, 22.82f, 20.84f, "carpet", 20.8f, 16.5f),              // kamer 10
            R(22.82f, 12.40f, 27.09f, 20.84f, "vinyl", 24.9f, 16.0f),               // kamer 11
            R(27.09f, 12.40f, 30.85f, 19.22f, "tiles_corridor", 29.0f, 15.8f),      // sas
            R(30.85f, 10.50f, 34.78f, 19.22f, "tiles_toilet", 32.0f, 12.6f, 32.0f, 16.8f),  // toiletten
            R(34.78f, 10.50f, 51.60f, 20.72f, "planks", 38.0f, 13.6f, 42.6f, 13.0f, 42.8f, 18.3f, 47.2f, 18.6f, 50.2f, 16.4f, 49.4f, 11.8f), // bar + keuken
        };

        static readonly float[][] Roof =
        {
            // 5 cm binnen de gevel, zodat de dakrand niet samenvalt met de baksteen
            new[] { 0.05f, 0.05f, 47.54f, 12.40f },
            new[] { 0.05f, 12.40f, 27.04f, 20.79f },
            new[] { 27.04f, 12.40f, 34.66f, 19.17f },
            new[] { 34.66f, 12.40f, 51.55f, 20.67f },
            new[] { 47.54f, 10.45f, 51.55f, 12.40f },
        };

        static readonly Vector2 RoundCenter = new Vector2(38.10f, 20.40f);
        const float ROUND_R = 3.15f;
        const int ROUND_SEGMENTS = 16;
        static readonly Color LampColor = new Color(1.0f, 0.80f, 0.58f);

        MapKit _k;
        /// <summary>Dichte muurstukken (geen deur/raam): voor het ophangen van spullen.</summary>
        readonly List<(bool h, float a0, float a1, float b0, float b1)> _solidWalls = new List<(bool, float, float, float, float)>();

        // ------------------------------------------------------------ helpers

        static Vector3 W(float x, float z, float y = 0f) => new Vector3(x - OX, y, z - OZ);
        static Matrix4x4 T(float x, float z, float yaw = 0f, float y = 0f) => MapKit.TRS(W(x, z, y), yaw);
        static Vector3 U(float x, float z, float y = 0f) => MapKit.ToUnity(W(x, z, y));

        void PBox(float x0, float z0, float x1, float z1, float y0, float y1, string mat, int tier = 0, bool solid = false)
        {
            var c = W((x0 + x1) / 2f, (z0 + z1) / 2f, (y0 + y1) / 2f);
            _k.Box(Matrix4x4.Translate(c), Vector3.zero, new Vector3(Mathf.Abs(x1 - x0), y1 - y0, Mathf.Abs(z1 - z0)), mat, tier, 0, solid);
        }

        void PBoxSplit(float x0, float z0, float x1, float z1, float y0, float y1, string mat)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 3f));
            int nz = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / 3f));
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    // Alleen de buitenrand krijgt zijvlakken (plattegrond-z loopt andersom dan Unity-z)
                    _k.SkipXMin = i > 0; _k.SkipXMax = i < nx - 1;
                    _k.SkipZMax = j > 0; _k.SkipZMin = j < nz - 1;
                    PBox(Mathf.Lerp(x0, x1, (float)i / nx), Mathf.Lerp(z0, z1, (float)j / nz),
                        Mathf.Lerp(x0, x1, (float)(i + 1) / nx), Mathf.Lerp(z0, z1, (float)(j + 1) / nz), y0, y1, mat);
                }
            _k.SkipXMin = _k.SkipXMax = _k.SkipZMin = _k.SkipZMax = false;
        }

        // ------------------------------------------------------------ bouwen

        protected override void BuildInto(MapKit kit, Transform root, bool visuals)
        {
            _k = kit;
            _solidWalls.Clear();
            BuildOutside();
            BuildFloors();
            foreach (var w in WallsH) BuildWall(true, w);
            foreach (var w in WallsV) BuildWall(false, w);
            foreach (var cd in ClosedDoors) BuildClosedDoor(cd.h, cd.a0, cd.a1, cd.c, cd.w);
            BuildRoundCorner();
            BuildRoof();
            BuildToilets();
            BuildBar();
            Furnish();
            DecorateWalls();
            // Onzichtbare grens langs het hek, zodat niemand eroverheen kan
            _k.Collide(MapKit.TRS(W(27.0f, -7.6f, 4f), 0), new Vector3(86, 8, 0.4f));
            _k.Collide(MapKit.TRS(W(27.0f, 40.2f, 4f), 0), new Vector3(86, 8, 0.4f));
            _k.Collide(MapKit.TRS(W(-15.6f, 16.3f, 4f), 0), new Vector3(0.4f, 8, 48.2f));
            _k.Collide(MapKit.TRS(W(69.6f, 16.3f, 4f), 0), new Vector3(0.4f, 8, 48.2f));

            // Spawns (zelfde plekken als dagbesteding_world.tscn, z gespiegeld)
            float[] t1x = { -24.3f, -22.6f, -20.9f }, t1z = { -8.42f, -7.02f, -5.62f, -4.22f };
            float[] t2x = { 15.2f, 16.8f, 18.4f }, t2z = { 2.38f, 3.88f, 5.38f, 6.88f };
            foreach (var z in t1z) foreach (var x in t1x) Spawns[0].Add((new Vector3(x, 0.05f, -z), 180f));
            foreach (var z in t2z) foreach (var x in t2x) Spawns[1].Add((new Vector3(x, 0.05f, -z), 0f));
            foreach (var r in Rooms) foreach (var l in r.Lamps) BotPoints.Add(U(l.x, l.y));
            SpectatorStart = U(25.8f, 10.4f, 2.4f);
        }

        void BuildOutside()
        {
            // Terrein naar de luchtfoto (adres bewust weggelaten). Gras met botsing,
            // hek rondom, straat oostelijk buiten het hek.
            PBox(-17.0f, -9.0f, 78.0f, 42.0f, -1.0f, 0.0f, "grass", 0, true);
            // Grasland rondom tot voorbij de mist, anders houdt de wereld op bij het hek (zonder botsing)
            _k.SkipXMin = _k.SkipXMax = _k.SkipZMin = _k.SkipZMax = true;
            PBox(-177.0f, -169.0f, 238.0f, -9.0f, -0.5f, -0.02f, "grass");
            PBox(-177.0f, 42.0f, 238.0f, 202.0f, -0.5f, -0.02f, "grass");
            PBox(-177.0f, -9.0f, -17.0f, 42.0f, -0.5f, -0.02f, "grass");
            PBox(78.0f, -9.0f, 238.0f, 42.0f, -0.5f, -0.02f, "grass");
            _k.SkipXMin = _k.SkipXMax = _k.SkipZMin = _k.SkipZMax = false;
            float[][] paths =
            {
                new[] { -1.6f, -1.6f, 47.59f, 0.0f }, new[] { -1.6f, 0.0f, 0.0f, 24.4f }, new[] { 0.0f, 20.84f, 27.09f, 22.4f },
                new[] { 27.09f, 19.22f, 34.61f, 24.4f }, new[] { 34.61f, 20.72f, 35.0f, 22.4f }, new[] { 41.2f, 20.72f, 53.2f, 22.4f },
                new[] { 47.59f, -1.6f, 53.2f, 10.40f }, new[] { 51.60f, 10.40f, 53.2f, 20.72f },
                new[] { 53.2f, 13.6f, 58.0f, 17.6f },     // nooduitgang bar naar de oostoprit
                new[] { 27.5f, 28.0f, 30.5f, 34.0f },     // looppad door de bosjes naar het parkeerterrein
            };
            foreach (var p in paths) PBoxSplit(p[0], p[1], p[2], p[3], 0.0f, 0.012f, "pavement");
            PBoxSplit(35.0f, 22.4f, 41.2f, 24.4f, 0.0f, 0.012f, "pavement");   // strook rond de erker
            float[][] asphalt =
            {
                new[] { -15.5f, 11.2f, -1.6f, 39.5f },    // erf west (met bus)
                new[] { -1.6f, 24.4f, 69.5f, 28.0f },     // oprit zuid langs de gevel
                new[] { -1.6f, 34.0f, 48.5f, 39.5f },     // parkeervakken onder
                new[] { 48.5f, 28.0f, 69.5f, 34.5f },     // voorplein bij de garageboxen
                new[] { 58.0f, -6.0f, 64.0f, 24.4f },     // oprit oost
                new[] { 64.0f, 9.0f, 69.5f, 15.0f },      // aansluiting naar de straat (hek dicht)
                new[] { 70.5f, -9.0f, 77.0f, 42.0f },     // straat buiten het hek
                new[] { -15.5f, -7.0f, -1.6f, 0.0f },     // erf noordwest bij de schuren
                new[] { -15.5f, 0.0f, -13.8f, 11.2f },
            };
            foreach (var p in asphalt) PBoxSplit(p[0], p[1], p[2], p[3], 0.0f, 0.015f, "asphalt");
            // Parkeervakken + middenlijn straat
            for (int i = 0; i < 17; i++)
            {
                float x = i * 2.6f;
                PBox(x - 0.05f, 34.3f, x + 0.05f, 39.2f, 0.015f, 0.02f, "line_white", 1);
            }
            for (int i = 0; i < 9; i++) PBox(73.65f, -8.0f + i * 5.6f, 73.85f, -5.0f + i * 5.6f, 0.015f, 0.02f, "line_white", 1);
            // Schuren: grote golfplaatloods west, kleine blauwe schuur, garageboxen zuidoost
            Props.Shed(_k, T(-7.7f, 7.4f, 0), 12.2f, 7.6f, 4.4f);
            Props.Shed(_k, T(-8.85f, 1.9f, 180), 4.7f, 2.9f, 2.6f, "corrugated_blue");
            for (int i = 0; i < 3; i++) Props.Shed(_k, T(51.6f + i * 6.0f, 37.4f, 180), 5.8f, 4.0f, 2.8f);
            Props.Container(_k, T(49.5f, 3.5f, 90), 4.2f, 2.45f, 2.6f);
            // Auto's en bussen (goede dekking)
            Props.Van(_k, T(-8.0f, 22.0f, 0), "car_white");
            Props.Van(_k, T(-11.5f, 31.0f, 180), "car_white");
            var cars = new (float x, string paint)[]
            {
                (1.3f, "car_grey"), (3.9f, "car_black"), (9.1f, "car_white"), (11.7f, "car_red"), (16.9f, "car_grey"),
                (22.1f, "car_white"), (32.5f, "car_black"), (35.1f, "car_grey"), (40.3f, "car_white"), (45.5f, "car_red"),
            };
            foreach (var c in cars) Props.Car(_k, T(c.x, 36.9f, 180 + c.x * 0.3f), c.paint);
            Props.Van(_k, T(42.9f, 36.6f, 180), "car_white");
            Props.Car(_k, T(55.0f, 31.2f, 90), "car_grey");
            Props.Car(_k, T(61.0f, 3.0f, 0), "car_black");
            // Fietsenstalling (teal dak) zuid van de vleugel
            Props.BikeShelter(_k, T(15.2f, 23.5f, 0), 7.2f);
            // Bosjesstrook tussen oprit en parkeerterrein, borders langs de gevel
            var rng = new System.Random(4711);
            float R() => (float)rng.NextDouble();
            for (float x = 6.0f; x < 48.3f; x += 2.0f)
            {
                if (x < 27.0f || x > 31.0f)
                {
                    Props.Bush(_k, T(x, 29.3f + R() * 1.0f, R() * 360f), 0.9f + R() * 0.5f);
                    Props.Bush(_k, T(x + 1.0f, 32.2f + R() * 0.8f, R() * 360f), 0.8f + R() * 0.5f);
                }
            }
            foreach (var z in new[] { 10.6f, 12.0f, 19.0f, 20.6f })
            {
                Props.Bush(_k, T(54.6f, z, z * 40f), 1.0f);
                Props.Bush(_k, T(56.6f, z + 0.7f, z * 25f), 0.9f);
            }
            foreach (var bx in new[] { 1.0f, 3.2f, 5.4f, 8.2f, 43.0f, 45.2f, 47.4f, 49.6f })
                Props.Bush(_k, T(bx, 21.7f, bx * 50f), 0.55f);
            // Bomen langs de randen
            float[][] trees =
            {
                new[] { -14f, -5f, 7.0f }, new[] { -4f, -5.5f, 6.0f }, new[] { 8f, -6f, 7.5f }, new[] { 20f, -5.5f, 6.5f }, new[] { 32f, -6f, 7.0f },
                new[] { 44f, -5.5f, 6.5f }, new[] { 54f, -6f, 7.0f }, new[] { 66.5f, -5f, 7.5f }, new[] { 66.8f, 6f, 6.5f }, new[] { 66.8f, 20f, 7.0f },
                new[] { -14f, 14f, 6.0f }, new[] { -14.2f, 37f, 7.0f }, new[] { 3f, 30.5f, 5.5f }, new[] { 24.5f, 31f, 6.0f }, new[] { 47f, 31.5f, 6.5f },
                new[] { 67f, 37.5f, 6.0f },
            };
            foreach (var tr in trees) Props.Tree(_k, T(tr[0], tr[1], tr[0] * 37f), tr[2]);
            // Hek rondom (houdt spelers op het terrein)
            Props.Fence(_k, T(27.0f, -7.6f), 85.0f);
            Props.Fence(_k, T(27.0f, 40.2f), 85.0f);
            Props.Fence(_k, T(-15.6f, 16.3f, 90), 47.8f);
            Props.Fence(_k, T(69.6f, 16.3f, 90), 47.8f);
            // Lantaarns en banken
            float[][] lamps = { new[] { -2.4f, 23.6f }, new[] { 20.0f, 28.6f }, new[] { 36.0f, 28.6f }, new[] { 57.5f, 24.0f }, new[] { 57.5f, 0.0f }, new[] { -2.4f, -2.4f }, new[] { 24.0f, -2.4f } };
            foreach (var lp in lamps) Props.LampPost(_k, T(lp[0], lp[1], 0));
            var hard = new List<float[]>(paths); hard.AddRange(asphalt);
            hard.Add(new[] { 35.0f, 22.4f, 41.2f, 24.4f });
            if (_k.Visuals) OutsideDetails(hard.ToArray());
            Props.ParkBench(_k, T(24.0f, 23.6f, 180));
            Props.ParkBench(_k, T(12.0f, -2.6f, 0));
        }

        /// <summary>Kleine dingen buiten: regenpijpen, stoepranden, putten en gras langs de randen.</summary>
        void OutsideDetails(float[][] hard)
        {
            var k = _k;
            foreach (var p in new[] { new Vector2(6.4f, 20.93f), new Vector2(18.7f, 20.93f), new Vector2(26.6f, 20.93f), new Vector2(46.0f, 20.81f),
                                      new Vector2(9.0f, -0.09f), new Vector2(24.0f, -0.09f), new Vector2(39.2f, -0.09f), new Vector2(-0.09f, 9.6f) })
            {
                k.Cyl(T(p.x, p.y), new Vector3(0, 1.7f, 0), 0.045f, 0.045f, 3.4f, "metal", 1, 10);
                foreach (var y in new[] { 0.5f, 1.9f, 3.2f }) k.Cyl(T(p.x, p.y), new Vector3(0, y, 0), 0.052f, 0.052f, 0.03f, "metal", 2, 10);
            }
            // Stoepranden langs de oprit
            for (float x = -1.4f; x < 47f; x += 1.0f)
            {
                PBox(x, 28.0f, x + 0.985f, 28.12f, 0f, 0.09f, "curb", 1);
                if (x < 26f || x > 31.5f) PBox(x, 33.88f, x + 0.985f, 34.0f, 0f, 0.09f, "curb", 1);
            }
            foreach (var d in new[] { new Vector2(12f, 26.2f), new Vector2(38f, 26.4f), new Vector2(61f, 12f), new Vector2(-8f, 27f) })
            {
                k.Cyl(T(d.x, d.y), new Vector3(0, 0.017f, 0), 0.32f, 0.32f, 0.006f, "metal", 2, 20);
                k.Cyl(T(d.x, d.y), new Vector3(0, 0.0165f, 0), 0.38f, 0.38f, 0.003f, "trim", 2, 20);
            }
            // Graspollen: alleen op gras, het dichtst langs hek, gevel en verharding
            int placed = 0;
            for (int i = 0; i < 9000 && placed < 1300; i++)
            {
                float x = k.Rand(-15.3f, 69.3f), z = k.Rand(-7.4f, 40.0f);
                if (x > -0.3f && x < 52f && z > -0.3f && z < 21.2f) continue;
                if (new Vector2(x - RoundCenter.x, z - RoundCenter.y).magnitude < ROUND_R + 0.4f) continue; // ronde erker
                float near = 9f; bool on = false;
                foreach (var h in hard)
                {
                    float dx = Mathf.Max(h[0] - x, Mathf.Max(0f, x - h[2])), dz = Mathf.Max(h[1] - z, Mathf.Max(0f, z - h[3]));
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist < 0.22f) { on = true; break; }
                    near = Mathf.Min(near, dist);
                }
                near = Mathf.Min(near, Mathf.Min(z + 7.6f, 40.2f - z));
                if (on || k.Rand(0f, 1f) > 0.12f + 0.9f * Mathf.Max(0f, 1f - near)) continue;
                Props.GrassTuft(k, T(x, z, k.Rand(0f, 360f)), k.Rand(0.7f, 1.25f));
                placed++;
            }
        }

        void BuildFloors()
        {
            foreach (var r in Rooms) PBoxSplit(r.X0, r.Z0, r.X1, r.Z1, 0.0f, 0.015f, r.Floor);
        }

        void BuildRoof()
        {
            foreach (var r in Roof)
            {
                PBoxSplit(r[0], r[1], r[2], r[3], WALL_H, WALL_H + 0.2f, "ceiling");
                PBoxSplit(r[0], r[1], r[2], r[3], WALL_H + 0.2f, WALL_H + 0.3f, "gravel");
                // Dak is ook botsing (niemand komt erop, maar kogels stoppen)
                _k.Collide(Matrix4x4.Translate(W((r[0] + r[2]) / 2f, (r[1] + r[3]) / 2f, WALL_H + 0.15f)), new Vector3(r[2] - r[0], 0.3f, r[3] - r[1]));
            }
            foreach (var r in Rooms)
                foreach (var l in r.Lamps)
                    if (r.Floor != "planks") Props.CeilingPanel(_k, T(l.x, l.y), WALL_H);
        }

        // ------------------------------------------------------------ muren

        void BuildWall(bool horizontal, Wall w)
        {
            float thick = w.A1 - w.A0;
            bool glassDoors = false;
            foreach (var g in GlassDoorWalls) if (Mathf.Approximately(w.A0, g)) glassDoors = true;

            var gaps = new List<(float g0, float g1, int side)>();
            foreach (var d in w.Doors)
            {
                float dw = d.Width > 0 ? d.Width : DOOR;
                gaps.Add((d.Mid - dw / 2f, d.Mid + dw / 2f, d.Side));
            }
            gaps.Sort((p, q) => p.g0.CompareTo(q.g0));

            var solids = new List<(float, float)>();
            float cur = w.B0;
            foreach (var g in gaps)
            {
                if (g.g0 > cur) solids.Add((cur, g.g0));
                cur = g.g1;
            }
            if (cur < w.B1) solids.Add((cur, w.B1));

            float top = w.Out != 0 ? PARAPET_H : WALL_H;
            foreach (var s in solids) WallCollision(horizontal, w.A0, w.A1, s.Item1, s.Item2, 0f, top);
            foreach (var g in gaps) WallCollision(horizontal, w.A0, w.A1, g.g0, g.g1, DOOR_H, top);

            var windows = w.Out != 0 ? PlanWindows(horizontal, w.A0, w.A1, w.B0, w.B1, gaps) : new List<(float, float)>();

            foreach (var s in solids)
            {
                var pieces = new List<(float a, float b, bool win)> { (s.Item1, s.Item2, false) };
                foreach (var win in windows)
                {
                    var np = new List<(float a, float b, bool win)>();
                    foreach (var p in pieces)
                    {
                        if (p.win || win.Item2 <= p.a || win.Item1 >= p.b) { np.Add(p); continue; }
                        if (win.Item1 > p.a) np.Add((p.a, win.Item1, false));
                        np.Add((win.Item1, win.Item2, true));
                        if (win.Item2 < p.b) np.Add((win.Item2, p.b, false));
                    }
                    pieces = np;
                }
                foreach (var p in pieces)
                {
                    if (p.win) Window(horizontal, w.A0, w.A1, p.a, p.b, w.Out);
                    else
                    {
                        WallVisual(horizontal, w.A0, w.A1, p.a, p.b, 0f, top, w.Out, true);
                        _solidWalls.Add((horizontal, w.A0, w.A1, p.a, p.b));
                    }
                }
            }
            foreach (var g in gaps)
            {
                WallVisual(horizontal, w.A0, w.A1, g.g0, g.g1, DOOR_H, top, w.Out, false);
                BuildDoor(horizontal, w.A0, w.A1, g.g0, g.g1, g.side, glassDoors);
            }
        }

        void WallCollision(bool horizontal, float a0, float a1, float b0, float b1, float y0, float y1)
        {
            Vector3 c, size;
            if (horizontal) { c = W((b0 + b1) / 2f, (a0 + a1) / 2f, (y0 + y1) / 2f); size = new Vector3(b1 - b0, y1 - y0, a1 - a0); }
            else { c = W((a0 + a1) / 2f, (b0 + b1) / 2f, (y0 + y1) / 2f); size = new Vector3(a1 - a0, y1 - y0, b1 - b0); }
            _k.Collide(Matrix4x4.Translate(c), size);
        }

        /// <summary>Box langs een muur: a = dikte-as, b = lengte-as. In stukken van 3 m.</summary>
        void WBox(bool horizontal, float a0, float a1, float b0, float b1, float y0, float y1, string mat, int tier = 0)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((b1 - b0) / 3f));
            for (int i = 0; i < n; i++)
            {
                float s0 = Mathf.Lerp(b0, b1, (float)i / n), s1 = Mathf.Lerp(b0, b1, (float)(i + 1) / n);
                if (horizontal) PBox(s0, a0, s1, a1, y0, y1, mat, tier);
                else PBox(a0, s0, a1, s1, y0, y1, mat, tier);
            }
        }

        void WallVisual(bool horizontal, float a0, float a1, float b0, float b1, float y0, float y1, int @out, bool plinth)
        {
            if (b1 - b0 < 0.005f) return;
            if (@out == 0)
            {
                WBox(horizontal, a0, a1, b0, b1, y0, Mathf.Min(y1, WALL_H), "plaster");
                if (plinth && y0 == 0f) Wainscot(horizontal, a0, a1, b0, b1);
                if (plinth && y0 == 0f)
                {
                    WBox(horizontal, a0 - 0.012f, a0, b0, b1, 0f, 0.09f, "trim");
                    WBox(horizontal, a1, a1 + 0.012f, b0, b1, 0f, 0.09f, "trim");
                }
                return;
            }
            const float skin = 0.02f;
            float inA0 = @out < 0 ? a1 - skin : a0;
            float inA1 = @out < 0 ? a1 : a0 + skin;
            float brA0 = @out < 0 ? a0 : a0 + skin;
            float brA1 = @out < 0 ? a1 - skin : a1;
            WBox(horizontal, inA0, inA1, b0, b1, y0, Mathf.Min(y1, WALL_H), "plaster_warm");
            if (plinth && y0 == 0f)
            {
                if (@out < 0) WBox(horizontal, a1, a1 + 0.012f, b0, b1, 0f, 0.09f, "trim");
                else WBox(horizontal, a0 - 0.012f, a0, b0, b1, 0f, 0.09f, "trim");
            }
            WBox(horizontal, brA0, brA1, b0, b1, y0, y1, "brick");
            if (y1 >= PARAPET_H - 0.01f)
                WBox(horizontal, a0 - 0.03f, a1 + 0.03f, b0, b1, PARAPET_H, PARAPET_H + 0.05f, "metal");
        }

        /// <summary>Gangen: onderste meter van de muur in een afwasbare kleur met een houten stootlijst.</summary>
        void Wainscot(bool horizontal, float a0, float a1, float b0, float b1)
        {
            foreach (int side in new[] { -1, 1 })
            {
                float face = side < 0 ? a0 : a1, probe = face + side * 0.3f, mid = (b0 + b1) / 2f;
                float px = horizontal ? mid : probe, pz = horizontal ? probe : mid;
                bool corridor = false;
                foreach (var r in Rooms)
                    if (r.Floor == "tiles_corridor" && px > r.X0 && px < r.X1 && pz > r.Z0 && pz < r.Z1) corridor = true;
                if (!corridor) continue;
                float f0 = side < 0 ? face - 0.004f : face, f1 = side < 0 ? face : face + 0.004f;
                WBox(horizontal, f0, f1, b0, b1, 0.09f, 1.05f, "wall_low");
                float l0 = side < 0 ? face - 0.022f : face, l1 = side < 0 ? face : face + 0.022f;
                WBox(horizontal, l0, l1, b0, b1, 1.05f, 1.17f, "wood", 1);
            }
        }

        List<(float, float)> PlanWindows(bool horizontal, float a0, float a1, float b0, float b1, List<(float g0, float g1, int side)> gaps)
        {
            var blocked = new List<(float, float)> { (b0 - 1f, b0 + 0.6f), (b1 - 0.6f, b1 + 1f) };
            foreach (var g in gaps) blocked.Add((g.g0 - 0.4f, g.g1 + 0.4f));
            foreach (var cd in ClosedDoors)
                if (cd.h == horizontal && Mathf.Approximately(cd.a0, a0))
                    blocked.Add((cd.c - cd.w / 2f - 0.4f, cd.c + cd.w / 2f + 0.4f));
            var others = horizontal ? WallsV : WallsH;
            foreach (var o in others)
                if (o.B0 <= a1 + 0.05f && o.B1 >= a0 - 0.05f)
                    blocked.Add((o.A0 - 0.45f, o.A1 + 0.45f));
            blocked.Sort((p, q) => p.Item1.CompareTo(q.Item1));
            var free = new List<(float, float)>();
            float cur = b0;
            foreach (var bl in blocked)
            {
                if (bl.Item1 > cur) free.Add((cur, bl.Item1));
                cur = Mathf.Max(cur, bl.Item2);
            }
            if (cur < b1) free.Add((cur, b1));
            var wins = new List<(float, float)>();
            foreach (var f in free)
            {
                float l = f.Item2 - f.Item1;
                if (l < 1f) continue;
                int n = Mathf.Max(1, Mathf.FloorToInt((l + 0.5f) / 2.6f));
                float pitch = l / n;
                float ww = Mathf.Min(1.5f, pitch - 0.5f);
                if (ww < 0.8f) continue;
                for (int i = 0; i < n; i++)
                {
                    float c = f.Item1 + pitch * (i + 0.5f);
                    wins.Add((c - ww / 2f, c + ww / 2f));
                }
            }
            return wins;
        }

        void Window(bool horizontal, float a0, float a1, float b0, float b1, int @out)
        {
            WallVisual(horizontal, a0, a1, b0, b1, 0f, SILL, @out, true);
            WallVisual(horizontal, a0, a1, b0, b1, WIN_TOP, PARAPET_H, @out, false);
            float mid = (a0 + a1) / 2f;
            WBox(horizontal, mid - 0.006f, mid + 0.006f, b0, b1, SILL, WIN_TOP, "glass");
            WBox(horizontal, mid - 0.05f, mid + 0.05f, b0, b0 + 0.06f, SILL, WIN_TOP, "frame", 1);
            WBox(horizontal, mid - 0.05f, mid + 0.05f, b1 - 0.06f, b1, SILL, WIN_TOP, "frame", 1);
            WBox(horizontal, mid - 0.05f, mid + 0.05f, b0, b1, WIN_TOP - 0.06f, WIN_TOP, "frame", 1);
            WBox(horizontal, mid - 0.05f, mid + 0.05f, b0, b1, SILL, SILL + 0.06f, "frame", 1);
            float bm = (b0 + b1) / 2f;
            WBox(horizontal, mid - 0.04f, mid + 0.04f, bm - 0.025f, bm + 0.025f, SILL, WIN_TOP, "frame", 1);
            WBox(horizontal, mid - 0.04f, mid + 0.04f, b0, b1, 1.75f, 1.8f, "frame", 1);
            float o0 = @out < 0 ? a0 - 0.06f : a1 - 0.02f;
            float o1 = @out < 0 ? a0 + 0.02f : a1 + 0.06f;
            WBox(horizontal, o0, o1, b0 - 0.03f, b1 + 0.03f, SILL - 0.04f, SILL, "metal", 1);
            float i0 = @out < 0 ? a1 - 0.02f : a0 - 0.18f;
            float i1 = @out < 0 ? a1 + 0.18f : a0 + 0.02f;
            WBox(horizontal, i0, i1, b0 - 0.05f, b1 + 0.05f, SILL - 0.03f, SILL, "granite", 1);
            float face = @out < 0 ? a1 : a0;
            float yaw; Vector2 pos;
            if (horizontal) { yaw = @out < 0 ? 0f : 180f; pos = new Vector2(bm, face); }
            else { yaw = @out < 0 ? 90f : -90f; pos = new Vector2(face, bm); }
            Props.Radiator(_k, T(pos.x, pos.y, yaw), Mathf.Min(1.2f, b1 - b0 - 0.2f));
        }

        void BuildDoor(bool horizontal, float a0, float a1, float g0, float g1, int side, bool glass)
        {
            float fa0 = a0 - 0.02f, fa1 = a1 + 0.02f;
            WBox(horizontal, fa0, fa1, g0, g0 + 0.05f, 0f, DOOR_H, "frame", 1);
            WBox(horizontal, fa0, fa1, g1 - 0.05f, g1, 0f, DOOR_H, "frame", 1);
            WBox(horizontal, fa0, fa1, g0, g1, DOOR_H - 0.05f, DOOR_H, "frame", 1);
            float width = g1 - g0 - 0.1f;
            bool dbl = width > 1.4f;
            float leaf = dbl ? width / 2f : width;
            float face = side > 0 ? a1 : a0;
            var hinges = new List<(float hb, int along)> { (g0 + 0.05f, 1) };
            if (dbl) hinges.Add((g1 - 0.05f, -1));
            string mat = glass ? "door" : "door_wood";
            foreach (var h in hinges)
            {
                float l0 = side > 0 ? face : face - leaf;
                float l1 = side > 0 ? face + leaf : face;
                float b0 = h.hb + (h.along > 0 ? 0f : -0.04f);
                float b1 = h.hb + (h.along > 0 ? 0.04f : 0f);
                if (horizontal)
                {
                    PBox(b0, l0, b1, l1, 0.02f, DOOR_H - 0.03f, mat, 1);
                    if (glass) PBox(b0 - 0.002f, l0 + 0.1f, b1 + 0.002f, l1 - 0.1f, 0.4f, DOOR_H - 0.2f, "glass", 1);
                    float hz = side > 0 ? l1 - 0.08f : l0 + 0.08f;
                    _k.Model(T((b0 + b1) / 2f, hz, 90f, 1.02f) * MapKit.Rot(Vector3.up, side > 0 ? Mathf.PI : 0f), "doorhandle", 2);
                }
                else
                {
                    PBox(l0, b0, l1, b1, 0.02f, DOOR_H - 0.03f, mat, 1);
                    if (glass) PBox(l0 + 0.1f, b0 - 0.002f, l1 - 0.1f, b1 + 0.002f, 0.4f, DOOR_H - 0.2f, "glass", 1);
                    float hx = side > 0 ? l1 - 0.08f : l0 + 0.08f;
                    _k.Model(T(hx, (b0 + b1) / 2f, 0f, 1.02f) * MapKit.Rot(Vector3.up, side > 0 ? 0f : Mathf.PI), "doorhandle", 2);
                }
            }
        }

        void BuildClosedDoor(bool horizontal, float a0, float a1, float c, float w)
        {
            float g0 = c - w / 2f, g1 = c + w / 2f, mid = (a0 + a1) / 2f;
            WBox(horizontal, a0 - 0.02f, a1 + 0.02f, g0, g0 + 0.06f, 0f, DOOR_H + 0.1f, "frame", 1);
            WBox(horizontal, a0 - 0.02f, a1 + 0.02f, g1 - 0.06f, g1, 0f, DOOR_H + 0.1f, "frame", 1);
            WBox(horizontal, a0 - 0.02f, a1 + 0.02f, g0, g1, DOOR_H + 0.04f, DOOR_H + 0.1f, "frame", 1);
            WBox(horizontal, mid - 0.03f, mid + 0.03f, g0 + 0.06f, g1 - 0.06f, 0f, 0.25f, "door", 1);
            WBox(horizontal, mid - 0.004f, mid + 0.004f, g0 + 0.06f, g1 - 0.06f, 0.25f, DOOR_H + 0.04f, "glass");
            WBox(horizontal, mid - 0.06f, mid + 0.06f, c - 0.3f, c + 0.3f, 1.0f, 1.04f, "chrome", 2);
        }

        // ------------------------------------------------------------ bijzondere stukken

        void BuildRoundCorner()
        {
            var c = W(RoundCenter.x, RoundCenter.y);
            int segs = ROUND_SEGMENTS;
            float step = Mathf.PI / segs;
            for (int i = 0; i < segs; i++)
            {
                float a = step * (i + 0.5f);
                var basis = MapKit.Rot(Vector3.up, -a - Mathf.PI / 2f);
                float chord = 2f * (ROUND_R + 0.2f) * Mathf.Sin(step / 2f) + 0.03f;
                var pos = c + new Vector3(Mathf.Cos(a) * ROUND_R, 0, Mathf.Sin(a) * ROUND_R);
                var t = MapKit.Move(pos) * basis;
                _k.Collide(t * MapKit.Move(new Vector3(0, PARAPET_H / 2f, 0)), new Vector3(chord, PARAPET_H, 0.3f));
                bool windowed = i > 0 && i < segs - 1;
                if (windowed)
                {
                    _k.Box(t, new Vector3(0, SILL / 2f, 0.01f), new Vector3(chord, SILL, 0.28f), "brick", 0);
                    _k.Box(t, new Vector3(0, (WIN_TOP + PARAPET_H) / 2f, 0.01f), new Vector3(chord, PARAPET_H - WIN_TOP, 0.28f), "brick", 0);
                    _k.Box(t, new Vector3(0, (SILL + WIN_TOP) / 2f, 0), new Vector3(chord, WIN_TOP - SILL, 0.012f), "glass", 0);
                    _k.Box(t, new Vector3(-chord / 2f + 0.03f, (SILL + WIN_TOP) / 2f, 0), new Vector3(0.06f, WIN_TOP - SILL, 0.1f), "frame", 1);
                    _k.Box(t, new Vector3(0, SILL / 2f, -0.145f), new Vector3(chord, SILL, 0.01f), "plaster_warm", 0);
                    _k.Box(t, new Vector3(0, (WIN_TOP + WALL_H) / 2f, -0.145f), new Vector3(chord, WALL_H - WIN_TOP, 0.01f), "plaster_warm", 0);
                }
                else
                {
                    _k.Box(t, new Vector3(0, PARAPET_H / 2f, 0.01f), new Vector3(chord, PARAPET_H, 0.28f), "brick", 0);
                    _k.Box(t, new Vector3(0, WALL_H / 2f, -0.145f), new Vector3(chord, WALL_H, 0.01f), "plaster_warm", 0);
                }
                _k.Box(t, new Vector3(0, PARAPET_H + 0.025f, 0), new Vector3(chord, 0.05f, 0.36f), "metal", 0);
                if (i >= 1 && i <= segs - 2)
                {
                    var bt = MapKit.Move(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (ROUND_R - 0.45f)) * basis;
                    float bc = 2f * (ROUND_R - 0.45f) * Mathf.Sin(step / 2f) + 0.02f;
                    _k.Box(bt, new Vector3(0, 0.2f, 0), new Vector3(bc, 0.4f, 0.5f), "wood_dark", 1, 0, true);
                    _k.Box(bt, new Vector3(0, 0.45f, 0.02f), new Vector3(bc, 0.1f, 0.46f), "fabric_red", 1);
                    _k.Box(bt, new Vector3(0, 0.75f, -0.2f), new Vector3(bc, 0.5f, 0.12f), "fabric_red", 1);
                }
            }
            var ct = MapKit.Move(c);
            _k.Cyl(ct, new Vector3(0, 0.005f, 0), ROUND_R, ROUND_R, 0.015f, "planks", 0, 24);
            _k.Cyl(ct, new Vector3(0, WALL_H + 0.102f, 0), ROUND_R, ROUND_R, 0.2f, "ceiling", 0, 24);
            _k.Cyl(ct, new Vector3(0, WALL_H + 0.248f, 0), ROUND_R, ROUND_R, 0.1f, "gravel", 0, 24);
            Props.RoundTable(_k, T(RoundCenter.x, RoundCenter.y + 0.9f), 0.75f);
            Props.Pendant(_k, T(RoundCenter.x, RoundCenter.y + 0.9f), WALL_H, 1.1f);
        }

        void BuildToilets()
        {
            PBox(31.19f, 10.60f, 31.20f, 12.40f, 0.09f, 1.6f, "tiles_wall");
            PBox(31.19f, 13.60f, 31.20f, 18.90f, 0.09f, 1.6f, "tiles_wall");
            PBox(34.60f, 10.60f, 34.61f, 18.90f, 0.09f, 1.6f, "tiles_wall");
            PBox(32.60f, 10.60f, 34.61f, 10.61f, 0.09f, 1.6f, "tiles_wall");
            PBox(31.19f, 18.89f, 34.61f, 18.90f, 0.09f, 1.6f, "tiles_wall");
            float[][] cells = { new[] { 10.60f, 12.10f }, new[] { 12.18f, 13.60f }, new[] { 13.68f, 15.10f }, new[] { 15.18f, 16.60f }, new[] { 16.68f, 18.90f } };
            for (int i = 0; i < cells.Length; i++)
            {
                float z0 = cells[i][0], z1 = cells[i][1], zc = (z0 + z1) / 2f;
                if (i < cells.Length - 1)
                {
                    PBox(32.88f, z1, 34.61f, z1 + 0.04f, 0.15f, 2.1f, "door", 1, true);
                    PBox(32.9f, z1 - 0.01f, 32.94f, z1 + 0.05f, 0.0f, 0.15f, "chrome", 2);
                }
                PBox(32.80f, z0, 32.84f, zc - 0.35f, 0.15f, 2.1f, "door", 1, true);
                PBox(32.80f, zc + 0.35f, 32.84f, z1, 0.15f, 2.1f, "door", 1, true);
                PBox(32.80f, zc - 0.35f, 32.84f, zc + 0.35f, 1.98f, 2.1f, "door", 1);
                PBox(32.84f, zc + 0.33f, 33.5f, zc + 0.35f, 0.15f, 1.98f, "door", 1);
                Props.Toilet(_k, T(34.26f, zc, -90));
            }
            foreach (var z in new[] { 15.4f, 16.3f, 17.2f }) Props.Sink(_k, T(31.19f + 0.25f, z, 90));
            Props.Bin(_k, T(31.5f, 18.5f));
        }

        void BuildBar()
        {
            var legs = new (float x0, float z0, float x1, float z1, string foot)[]
            {
                (45.27f, 12.40f, 45.75f, 16.70f, "x-"),
                (45.27f, 16.22f, 49.00f, 16.70f, "z+"),
                (48.52f, 14.60f, 49.00f, 16.70f, "x+"),
            };
            foreach (var l in legs)
            {
                PBox(l.x0, l.z0, l.x1, l.z1, 0.0f, 1.04f, "wood_dark", 1, true);
                PBox(l.x0 - 0.05f, l.z0 - 0.05f, l.x1 + 0.05f, l.z1 + 0.05f, 1.04f, 1.1f, "granite", 1);
                PBox(l.x0 - 0.01f, l.z0 - 0.01f, l.x1 + 0.01f, l.z1 + 0.01f, 0.0f, 0.08f, "trim", 1);
                switch (l.foot)
                {
                    case "x-": _k.Cyl(MapKit.Move(W(l.x0 - 0.12f, (l.z0 + l.z1) / 2f, 0.22f)) * MapKit.Rot(Vector3.right, Mathf.PI / 2f), Vector3.zero, 0.025f, 0.025f, l.z1 - l.z0, "chrome", 1, 8); break;
                    case "x+": _k.Cyl(MapKit.Move(W(l.x1 + 0.12f, (l.z0 + l.z1) / 2f, 0.22f)) * MapKit.Rot(Vector3.right, Mathf.PI / 2f), Vector3.zero, 0.025f, 0.025f, l.z1 - l.z0, "chrome", 1, 8); break;
                    case "z+": _k.Cyl(MapKit.Move(W((l.x0 + l.x1) / 2f, l.z1 + 0.12f, 0.22f)) * MapKit.Rot(new Vector3(0, 0, -1), Mathf.PI / 2f), Vector3.zero, 0.025f, 0.025f, l.x1 - l.x0, "chrome", 1, 8); break;
                }
            }
            foreach (var x in new[] { 46.4f, 46.9f, 47.4f })
            {
                _k.Cyl(MapKit.Move(W(x, 16.42f, 1.24f)), Vector3.zero, 0.03f, 0.03f, 0.28f, "chrome", 2, 8);
                _k.Box(MapKit.Move(W(x, 16.36f, 1.36f)), Vector3.zero, new Vector3(0.03f, 0.1f, 0.03f), "black", 2);
            }
            foreach (var x in new[] { 45.9f, 46.6f, 47.3f, 48.0f, 48.7f }) Props.Stool(_k, T(x, 17.05f, 180));
            foreach (var z in new[] { 15.0f, 15.7f, 16.4f }) Props.Stool(_k, T(49.35f, z, -90));
            Props.BottleShelf(_k, T(48.5f, 12.9f, 0), 1.6f);
            Props.Cabinet(_k, T(50.14f, 14.33f, 180), 2.2f, 0.9f, 0.45f, "wood_dark", "granite");
            foreach (var x in new[] { 49.4f, 50.0f, 50.6f })
                Props.Bottle(_k, T(x, 14.33f), new Vector3(0, 0.94f, 0), x < 50.0f ? "bottle_green" : "bottle_brown");
            Props.Keg(_k, T(46.3f, 13.0f));
            Props.Keg(_k, T(46.85f, 13.0f));
            Props.Bin(_k, T(48.1f, 13.3f));
            foreach (var p in new[] { new Vector2(45.5f, 13.4f), new Vector2(45.5f, 15.4f), new Vector2(46.9f, 16.46f), new Vector2(48.75f, 15.6f) })
                Props.Pendant(_k, T(p.x, p.y), WALL_H, 0.9f);
            Props.Kitchen(_k, T(49.4f, 10.6f + 0.3f, 0), 3.0f);
            Props.Fridge(_k, T(50.95f, 12.2f, -90));
            foreach (var b in new[] { new Vector2(41.4f, 43.1f), new Vector2(43.6f, 47.2f), new Vector2(47.7f, 51.28f) })
            {
                PBox(b.x, 19.88f, b.y, 20.40f, 0.0f, 0.4f, "wood_dark", 1, true);
                PBox(b.x + 0.02f, 19.86f, b.y - 0.02f, 20.38f, 0.4f, 0.5f, "fabric_red", 1);
                PBox(b.x + 0.02f, 20.20f, b.y - 0.02f, 20.40f, 0.5f, 1.0f, "fabric_red", 1);
            }
            foreach (var x in new[] { 42.3f, 45.0f, 47.7f, 50.4f })
            {
                Props.Table(_k, T(x, 19.15f), 1.2f, 0.7f, 0.75f, "wood_dark", "black");
                Props.Chair(_k, T(x - 0.3f, 18.45f, 0), "wood_dark", "black");
                Props.Chair(_k, T(x + 0.3f, 18.45f, 0), "wood_dark", "black");
                Props.Pendant(_k, T(x, 19.15f), WALL_H, 1.1f);
            }
            foreach (var st in new[] { new Vector2(37.2f, 13.0f), new Vector2(38.8f, 14.8f), new Vector2(37.0f, 16.6f) })
            {
                Props.HighTable(_k, T(st.x, st.y));
                Props.Stool(_k, T(st.x - 0.55f, st.y, 90), 0.75f);
                Props.Stool(_k, T(st.x + 0.55f, st.y + 0.2f, -90), 0.75f);
            }
            Props.Keg(_k, T(39.2f, 17.9f));
            Props.Keg(_k, T(39.7f, 17.9f));
            Props.Keg(_k, T(39.45f, 17.45f));
            Props.Crate(_k, T(39.5f, 18.75f), new Vector3(0.9f, 0.7f, 0.6f));
            Props.Plant(_k, T(35.6f, 11.2f), 1.2f);
            Props.Plant(_k, T(50.9f, 18.9f), 1.0f);
        }

        // ------------------------------------------------------------ inrichting

        void Furnish()
        {
            var k = _k;
            // Kamer 1 (spawn Team 1)
            Props.Lockers(k, T(0.57f, 4.4f, 90), 14);
            Props.Crate(k, T(3.1f, 7.2f), new Vector3(0.9f, 0.9f, 0.9f));
            Props.BoxCarton(k, T(4.6f, 7.7f, 10), new Vector3(0.5f, 0.4f, 0.4f));
            Props.CoatRack(k, T(5.9f, 7.9f));
            Props.Plant(k, T(5.8f, 0.8f));
            // Grote zaal
            foreach (var tc in new[] { new Vector2(9.7f, 2.7f), new Vector2(13.5f, 2.7f), new Vector2(9.7f, 5.5f), new Vector2(13.5f, 5.5f) })
            {
                Props.Table(k, T(tc.x, tc.y), 2.6f, 1.0f);
                foreach (var dx in new[] { -0.8f, 0.0f, 0.8f })
                {
                    Props.Chair(k, T(tc.x + dx, tc.y - 0.72f, 0), "fabric_blue");
                    Props.Chair(k, T(tc.x + dx, tc.y + 0.72f, 180), "fabric_blue");
                }
            }
            Props.Bookshelf(k, T(8.0f, 0.32f + 0.18f, 0), 2.0f);
            Props.Bookshelf(k, T(11.4f, 0.32f + 0.18f, 0), 1.6f);
            Props.Cabinet(k, T(18.25f, 4.0f, -90), 3.0f, 0.9f, 0.6f, "wood_white", "wood");
            Props.Plant(k, T(7.1f, 7.8f));
            Props.Plant(k, T(18.0f, 0.9f));
            Props.Bin(k, T(17.9f, 7.9f));
            // Kamer 3
            Props.DeskPc(k, T(25.5f, 0.32f + 0.38f, 0), 1.6f);
            Props.OfficeChair(k, T(25.5f, 1.55f, 180));
            Props.Kitchen(k, T(23.2f, 8.4f - 0.3f, 180), 2.2f);
            Props.Fridge(k, T(21.7f, 8.08f, 180));
            Props.RoundTable(k, T(20.9f, 3.6f), 0.6f);
            foreach (var a in new[] { 0f, 90f, 180f, 270f })
            {
                var d = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0, Mathf.Cos(a * Mathf.Deg2Rad));
                Props.Chair(k, T(20.9f + d.x * 0.75f, 3.6f + d.z * 0.75f, a + 180f), "fabric_green");
            }
            Props.Sofa(k, T(19.35f, 6.2f, 90), 2.0f, "fabric_grey");
            Props.Bookshelf(k, T(21.5f, 0.32f + 0.18f, 0), 1.6f);
            Props.Plant(k, T(23.9f, 4.0f));
            // Kamer 4
            foreach (var x in new[] { 28.0f, 29.95f })
            {
                Props.DeskPc(k, T(x, 0.32f + 0.38f, 0), 1.6f);
                Props.OfficeChair(k, T(x, 1.55f, 180));
            }
            Props.Copier(k, T(27.5f, 7.4f, 90));
            Props.Cabinet(k, T(30.6f, 5.0f, -90), 1.5f, 1.95f, 0.45f);
            Props.Plant(k, T(30.4f, 7.9f), 0.9f);
            // Kantoor
            foreach (var x in new[] { 32.4f, 34.4f })
            {
                Props.DeskPc(k, T(x, 0.32f + 0.38f, 0), 1.6f);
                Props.OfficeChair(k, T(x, 1.55f, 180));
            }
            Props.DeskPc(k, T(36.4f, 0.32f + 0.38f, 0), 1.4f);
            Props.OfficeChair(k, T(36.4f, 1.55f, 180));
            Props.Sofa(k, T(38.62f, 2.6f, -90), 2.6f, "fabric_blue");
            Props.Cabinet(k, T(32.65f, 3.55f, 0), 2.9f, 1.2f, 0.5f);
            Props.Cabinet(k, T(33.0f, 5.05f, 180), 3.6f, 1.95f, 0.5f);
            Props.Cabinet(k, T(34.55f, 6.05f, 90), 1.5f, 1.5f, 0.5f);
            Props.DeskPc(k, T(35.9f, 7.62f, 180), 1.6f);
            Props.OfficeChair(k, T(35.9f, 6.8f, 0));
            Props.Plant(k, T(38.6f, 7.8f), 1.1f);
            // Vergaderkamer
            Props.Table(k, T(41.3f, 3.8f, 90), 2.4f, 1.1f);
            foreach (var dz in new[] { -0.75f, 0.0f, 0.75f })
            {
                Props.Chair(k, T(40.5f, 3.8f + dz, 90), "fabric_grey");
                Props.Chair(k, T(42.1f, 3.8f + dz, -90), "fabric_grey");
            }
            Props.Plant(k, T(39.9f, 7.8f));
            // Kamer 7
            Props.Bookshelf(k, T(45.4f, 0.32f + 0.18f, 0), 3.4f);
            Props.BoxCarton(k, T(44.2f, 2.2f, 15), new Vector3(0.5f, 0.4f, 0.4f));
            Props.BoxCarton(k, T(46.6f, 2.1f, -10), new Vector3(0.6f, 0.5f, 0.5f));
            Props.Copier(k, T(46.9f, 4.2f, -90));
            Props.Table(k, T(45.6f, 6.0f), 1.6f, 0.8f);
            Props.Chair(k, T(45.2f, 6.62f, 180));
            Props.Chair(k, T(46.0f, 6.62f, 180));
            // Gang
            PBox(0.40f, 8.60f, 1.20f, 9.40f, 0.0f, WALL_H, "plaster", 0, true);
            // (Palen midden in de gang en voor kamer 7 weggehaald op verzoek van Aljan.)
            Props.ParkBench(k, T(10.6f, 12.0f, 180));
            Props.ParkBench(k, T(22.0f, 8.95f, 0));
            Props.Plant(k, T(15.5f, 8.9f), 1.1f);
            Props.Plant(k, T(30.4f, 12.0f), 1.1f);
            Props.Plant(k, T(46.9f, 10.0f), 1.1f);
            Props.CoatRack(k, T(27.5f, 12.0f));
            Props.Bin(k, T(19.2f, 8.85f));
            // Linker kolom
            Props.DeskPc(k, T(0.32f + 0.38f, 12.6f, 90), 1.4f);
            Props.OfficeChair(k, T(1.5f, 12.6f, -90));
            Props.Cabinet(k, T(5.95f, 12.4f, -90), 1.2f, 1.95f, 0.5f);
            Props.Sofa(k, T(0.75f, 15.4f, 90), 2.0f, "fabric_red");
            Props.RoundTable(k, T(2.2f, 15.4f), 0.45f, 0.45f);
            Props.Bookshelf(k, T(0.5f, 18.7f, 90), 2.4f);
            Props.Crate(k, T(4.4f, 19.4f), new Vector3(1.0f, 1.0f, 1.0f));
            Props.BoxCarton(k, T(3.2f, 19.9f, 20), new Vector3(0.6f, 0.5f, 0.5f));
            // Zaal 8
            foreach (var tc in new[] { new Vector2(9.6f, 15.0f), new Vector2(9.6f, 18.0f) })
            {
                Props.Table(k, T(tc.x, tc.y), 2.4f, 1.0f);
                foreach (var dx in new[] { -0.7f, 0.7f })
                {
                    Props.Chair(k, T(tc.x + dx, tc.y - 0.72f, 0), "fabric_red");
                    Props.Chair(k, T(tc.x + dx, tc.y + 0.72f, 180), "fabric_red");
                }
            }
            Props.Kitchen(k, T(9.8f, 12.5f + 0.3f, 0), 2.4f);
            Props.Bookshelf(k, T(14.4f, 19.3f, -90), 1.6f);
            Props.Crate(k, T(12.6f, 16.6f), new Vector3(1.0f, 1.0f, 1.0f));
            Props.Crate(k, T(12.7f, 16.7f, 0, 1.0f), new Vector3(0.7f, 0.6f, 0.7f));
            Props.Plant(k, T(7.1f, 20.0f));
            // Kamer 9: computerlokaal
            foreach (var z in new[] { 14.0f, 15.8f, 17.6f })
            {
                Props.DeskPc(k, T(18.17f, z, -90), 1.4f);
                Props.OfficeChair(k, T(17.35f, z, 90));
            }
            Props.Table(k, T(15.6f, 19.2f), 1.6f, 0.8f);
            Props.Chair(k, T(15.6f, 18.55f, 0));
            // Kamer 10: lounge
            Props.Sofa(k, T(19.35f, 16.5f, 90), 2.2f, "fabric_green");
            Props.Sofa(k, T(21.9f, 15.2f, -90), 1.0f, "fabric_green");
            Props.RoundTable(k, T(20.6f, 16.5f), 0.45f, 0.45f, "wood_dark");
            Props.Plant(k, T(22.2f, 13.0f));
            // Kamer 11
            Props.Table(k, T(24.8f, 16.0f), 1.6f, 0.9f);
            foreach (var dx in new[] { -0.4f, 0.4f })
            {
                Props.Chair(k, T(24.8f + dx, 15.3f, 0));
                Props.Chair(k, T(24.8f + dx, 16.7f, 180));
            }
            Props.Bookshelf(k, T(26.55f, 17.5f, -90), 1.8f);
            Props.Cabinet(k, T(23.8f, 19.76f, 180), 1.6f, 2.2f, 1.4f, "wood_white");
            // Sas
            PBox(27.6f, 17.3f, 30.3f, 18.5f, 0.0f, 0.02f, "carpet", 1);
            Props.ParkBench(k, T(27.4f, 17.6f, 90));
            Props.CoatRack(k, T(30.4f, 15.9f));
        }

        /// <summary>
        /// Schilderijen, borden, klokken, blussers en bordjes. Alles via Hang(): die kijkt of er
        /// op die plek echt een dichte muur zit (geen deur, geen raam, niet in de lucht).
        /// </summary>
        void DecorateWalls()
        {
            var k = _k;
            // [x, z, kijkrichting, hoogte midden, breedte, hoogte, kunst]: één per ruimte
            var pics = new (float x, float z, float yaw, float y, float w, float h, string art)[]
            {
                (3.3f, 8.40f, 180, 1.6f, 1.0f, 0.7f, "art0"),     // kamer 1, zuidmuur
                (12.6f, 8.40f, 180, 1.6f, 1.4f, 0.9f, "art1"),    // grote zaal, zuidmuur tussen de deuren
                (26.75f, 5.8f, -90, 1.6f, 1.0f, 0.7f, "art2"),    // kamer 3, oostmuur
                (43.49f, 5.5f, 90, 1.6f, 0.9f, 0.6f, "art3"),     // kamer 7, westmuur
                (6.59f, 15.6f, 90, 1.6f, 1.2f, 0.8f, "art0"),     // zaal 8, westmuur
                (22.65f, 14.2f, -90, 1.6f, 0.9f, 0.6f, "art1"),   // kamer 10, oostmuur
                (22.99f, 17.0f, 90, 1.6f, 0.9f, 0.6f, "art2"),    // kamer 11, westmuur
                (34.95f, 15.0f, 90, 1.7f, 1.4f, 0.9f, "art3"),    // bar, westmuur
                (3.3f, 16.87f, 180, 1.5f, 0.9f, 0.6f, "art1"),    // linker kolom, lounge
            };
            foreach (var p in pics) Hang(p.x, p.z, p.yaw, p.w, p.y, t => Props.Picture(k, t, p.w, p.h, p.art, "wood_dark"));
            Hang(6.25f, 4.4f, -90, 1.8f, 1.5f, t => Props.Whiteboard(k, t));                  // kamer 1, oostmuur
            Hang(18.55f, 6.6f, -90, 1.4f, 1.5f, t => Props.Whiteboard(k, t, 1.4f, 0.9f));     // grote zaal
            Hang(31.19f, 6.6f, 90, 1.4f, 1.5f, t => Props.Whiteboard(k, t, 1.4f, 0.9f));
            Hang(14.57f, 14.0f, -90, 1.2f, 1.6f, t => Props.Whiteboard(k, t, 1.2f, 0.8f));    // zaal 8
            // Prikborden in de gang, tussen de deuren
            Hang(12.0f, 8.60f, 0, 1.2f, 1.5f, t => Props.NoticeBoard(k, t));
            Hang(22.0f, 12.30f, 180, 1.2f, 1.5f, t => Props.NoticeBoard(k, t));
            Hang(39.5f, 8.60f, 0, 1.2f, 1.5f, t => Props.NoticeBoard(k, t));
            // Tv's
            Hang(39.39f, 3.8f, 90, 1.4f, 1.6f, t => Props.Tv(k, t, 1.4f));     // vergaderkamer
            Hang(6.25f, 15.4f, -90, 1.0f, 1.4f, t => Props.Tv(k, t, 1.0f));
            Hang(22.65f, 16.6f, -90, 1.2f, 1.5f, t => Props.Tv(k, t, 1.2f));
            // Klokken
            foreach (var c in new[] { new Vector3(18.55f, 2.0f, -90), new Vector3(31.0f, 8.60f, 0), new Vector3(43.0f, 10.60f, 0) })
                Hang(c.x, c.y, c.z, 0.35f, 2.4f, t => Props.Clock(k, t));
            // Schakelaars naast de deuren en stopcontacten in de kamers
            foreach (var w in WallsH)
                if (w.Out == 0)
                    foreach (var d in w.Doors)
                    {
                        float dx = d.Mid + (d.Width > 0 ? d.Width : DOOR) / 2f + 0.18f;
                        Hang(dx, d.Side > 0 ? w.A1 : w.A0, d.Side > 0 ? 0f : 180f, 0.1f, 1.25f, t => Props.LightSwitch(k, t));
                    }
            foreach (var r in Rooms)
            {
                float mx = (r.X0 + r.X1) / 2f + 0.9f;
                Hang(mx, r.Z0 < 1f ? 8.40f : 12.50f, r.Z0 < 1f ? 180f : 0f, 0.2f, 0.32f, t => Props.Socket(k, t));
            }
            // Brandblussers
            foreach (var e in new[] { new Vector3(1.5f, 11.30f, 180), new Vector3(21.5f, 12.30f, 180), new Vector3(38.3f, 10.40f, 180), new Vector3(30.85f, 15.0f, -90), new Vector3(43.49f, 7.0f, 90) })
                Hang(e.x, e.y, e.z, 0.3f, 0f, t => Props.Extinguisher(k, t));
            // Nooduitgang-bordjes boven de deuren naar buiten en de kantine
            foreach (var sg in new[] { new Vector3(28.97f, 16.35f, 180), new Vector3(28.97f, 18.90f, 180), new Vector3(51.28f, 15.6f, -90), new Vector3(36.4f, 10.60f, 0) })
                Props.ExitSign(k, T(sg.x, sg.y, sg.z, DOOR_H + 0.25f));
        }

        /// <summary>
        /// Hangt iets aan een muur als daar een dicht stuk muur is van minstens 'width' breed.
        /// (x, z) = punt op het muurvlak (plattegrond), yaw = kant waar het naartoe kijkt.
        /// </summary>
        bool Hang(float x, float z, float yaw, float width, float y, System.Action<Matrix4x4> build)
        {
            bool horizontal = Mathf.Abs(Mathf.Abs(yaw) % 180f) < 1f;
            float face = horizontal ? z : x;
            float along = horizontal ? x : z;
            // Kijkt naar +z/+x (plattegrond) = de a1-kant van die muur.
            bool plus = (horizontal && Mathf.Abs(yaw) < 1f) || (!horizontal && yaw > 0f);
            foreach (var w in _solidWalls)
            {
                if (w.h != horizontal) continue;
                float wf = plus ? w.a1 : w.a0;
                if (Mathf.Abs(wf - face) > 0.03f) continue;
                if (along - width / 2f - 0.1f >= w.b0 && along + width / 2f + 0.1f <= w.b1)
                {
                    build(T(x, z, yaw, y));
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------ licht

        protected override void SetupLighting(Transform root)
        {
            var lights = new GameObject("Lampen").transform;
            lights.SetParent(root, false);
            foreach (var r in Rooms)
                foreach (var l in r.Lamps)
                    AddLamp(lights, U(l.x, l.y, WALL_H - 0.35f), r.Floor != "planks" ? 6.0f : 6.5f);
            AddLamp(lights, U(RoundCenter.x, RoundCenter.y + 0.8f, WALL_H - 0.6f), 4.5f);

            // Zon (buiten, door de ramen). Het dak houdt hem binnen tegen via schaduw.
            var sun = new GameObject("Zon").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.38f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.27f, 0.23f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.12f, 0.10f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.66f, 0.70f);
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 160f;
        }

        static void AddLamp(Transform parent, Vector3 pos, float range)
        {
            var go = new GameObject("Lamp");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = LampColor;
            l.intensity = 2.2f;
            l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
        }
    }
}
