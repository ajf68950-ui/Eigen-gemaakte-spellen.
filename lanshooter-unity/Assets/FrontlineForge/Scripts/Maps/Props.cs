using UnityEngine;

namespace FF
{
    /// <summary>
    /// Meubels en spulletjes (overgezet van props.gd). Elke functie krijgt de
    /// bouwdoos en een transform: oorsprong op de vloer, voorkant naar lokaal +Z
    /// (plattegrond-ruimte). Tier 1 = meubels, tier 2 = kleine spulletjes.
    /// </summary>
    public static class Props
    {
        const float TAU = Mathf.PI * 2f;
        static readonly Vector3 GForward = new Vector3(0, 0, -1);   // Godot Vector3.FORWARD
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Matrix4x4 At(Matrix4x4 t, Vector3 p) => t * MapKit.Move(p);

        public static void Table(MapKit k, Matrix4x4 t, float w, float d, float h = 0.75f, string top = "wood", string legs = "metal")
        {
            k.Box(t, V(0, h - 0.02f, 0), V(w, 0.04f, d), top, 1, 0.012f);
            float lx = w / 2f - 0.06f, lz = d / 2f - 0.06f;
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    k.Box(t, V(sx * lx, (h - 0.04f) / 2f, sz * lz), V(0.04f, h - 0.04f, 0.04f), legs, 1);
            k.Box(t, V(0, h - 0.08f, lz), V(w - 0.12f, 0.06f, 0.02f), legs, 2);
            k.Box(t, V(0, h - 0.08f, -lz), V(w - 0.12f, 0.06f, 0.02f), legs, 2);
            k.Collide(At(t, V(0, h / 2f, 0)), V(w, h, d));
        }

        public static void RoundTable(MapKit k, Matrix4x4 t, float r, float h = 0.75f, string top = "wood")
        {
            k.Cyl(t, V(0, h - 0.02f, 0), r, r, 0.04f, top, 1, 20);
            k.Cyl(t, V(0, h / 2f, 0), 0.04f, 0.04f, h - 0.04f, "metal", 1, 8);
            k.Cyl(t, V(0, 0.015f, 0), 0.28f, 0.24f, 0.03f, "metal", 1, 12);
            k.CollideCyl(At(t, V(0, h / 2f, 0)), r, h);
        }

        public static void Chair(MapKit k, Matrix4x4 t, string seat = "wood", string frame = "metal")
        {
            string shell = seat.StartsWith("fabric_") ? seat.Replace("fabric_", "shell_") : seat == "wood_dark" ? "shell_black" : "shell_wood";
            k.Model(t, "chair", 1, "SEAT", shell);
            k.Collide(At(t, V(0, 0.25f, 0)), V(0.44f, 0.5f, 0.42f));
        }

        public static void OfficeChair(MapKit k, Matrix4x4 t, string fabric = "fabric_grey")
        {
            k.Model(t, "officechair", 1, "fabric_grey", fabric);
            k.Collide(At(t, V(0, 0.26f, 0)), V(0.5f, 0.52f, 0.5f));
        }

        public static void DeskPc(MapKit k, Matrix4x4 t, float w = 1.4f, float d = 0.75f)
        {
            k.Box(t, V(0, 0.735f, 0), V(w, 0.03f, d), "wood_white", 1, 0.006f);
            foreach (int sx in new[] { -1, 1 })
                k.Box(t, V(sx * (w / 2f - 0.03f), 0.36f, 0), V(0.03f, 0.72f, d - 0.04f), "plastic", 1);
            k.Box(t, V(0, 0.45f, -d / 2f + 0.03f), V(w - 0.08f, 0.4f, 0.02f), "plastic", 1);
            k.Model(t, "pcset", 2);
            k.Model(At(t, V(w / 2f - 0.2f, 0, -0.08f)), "pctower");
            k.Collide(At(t, V(0, 0.375f, 0)), V(w, 0.75f, d));
        }

        public static void Sofa(MapKit k, Matrix4x4 t, float w, string fabric = "fabric_blue")
        {
            float d = 0.85f;
            k.Box(t, V(0, 0.2f, 0), V(w, 0.26f, d), fabric, 1, 0.03f);
            k.Box(t, V(0, 0.6f, -d / 2f + 0.11f), V(w, 0.6f, 0.22f), fabric, 1, 0.05f);
            foreach (int sx in new[] { -1, 1 })
                k.Box(t, V(sx * (w / 2f - 0.1f), 0.38f, 0f), V(0.2f, 0.36f, d), fabric, 1, 0.05f);
            int cushions = Mathf.Max(1, Mathf.RoundToInt((w - 0.4f) / 0.65f));
            float cw = (w - 0.4f) / cushions;
            for (int i = 0; i < cushions; i++)
            {
                float x = -w / 2f + 0.2f + cw * (i + 0.5f);
                k.Box(t, V(x, 0.39f, 0.05f), V(cw - 0.02f, 0.14f, d - 0.26f), fabric, 1, 0.045f);
                k.Box(t, V(x, 0.66f, -d / 2f + 0.27f), V(cw - 0.04f, 0.4f, 0.14f), fabric, 1, 0.05f);
            }
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    k.Box(t, V(sx * (w / 2f - 0.06f), 0.035f, sz * (d / 2f - 0.06f)), V(0.05f, 0.07f, 0.05f), "black", 2);
            k.Collide(At(t, V(0, 0.4f, 0)), V(w, 0.8f, d));
        }

        public static void Cabinet(MapKit k, Matrix4x4 t, float w, float h, float d = 0.5f, string mat = "wood_white", string top = "")
        {
            k.Box(t, V(0, h / 2f + 0.04f, 0), V(w, h - 0.08f, d), mat, 1);
            k.Box(t, V(0, 0.04f, 0.02f), V(w - 0.04f, 0.08f, d - 0.04f), "trim", 2);
            if (top != "") k.Box(t, V(0, h + 0.02f, 0.02f), V(w + 0.02f, 0.04f, d + 0.04f), top, 1, 0.008f);
            int doors = Mathf.Max(1, Mathf.RoundToInt(w / 0.5f));
            float dw = w / doors;
            for (int i = 0; i < doors; i++)
            {
                float x = -w / 2f + dw * (i + 0.5f);
                k.Box(t, V(x, h / 2f + 0.04f, d / 2f + 0.005f), V(dw - 0.01f, h - 0.1f, 0.018f), mat, 1, 0.004f);
                float hx = x + (dw / 2f - 0.06f) * (i % 2 == 0 ? 1 : -1);
                k.Box(t, V(hx, h < 1.2f ? h * 0.55f + 0.04f : 1.0f, d / 2f + 0.025f), V(0.015f, 0.14f, 0.02f), "chrome", 2);
            }
            k.Collide(At(t, V(0, h / 2f, 0)), V(w, h, d));
        }

        public static void Kitchen(MapKit k, Matrix4x4 t, float w, bool sink = true)
        {
            Cabinet(k, t, w, 0.86f, 0.6f, "wood_white", "granite");
            if (sink)
            {
                k.Box(t, V(-w / 4f, 0.9f, 0f), V(0.5f, 0.02f, 0.4f), "chrome", 2);
                k.Cyl(t, V(-w / 4f, 1.0f, -0.2f), 0.015f, 0.015f, 0.2f, "chrome", 2, 6);
                k.Box(t, V(-w / 4f, 1.1f, -0.12f), V(0.025f, 0.025f, 0.18f), "chrome", 2);
            }
            k.Box(t, V(w / 4f, 1.06f, -0.1f), V(0.22f, 0.32f, 0.26f), "black", 2);
            k.Cyl(t, V(w / 4f, 0.97f, 0f), 0.06f, 0.06f, 0.12f, "bottle_clear", 2, 8);
        }

        public static void Lockers(MapKit k, Matrix4x4 t, int count)
        {
            float w = 0.4f;
            for (int i = 0; i < count; i++)
            {
                float x = -count * w / 2f + w * (i + 0.5f);
                k.Box(t, V(x, 0.95f, 0), V(w - 0.006f, 1.8f, 0.5f), "locker", 1, 0.008f);
                for (int j = 0; j < 4; j++)
                    k.Box(t, V(x, 1.6f + j * 0.03f, 0.252f), V(0.22f, 0.012f, 0.005f), "black", 2);
                k.Box(t, V(x + 0.13f, 1.1f, 0.26f), V(0.02f, 0.1f, 0.02f), "chrome", 2);
            }
            k.Box(t, V(0, 0.025f, 0.02f), V(count * w, 0.05f, 0.46f), "trim", 2);
            k.Collide(At(t, V(0, 0.95f, 0)), V(count * w, 1.9f, 0.5f));
        }

        public static void Bookshelf(MapKit k, Matrix4x4 t, float w, float h = 1.9f, float d = 0.35f)
        {
            string mat = "wood";
            k.Box(t, V(-w / 2f + 0.01f, h / 2f, 0), V(0.02f, h, d), mat, 1);
            k.Box(t, V(w / 2f - 0.01f, h / 2f, 0), V(0.02f, h, d), mat, 1);
            k.Box(t, V(0, h / 2f, -d / 2f + 0.005f), V(w, h, 0.01f), mat, 1);
            int shelves = 5;
            string[] colors = { "poster_a", "poster_b", "poster_c", "poster_d", "red", "black", "paper" };
            for (int s = 0; s < shelves; s++)
            {
                float y = 0.04f + s * (h - 0.06f) / (shelves - 1);
                k.Box(t, V(0, y, 0), V(w - 0.02f, 0.025f, d), mat, 1);
                if (s == shelves - 1) break;
                float x = -w / 2f + 0.04f;
                while (x < w / 2f - 0.12f)
                {
                    if (k.Rand(0, 1) < 0.15f) { x += k.Rand(0.06f, 0.2f); continue; }
                    float bw = k.Rand(0.03f, 0.08f), bh = k.Rand(0.2f, 0.32f);
                    string c = colors[k.RandI(0, colors.Length - 1)];
                    k.Box(t, V(x + bw / 2f, y + 0.012f + bh / 2f, 0.01f), V(bw, bh, d - 0.08f), c, 2);
                    x += bw + 0.004f;
                }
            }
            k.Collide(At(t, V(0, h / 2f, 0)), V(w, h, d));
        }

        public static void Plant(MapKit k, Matrix4x4 t, float s = 1f)
        {
            k.Model(t, "plant", 1, null, null, s * 1.05f);
            k.CollideCyl(At(t, V(0, 0.5f * s, 0)), 0.22f * s, 1.0f * s);
        }

        public static void Toilet(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "toilet");
            k.Collide(At(t, V(0, 0.25f, -0.1f)), V(0.4f, 0.5f, 0.5f));
        }

        public static void Sink(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "sink");
        }

        public static void Picture(MapKit k, Matrix4x4 t, float w, float h, string mat, string frame = "black")
        {
            k.Box(t, V(0, 0, 0.012f), V(w, h, 0.024f), frame, 2);
            k.Box(t, V(0, 0, 0.026f), V(w - 0.06f, h - 0.06f, 0.004f), mat, 2);
        }

        public static void Whiteboard(MapKit k, Matrix4x4 t, float w = 1.8f, float h = 1.0f)
        {
            k.Box(t, V(0, 0, 0.012f), V(w, h, 0.024f), "chrome", 2);
            k.Box(t, V(0, 0, 0.026f), V(w - 0.04f, h - 0.04f, 0.004f), "plastic_white", 2);
            for (int i = 0; i < 5; i++)
            {
                float lw = k.Rand(0.3f, w * 0.6f);
                k.Box(t, V(-w / 2f + 0.15f + lw / 2f, h / 2f - 0.15f - i * 0.12f, 0.029f), V(lw, 0.015f, 0.002f), i % 2 == 1 ? "poster_b" : "black", 2);
            }
            k.Box(t, V(0, -h / 2f - 0.02f, 0.05f), V(w * 0.6f, 0.02f, 0.06f), "chrome", 2);
        }

        public static void NoticeBoard(MapKit k, Matrix4x4 t, float w = 1.2f, float h = 0.8f)
        {
            k.Box(t, V(0, 0, 0.015f), V(w, h, 0.03f), "wood", 2);
            k.Box(t, V(0, 0, 0.031f), V(w - 0.06f, h - 0.06f, 0.004f), "cork", 2);
            string[] papers = { "paper", "poster_a", "paper", "poster_d", "paper", "poster_b" };
            for (int i = 0; i < 6; i++)
            {
                float x = k.Rand(-w / 2f + 0.15f, w / 2f - 0.15f);
                float y = k.Rand(-h / 2f + 0.15f, h / 2f - 0.15f);
                var pt = t * MapKit.Move(V(x, y, 0.035f + i * 0.001f)) * MapKit.Rot(GForward, k.Rand(-0.15f, 0.15f));
                k.Box(pt, Vector3.zero, V(0.18f, 0.24f, 0.002f), papers[i], 2);
            }
        }

        public static void Extinguisher(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "extinguisher", 2);
        }

        public static void ExitSign(MapKit k, Matrix4x4 t)
        {
            k.Box(t, V(0, 0, 0.03f), V(0.36f, 0.14f, 0.06f), "plastic_white", 2);
            k.Box(t, V(0, 0, 0.061f), V(0.32f, 0.1f, 0.004f), "sign_green", 2);
        }

        public static void Radiator(MapKit k, Matrix4x4 t, float w)
        {
            k.Model(t, w > 1.0f ? "radiator12" : "radiator8", 2, null, null, 1f);
        }

        public static void Clock(MapKit k, Matrix4x4 t)
        {
            var r = MapKit.Rot(Vector3.right, Mathf.PI / 2f);
            k.Cyl(t * r, V(0, 0.02f, 0), 0.16f, 0.16f, 0.04f, "black", 2, 16);
            k.Cyl(t * r, V(0, 0.041f, 0), 0.14f, 0.14f, 0.003f, "plastic_white", 2, 16);
            k.Box(t, V(0, 0.04f, 0.045f), V(0.012f, 0.1f, 0.003f), "black", 2);
            k.Box(t * MapKit.Rot(GForward, 1.1f), V(0.03f, 0, 0.046f), V(0.008f, 0.12f, 0.003f), "black", 2);
        }

        public static void Bin(MapKit k, Matrix4x4 t)
        {
            k.Cyl(t, V(0, 0.22f, 0), 0.15f, 0.17f, 0.44f, "metal", 2, 10, false, false);
            k.Cyl(t, V(0, 0.01f, 0), 0.15f, 0.15f, 0.02f, "metal", 2, 10);
        }

        public static void CoatRack(MapKit k, Matrix4x4 t)
        {
            k.Cyl(t, V(0, 0.9f, 0), 0.02f, 0.02f, 1.8f, "wood_dark", 1, 8);
            k.Cyl(t, V(0, 0.02f, 0), 0.25f, 0.25f, 0.04f, "wood_dark", 1, 12);
            for (int i = 0; i < 4; i++)
            {
                float a = TAU * i / 4f;
                k.Box(t * MapKit.Move(V(0, 1.72f, 0)) * MapKit.Rot(Vector3.up, a), V(0, 0, 0.08f), V(0.02f, 0.02f, 0.16f), "wood_dark", 2);
            }
            k.Box(t, V(0.1f, 1.35f, 0.05f), V(0.12f, 0.7f, 0.3f), "fabric_red", 2);
            k.CollideCyl(At(t, V(0, 0.9f, 0)), 0.12f, 1.8f);
        }

        public static void Stool(MapKit k, Matrix4x4 t, float h = 0.75f, string seat = "leather")
        {
            k.Model(t, "stool", 1, "leather", seat, 1f, h / 0.75f);
            k.CollideCyl(At(t, V(0, h / 2f, 0)), 0.18f, h);
        }

        public static void HighTable(MapKit k, Matrix4x4 t) => RoundTable(k, t, 0.38f, 1.1f, "wood_dark");

        public static void Crate(MapKit k, Matrix4x4 t, Vector3 s)
        {
            k.Box(t, V(0, s.y / 2f, 0), s - V(0.04f, 0.04f, 0.04f), "wood_dark", 1, 0.01f, true);
            foreach (float y in new[] { 0.15f, 0.5f, 0.85f })
                foreach (int side in new[] { -1, 1 })
                {
                    k.Box(t, V(0, s.y * y, side * s.z / 2f), V(s.x, 0.1f * s.y, 0.03f), "wood", 1);
                    k.Box(t, V(side * s.x / 2f, s.y * y, 0), V(0.03f, 0.1f * s.y, s.z), "wood", 1);
                }
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    k.Box(t, V(sx * (s.x / 2f - 0.03f), s.y / 2f, sz * (s.z / 2f - 0.03f)), V(0.07f, s.y, 0.07f), "wood", 1);
        }

        public static void BoxCarton(MapKit k, Matrix4x4 t, Vector3 s)
        {
            k.Box(t, V(0, s.y / 2f, 0), s, "cork", 1, 0.01f, true);
            k.Box(t, V(0, s.y + 0.001f, 0), V(0.06f, 0.002f, s.z + 0.002f), "poster_a", 2);
        }

        public static void Keg(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "keg");
            k.CollideCyl(At(t, V(0, 0.3f, 0)), 0.2f, 0.6f);
        }

        public static void Bottle(MapKit k, Matrix4x4 t, Vector3 pos, string mat)
        {
            k.Model(At(t, pos), mat == "bottle_green" ? "bottle_g" : mat == "bottle_brown" ? "bottle_b" : "bottle_c", 2);
        }

        public static void BottleShelf(MapKit k, Matrix4x4 t, float w)
        {
            string[] mats = { "bottle_green", "bottle_brown", "bottle_clear" };
            for (int level = 0; level < 3; level++)
            {
                float y = 1.1f + level * 0.42f;
                k.Box(t, V(0, y, 0.13f), V(w, 0.03f, 0.26f), "wood_dark", 1);
                float x = -w / 2f + 0.08f;
                while (x < w / 2f - 0.06f)
                {
                    Bottle(k, t, V(x, y + 0.015f, 0.13f), mats[k.RandI(0, 2)]);
                    x += k.Rand(0.09f, 0.14f);
                }
            }
            k.Box(t, V(0, 1.7f, 0.005f), V(w, 1.4f, 0.01f), "chrome", 2);
        }

        public static void Fridge(MapKit k, Matrix4x4 t)
        {
            k.Box(t, V(0, 0.9f, 0), V(0.6f, 1.8f, 0.62f), "chrome", 1, 0.02f, true);
            k.Box(t, V(0, 1.2f, 0.315f), V(0.58f, 0.01f, 0.01f), "black", 2);
            k.Box(t, V(0.24f, 1.45f, 0.33f), V(0.025f, 0.4f, 0.03f), "black", 2);
            k.Box(t, V(0.24f, 0.8f, 0.33f), V(0.025f, 0.4f, 0.03f), "black", 2);
        }

        public static void Tv(MapKit k, Matrix4x4 t, float w = 1.2f)
        {
            k.Box(t, V(0, 0, 0.04f), V(w, w * 0.58f, 0.05f), "black", 2);
            k.Box(t, V(0, 0, 0.066f), V(w - 0.04f, w * 0.58f - 0.04f, 0.003f), "screen", 2);
        }

        public static void Copier(MapKit k, Matrix4x4 t)
        {
            k.Box(t, V(0, 0.45f, 0), V(0.6f, 0.9f, 0.6f), "plastic_white", 1, 0.03f, true);
            k.Box(t, V(0, 0.92f, -0.05f), V(0.58f, 0.06f, 0.5f), "plastic", 2);
            k.Box(t, V(0.18f, 0.95f, 0.24f), V(0.16f, 0.03f, 0.08f), "screen", 2);
            foreach (float y in new[] { 0.2f, 0.45f })
                k.Box(t, V(0, y, 0.305f), V(0.5f, 0.008f, 0.01f), "black", 2);
        }

        public static void CeilingPanel(MapKit k, Matrix4x4 t, float ceilingY)
        {
            k.Box(t, V(0, ceilingY - 0.01f, 0), V(0.62f, 0.02f, 0.62f), "chrome", 2);
            k.Box(t, V(0, ceilingY - 0.022f, 0), V(0.56f, 0.004f, 0.56f), "lamp", 0);
        }

        public static void Pendant(MapKit k, Matrix4x4 t, float ceilingY, float drop = 0.9f)
        {
            k.Cyl(t, V(0, ceilingY - drop / 2f, 0), 0.004f, 0.004f, drop, "black", 2, 4);
            k.Cyl(t, V(0, ceilingY - 0.012f, 0), 0.05f, 0.045f, 0.024f, "black", 2, 10);
            k.Model(At(t, V(0, ceilingY - drop, 0)), "pendant");
        }

        public static void Tree(MapKit k, Matrix4x4 t, float h = 6f)
        {
            int kind = Mathf.Abs(Mathf.RoundToInt(h * 7f + t.GetColumn(3).x * 3f)) % 3;
            k.Model(t, "tree" + kind, 0, null, null, h / 6f);
            k.CollideCyl(At(t, V(0, h * 0.3f, 0)), 0.18f, h * 0.6f);
        }

        public static void Hedge(MapKit k, Matrix4x4 t, float length, float h = 1.2f)
        {
            k.Box(t, V(0, h / 2f, 0), V(length, h, 0.8f), "leaves_dark", 1, 0.25f, true);
        }

        public static void ParkBench(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "parkbench");
            k.Collide(At(t, V(0, 0.4f, 0)), V(1.6f, 0.8f, 0.5f));
        }

        public static void LampPost(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "lamppost");
            k.CollideCyl(At(t, V(0, 1.8f, 0)), 0.06f, 3.6f);
        }

        public static void BikeRack(MapKit k, Matrix4x4 t, int count = 3)
        {
            for (int i = 0; i < count; i++)
            {
                float x = -count * 0.35f + i * 0.7f + 0.35f;
                var bt = t * MapKit.Move(V(x, 0, 0));
                foreach (float wz in new[] { -0.5f, 0.5f })
                {
                    var wheel = MapKit.Move(V(0, 0.33f, wz)) * MapKit.Rot(GForward, Mathf.PI / 2f);
                    k.Cyl(bt * wheel, Vector3.zero, 0.33f, 0.33f, 0.04f, "black", 2, 14);
                }
                k.Box(bt, V(0, 0.55f, 0), V(0.04f, 0.04f, 0.95f), i % 2 == 1 ? "red" : "locker", 2);
                k.Box(bt, V(0, 0.75f, -0.25f), V(0.06f, 0.04f, 0.22f), "black", 2);
                k.Box(bt, V(0, 0.9f, 0.42f), V(0.5f, 0.03f, 0.03f), "chrome", 2);
            }
            k.Box(t, V(0, 0.15f, 0), V(count * 0.7f, 0.04f, 0.08f), "metal", 1);
        }

        // ------------------------------------------------------------ buiten (luchtfoto)

        static Matrix4x4 Wheel(float x, float y, float z) => MapKit.Move(V(x, y, z)) * MapKit.Rot(GForward, Mathf.PI / 2f);

        /// <summary>Auto (voorkant naar +Z). Lengte ~4,3 m. Goede dekking.</summary>
        public static void Car(MapKit k, Matrix4x4 t, string paint = "car_grey")
        {
            k.Model(t, "car", 1, "PAINT", paint);
            // Dezelfde botsvorm als eerst (dekking blijft gelijk), plus het dak zodat kogels daar ook stoppen
            k.Collide(At(t, V(0, 0.55f, 0)), V(1.78f, 0.62f, 4.15f));
            k.Collide(At(t, V(0, 1.15f, -0.45f)), V(1.45f, 0.58f, 2.3f));
        }

        /// <summary>Bestelbus (voorkant naar +Z). Lengte ~5 m.</summary>
        public static void Van(MapKit k, Matrix4x4 t, string paint = "car_white")
        {
            k.Model(t, "van", 1, "PAINT", paint);
            k.Collide(At(t, V(0, 1.2f, -0.6f)), V(1.95f, 1.9f, 3.8f));
            k.Collide(At(t, V(0, 0.75f, 1.9f)), V(1.9f, 1.0f, 1.2f));
        }

        /// <summary>Schuur met golfplaat en een dichte garagedeur (voorkant naar +Z).</summary>
        public static void Shed(MapKit k, Matrix4x4 t, float w, float d, float h, string wall = "corrugated")
        {
            k.Box(t, V(0, h / 2f, 0), V(w, h, d), wall, 0, 0f, true);
            k.Box(t, V(0, h + 0.06f, 0), V(w + 0.4f, 0.12f, d + 0.4f), "metal", 0, 0.02f);
            k.Box(t, V(0, 0.1f, 0), V(w + 0.02f, 0.2f, d + 0.02f), "trim", 1);
            float dw = Mathf.Min(3.0f, w * 0.6f);
            float dh = Mathf.Min(2.6f, h - 0.3f);
            k.Box(t, V(0, dh / 2f, d / 2f + 0.03f), V(dw, dh, 0.05f), "door", 1);
            for (int i = 0; i < 8; i++)
                k.Box(t, V(0, 0.3f + i * 0.3f, d / 2f + 0.06f), V(dw - 0.05f, 0.02f, 0.02f), "trim", 2);
        }

        /// <summary>Container / witte opslagunit.</summary>
        public static void Container(MapKit k, Matrix4x4 t, float w = 6.0f, float d = 2.45f, float h = 2.6f)
        {
            k.Box(t, V(0, h / 2f, 0), V(w, h, d), "plastic_white", 0, 0.03f, true);
            int n = (int)(w / 0.3f);
            for (int i = 0; i < n; i++)
            {
                float x = -w / 2f + 0.15f + i * 0.3f;
                k.Box(t, V(x, h / 2f, d / 2f + 0.02f), V(0.12f, h - 0.2f, 0.04f), "plastic_white", 2);
                k.Box(t, V(x, h / 2f, -d / 2f - 0.02f), V(0.12f, h - 0.2f, 0.04f), "plastic_white", 2);
            }
        }

        /// <summary>Zeecontainer van golfstaal, lengte langs X, deuren naar +X. Goede dekking.</summary>
        public static void SeaContainer(MapKit k, Matrix4x4 t, string paint = "container_blue", float w = 6.06f, float d = 2.44f, float h = 2.59f)
        {
            k.Collide(At(t, V(0, h / 2f, 0)), V(w, h, d));
            foreach (int sz in new[] { -1, 1 })
            {
                int n = (int)((w - 0.3f) / 0.28f);
                float step = (w - 0.3f) / n;
                k.Box(t, V(0, h / 2f, sz * (d / 2f - 0.05f)), V(w - 0.2f, h - 0.2f, 0.03f), paint, 0);
                for (int i = 0; i < n; i++)
                    k.Box(t, V(-w / 2f + 0.15f + step * (i + 0.5f), h / 2f, sz * (d / 2f - 0.03f)), V(step * 0.52f, h - 0.24f, 0.045f), paint, 1, 0.017f);
                foreach (float y in new[] { 0.08f, h - 0.07f }) k.Box(t, V(0, y, sz * (d / 2f - 0.04f)), V(w, 0.15f, 0.08f), paint, 1, 0.012f);
                foreach (int sx in new[] { -1, 1 })
                {
                    k.Box(t, V(sx * (w / 2f - 0.06f), h / 2f, sz * (d / 2f - 0.06f)), V(0.12f, h, 0.12f), paint, 1, 0.012f);
                    foreach (float y in new[] { 0.06f, h - 0.06f }) k.Box(t, V(sx * (w / 2f - 0.08f), y, sz * (d / 2f - 0.07f)), V(0.18f, 0.125f, 0.165f), "metal", 2, 0.01f);
                }
                // Deuren met sluitstangen
                k.Box(t, V(w / 2f - 0.04f, h / 2f, sz * d * 0.235f), V(0.05f, h - 0.3f, d * 0.45f), paint, 1, 0.01f);
                foreach (float o in new[] { 0.13f, 0.36f })
                {
                    k.Cyl(t, V(w / 2f + 0.015f, h / 2f, sz * d * o), 0.017f, 0.017f, h - 0.3f, "metal", 2, 6);
                    k.Box(t, V(w / 2f + 0.03f, 1.0f, sz * d * o + 0.08f), V(0.02f, 0.03f, 0.2f), "metal", 2);
                }
            }
            k.Box(t, V(-w / 2f + 0.05f, h / 2f, 0), V(0.03f, h - 0.2f, d - 0.2f), paint, 0);
            k.Box(t, V(0, h - 0.03f, 0), V(w - 0.1f, 0.04f, d - 0.1f), paint, 0);
            k.Box(t, V(0, 0.12f, 0), V(w - 0.1f, 0.06f, d - 0.1f), "trim", 1);
        }

        /// <summary>Betonnen wegafzetting (jersey), lengte langs X, 0,85 m hoog.</summary>
        public static void Barrier(MapKit k, Matrix4x4 t, float w = 2f)
        {
            k.Box(t, V(0, 0.09f, 0), V(w, 0.18f, 0.56f), "concrete", 1, 0.02f);
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(t * MapKit.Move(V(0, 0.26f, s * 0.135f)) * MapKit.Rot(Vector3.right, -s * 0.62f), Vector3.zero, V(w - 0.004f, 0.27f, 0.16f), "concrete", 1, 0.015f);
                k.Box(t * MapKit.Move(V(0, 0.58f, s * 0.06f)) * MapKit.Rot(Vector3.right, -s * 0.09f), Vector3.zero, V(w - 0.008f, 0.54f, 0.12f), "concrete", 1, 0.02f);
            }
            k.Collide(At(t, V(0, 0.425f, 0)), V(w, 0.85f, 0.42f));
        }

        // ------------------------------------------------ dekking met ronde vormen

        /// <summary>Muur van zandzakken langs X, 2,4 m lang. Laag = 1,05 m (gehurkt eroverheen schieten), hoog = 2,05 m (staand volledig gedekt).</summary>
        public static void Sandbags(MapKit k, Matrix4x4 t, bool high = false)
        {
            k.Model(t, high ? "bags_high" : "bags_low");
            float h = high ? 2.04f : 1.05f;
            k.Collide(At(t, V(0, (h - 0.3f) / 2f, 0)), V(2.4f, h - 0.3f, 0.38f));
            k.Collide(At(t, V(0, h - 0.15f, 0)), V(1.95f, 0.3f, 0.36f));   // bovenste rijen zijn korter
        }

        /// <summary>Halfronde zandzakkenmuur, 1,5 m hoog (gehurkt gedekt, staand eroverheen kijken); de bolle kant wijst naar +Z.</summary>
        public static void SandbagArc(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "bags_arc");
            const float arc = 1.9f, r = 3.4f / arc;
            for (int i = 0; i < 6; i++)
            {
                float a = arc * ((i + 0.5f) / 6f - 0.5f);
                bool end = i == 0 || i == 5;
                float h = end ? 1.2f : 1.48f;
                k.Collide(At(t, V(r * Mathf.Sin(a), h / 2f, r * Mathf.Cos(a) - r)) * MapKit.Rot(Vector3.up, a), V(0.62f, h, 0.36f));
            }
        }

        /// <summary>Hoge betonnen keerwanden naast elkaar langs X, elk 1,2 m breed en 2,4 m hoog.</summary>
        public static void TWall(MapKit k, Matrix4x4 t, int count = 2)
        {
            for (int i = 0; i < count; i++) k.Model(At(t, V((i - (count - 1) / 2f) * 1.2f, 0, 0)), "twall");
            float w = count * 1.2f;
            k.Collide(At(t, V(0, 1.2f, 0)), V(w, 2.4f, 0.22f));
            k.Collide(At(t, V(0, 0.1f, 0)), V(w, 0.2f, 0.86f));
        }

        /// <summary>Betonnen rioolbuis langs X, 2,4 m lang en 1,6 m hoog. Liggend kun je erdoorheen, vanaf schaal 1,25 ook gehurkt.</summary>
        public static void Pipe(MapKit k, Matrix4x4 t, float s = 1f)
        {
            k.Model(t, "pipe", 1, null, null, s);
            for (int i = 0; i < 12; i++)
                k.Collide(At(t, V(0, 0.8f * s, 0)) * MapKit.Rot(Vector3.right, i * Mathf.PI / 6f) * MapKit.Move(V(0, 0.735f * s, 0)), V(2.4f, 0.13f, 0.42f) * s);
        }

        /// <summary>Houten kabelhaspel op zijn kant, 1,5 m hoog, as langs Z.</summary>
        public static void CableReel(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "reel");
            for (int i = 0; i < 3; i++)   // drie gedraaide blokken benaderen de ronding
                k.Collide(At(t, V(0, 0.75f, 0)) * MapKit.Rot(Vector3.forward, i * Mathf.PI / 6f), V(1.3f, 0.74f, 0.9f));
            k.Collide(At(t, V(0, 0.75f, 0)), V(0.7f, 1.46f, 0.9f));
        }

        public static void Drum(MapKit k, Matrix4x4 t, bool red = false)
        {
            k.Model(t, red ? "drum_b" : "drum_a");
            k.CollideCyl(At(t, V(0, 0.44f, 0)), 0.3f, 0.88f);
        }

        /// <summary>Volle bouwzak, ongeveer 0,95 x 0,95 x 1,05 m.</summary>
        public static void BigBag(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "bigbag");
            k.Collide(At(t, V(0, 0.52f, 0)), V(0.92f, 1.04f, 0.92f));
        }

        /// <summary>Oude bakstenen muur langs X, 6 m lang en 2,4 m hoog, met kijkgat en afgebrokkelde uiteinden.</summary>
        public static void RuinWall(MapKit k, Matrix4x4 t)
        {
            k.Model(t, "ruinwall");
            k.Collide(At(t, V(0, 0.42f, 0)), V(6f, 0.84f, 0.36f));
            k.Collide(At(t, V(-1.85f, 1.61f, 0)), V(1.7f, 1.54f, 0.36f));      // links van het kijkgat
            k.Collide(At(t, V(-0.5f, 0.98f, 0)), V(1.0f, 0.28f, 0.36f));       // onder het kijkgat (tot 1,12 m)
            k.Collide(At(t, V(-0.5f, 2.1f, 0)), V(1.0f, 0.56f, 0.36f));        // erboven (vanaf 1,82 m)
            k.Collide(At(t, V(0.5f, 1.61f, 0)), V(1.0f, 1.54f, 0.36f));
            k.Collide(At(t, V(1.55f, 1.35f, 0)), V(1.1f, 1.02f, 0.36f));
        }

        public static void Pallet(MapKit k, Matrix4x4 t)
        {
            for (int i = 0; i < 7; i++) k.Box(t, V(0, 0.133f, -0.36f + i * 0.12f), V(1.2f, 0.022f, 0.095f), "wood", 1, 0.004f);
            foreach (float x in new[] { -0.54f, 0f, 0.54f })
            {
                k.Box(t, V(x, 0.111f, 0), V(0.1f, 0.022f, 0.8f), "wood", 1, 0.004f);
                foreach (float z in new[] { -0.35f, 0f, 0.35f }) k.Box(t, V(x, 0.06f, z), V(0.1f, 0.08f, 0.1f), "wood_dark", 2);
            }
        }

        /// <summary>Struik (los), radius ~r.</summary>
        public static void Bush(MapKit k, Matrix4x4 t, float r = 1.0f)
        {
            int kind = Mathf.Abs(Mathf.RoundToInt(r * 31f + t.GetColumn(3).x * 5f)) % 3;
            k.Model(t, "bush" + kind, 1, null, null, r);
            k.CollideCyl(At(t, V(0, r * 0.75f, 0)), r * 0.8f, r * 1.5f);
        }

        /// <summary>Pol gras (alleen beeld).</summary>
        public static void GrassTuft(MapKit k, Matrix4x4 t, float s = 1f) => k.Model(t, "grass" + k.RandI(0, 2), 2, null, null, s);

        public static void LightSwitch(MapKit k, Matrix4x4 t) => k.Model(t, "lightswitch", 2);
        public static void Socket(MapKit k, Matrix4x4 t) => k.Model(t, "socket", 2);

        /// <summary>Hek (lengte langs lokale X): palen, liggers en dunne spijlen.</summary>
        public static void Fence(MapKit k, Matrix4x4 t, float length, float h = 2.0f)
        {
            int posts = Mathf.CeilToInt(length / 2.5f);
            for (int i = 0; i <= posts; i++)
            {
                float x = -length / 2f + length * i / posts;
                k.Cyl(t, V(x, h / 2f, 0), 0.04f, 0.04f, h, "car_grey", 1, 6);
            }
            foreach (float y in new[] { 0.1f, h / 2f, h - 0.05f })
                k.Box(t, V(0, y, 0), V(length, 0.04f, 0.04f), "car_grey", 1);
            int bars = (int)(length / 0.25f);
            for (int i = 0; i < bars; i++)
                k.Box(t, V(-length / 2f + 0.125f + i * 0.25f, h / 2f, 0), V(0.012f, h - 0.15f, 0.012f), "car_grey", 1);
            k.Collide(At(t, V(0, h, 0)), V(length, h * 2f, 0.2f));
        }

        /// <summary>Fietsenstalling met (teal) dak, lengte langs X, open naar +Z.</summary>
        public static void BikeShelter(MapKit k, Matrix4x4 t, float length = 7.0f)
        {
            int n = (int)(length / 2.3f) + 1;
            for (int i = 0; i < n; i++)
            {
                float x = -length / 2f + length * i / (n - 1);
                k.Cyl(t, V(x, 1.1f, -0.9f), 0.05f, 0.05f, 2.2f, "metal", 1, 8, true);
            }
            k.Box(t, V(0, 2.25f, -0.2f), V(length + 0.3f, 0.08f, 2.0f), "teal", 1, 0.02f);
            k.Box(t, V(0, 1.1f, -1.0f), V(length, 2.2f, 0.03f), "glass", 1);
            string[] bikes = { "bike_a", "bike_b", "bike_a", "bike_c" };
            for (int i = 0; i < (int)(length / 0.8f); i++)
            {
                float x = -length / 2f + 0.4f + i * 0.8f;
                // Beugel om de fiets tegenaan te zetten
                k.Cyl(t, V(x, 0.4f, -0.55f), 0.02f, 0.02f, 0.8f, "metal", 2, 8);
                k.Cyl(t, V(x, 0.4f, 0.05f), 0.02f, 0.02f, 0.8f, "metal", 2, 8);
                k.Box(t, V(x, 0.8f, -0.25f), V(0.04f, 0.04f, 0.64f), "metal", 2, 0.01f);
                if (k.Rand(0, 1) < 0.7f)
                    k.Model(At(t, V(x + 0.09f, 0, -0.15f)) * MapKit.Rot(Vector3.up, k.Rand(-0.06f, 0.06f)) * MapKit.Rot(new Vector3(0, 0, 1), 0.08f), bikes[i % 4], 1);
            }
        }
    }
}
