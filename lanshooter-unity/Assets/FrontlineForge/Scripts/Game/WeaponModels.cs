using UnityEngine;

namespace FF
{
    /// <summary>
    /// Wapenmodellen in code (zoals weapon_view.gd): ontvanger, loop, kolf,
    /// magazijn, vizier/kijker. Handgreep op de oorsprong, loop naar +Z.
    /// Elk model heeft een kind "Monding" voor het mondingsvuur.
    /// </summary>
    public static class WeaponModels
    {
        public static GameObject Build(string id, Transform parent, bool firstPerson)
        {
            var root = new GameObject("Wapen_" + id);
            root.transform.SetParent(parent, false);
            var metal = MatLib.Solid(new Color(0.09f, 0.09f, 0.1f), 0.45f, 0.6f);
            var polymer = MatLib.Solid(new Color(0.14f, 0.14f, 0.13f), 0.2f);
            var tan = MatLib.Solid(new Color(0.42f, 0.36f, 0.26f), 0.15f);
            var wood = MatLib.Get("wood_dark");
            var glass = MatLib.Solid(new Color(0.15f, 0.25f, 0.3f), 0.95f, 0.2f);
            var mMetal = new MeshGen(); var mPoly = new MeshGen(); var mAccent = new MeshGen(); var mGlass = new MeshGen(); var mDot = new MeshGen();
            float muzzleZ = 0.5f;
            Material accent = tan;

            switch (id)
            {
                case "smg":
                    mMetal.Box(new Vector3(0, 0.05f, 0.1f), new Vector3(0.05f, 0.07f, 0.3f));
                    mMetal.CylZ(new Vector3(0, 0.06f, 0.33f), 0.014f, 0.16f);
                    mMetal.CylZ(new Vector3(0, 0.06f, 0.42f), 0.022f, 0.05f);
                    mPoly.Box(new Vector3(0, -0.03f, 0.0f), new Vector3(0.035f, 0.1f, 0.045f));          // greep
                    mPoly.Box(new Vector3(0, -0.06f, 0.12f), new Vector3(0.03f, 0.15f, 0.04f));          // magazijn
                    mPoly.Box(new Vector3(0, 0.04f, -0.14f), new Vector3(0.025f, 0.03f, 0.18f));         // kolf
                    mPoly.Box(new Vector3(0, 0.02f, -0.23f), new Vector3(0.035f, 0.08f, 0.03f));
                    // Open vizier: achtervizier met keep + korrel, toppen op ooghoogte 0.125
                    mMetal.Box(new Vector3(0, 0.095f, 0.08f), new Vector3(0.03f, 0.02f, 0.03f));         // voet achter
                    mMetal.Box(new Vector3(-0.012f, 0.115f, 0.08f), new Vector3(0.008f, 0.02f, 0.008f));  // keep links
                    mMetal.Box(new Vector3(0.012f, 0.115f, 0.08f), new Vector3(0.008f, 0.02f, 0.008f));   // keep rechts
                    mMetal.Box(new Vector3(0, 0.1f, 0.4f), new Vector3(0.004f, 0.05f, 0.004f));          // korrel
                    accent = polymer;
                    muzzleZ = 0.45f;
                    break;
                case "sniper":
                    mMetal.Box(new Vector3(0, 0.05f, 0.08f), new Vector3(0.055f, 0.07f, 0.34f));
                    mMetal.CylZ(new Vector3(0, 0.06f, 0.55f), 0.014f, 0.62f);
                    mMetal.CylZ(new Vector3(0, 0.06f, 0.87f), 0.022f, 0.07f);
                    mAccent.Box(new Vector3(0, 0.03f, 0.35f), new Vector3(0.06f, 0.06f, 0.36f));         // voorschacht
                    mAccent.Box(new Vector3(0, 0.02f, -0.2f), new Vector3(0.05f, 0.1f, 0.32f));          // kolf
                    mAccent.Box(new Vector3(0, -0.04f, 0.0f), new Vector3(0.04f, 0.1f, 0.05f));
                    mPoly.Box(new Vector3(0, -0.04f, 0.14f), new Vector3(0.035f, 0.07f, 0.07f));         // magazijn
                    mMetal.CylZ(new Vector3(0, 0.13f, 0.12f), 0.026f, 0.32f, 12);                       // kijker
                    mMetal.CylZ(new Vector3(0, 0.13f, 0.3f), 0.034f, 0.06f, 12);
                    mMetal.CylZ(new Vector3(0, 0.13f, -0.05f), 0.03f, 0.05f, 12);
                    mMetal.Box(new Vector3(0, 0.095f, 0.12f), new Vector3(0.02f, 0.03f, 0.1f));
                    mGlass.CylZ(new Vector3(0, 0.13f, 0.335f), 0.03f, 0.005f, 12);
                    accent = wood;
                    muzzleZ = 0.92f;
                    break;
                case "pistol":
                    mMetal.Box(new Vector3(0, 0.06f, 0.06f), new Vector3(0.032f, 0.035f, 0.19f));        // slede
                    mPoly.Box(new Vector3(0, 0.025f, 0.05f), new Vector3(0.03f, 0.03f, 0.16f));
                    mPoly.Box(new Vector3(0, -0.03f, -0.0f), new Vector3(0.032f, 0.1f, 0.045f));         // greep
                    mMetal.Box(new Vector3(0, 0.082f, 0.14f), new Vector3(0.006f, 0.01f, 0.006f));
                    accent = polymer;
                    muzzleZ = 0.16f;
                    break;
                case "shotgun":   // Donderbus: dikke dubbele loop
                    mMetal.Box(new Vector3(0, 0.05f, 0.06f), new Vector3(0.06f, 0.075f, 0.24f));
                    mMetal.CylZ(new Vector3(-0.018f, 0.065f, 0.4f), 0.019f, 0.46f);
                    mMetal.CylZ(new Vector3(0.018f, 0.065f, 0.4f), 0.019f, 0.46f);
                    mMetal.Box(new Vector3(0, 0.065f, 0.61f), new Vector3(0.085f, 0.05f, 0.03f));
                    mAccent.Box(new Vector3(0, 0.03f, 0.34f), new Vector3(0.07f, 0.05f, 0.2f));          // pomp
                    mAccent.Box(new Vector3(0, 0.02f, -0.18f), new Vector3(0.045f, 0.09f, 0.26f));       // kolf
                    mAccent.Box(new Vector3(0, -0.035f, 0.0f), new Vector3(0.04f, 0.1f, 0.05f));
                    mPoly.Box(new Vector3(0, 0.1f, 0.08f), new Vector3(0.012f, 0.012f, 0.16f));
                    mDot.Box(new Vector3(0, 0.1f, 0.6f), new Vector3(0.006f, 0.006f, 0.006f));
                    accent = wood;
                    muzzleZ = 0.65f;
                    break;
                case "rocket":   // Hamer: korte dikke buis
                    mPoly.CylZ(new Vector3(0, 0.07f, 0.16f), 0.062f, 0.74f, 14);
                    mMetal.CylZ(new Vector3(0, 0.07f, 0.54f), 0.075f, 0.06f, 14);
                    mMetal.CylZ(new Vector3(0, 0.07f, -0.2f), 0.074f, 0.07f, 14);
                    mAccent.CylZ(new Vector3(0, 0.07f, 0.3f), 0.067f, 0.12f, 14);
                    mPoly.Box(new Vector3(0, -0.04f, 0.0f), new Vector3(0.04f, 0.12f, 0.05f));
                    mPoly.Box(new Vector3(0, -0.03f, 0.3f), new Vector3(0.035f, 0.1f, 0.04f));
                    mMetal.Box(new Vector3(-0.07f, 0.12f, 0.12f), new Vector3(0.03f, 0.06f, 0.1f));      // richtkastje
                    mDot.Box(new Vector3(-0.07f, 0.13f, 0.066f), new Vector3(0.015f, 0.015f, 0.004f));
                    accent = MatLib.Solid(new Color(0.65f, 0.16f, 0.08f), 0.3f);
                    muzzleZ = 0.6f;
                    break;
                default:   // rifle
                    mMetal.Box(new Vector3(0, 0.05f, 0.08f), new Vector3(0.05f, 0.07f, 0.3f));           // ontvanger
                    mMetal.CylZ(new Vector3(0, 0.06f, 0.42f), 0.013f, 0.3f);                            // loop
                    mMetal.CylZ(new Vector3(0, 0.06f, 0.58f), 0.02f, 0.05f);                            // vlamdemper
                    mAccent.Box(new Vector3(0, 0.055f, 0.33f), new Vector3(0.055f, 0.06f, 0.2f));        // handkap
                    mPoly.Box(new Vector3(0, -0.03f, 0.0f), new Vector3(0.035f, 0.1f, 0.045f));          // greep
                    mPoly.Box(new Vector3(0, -0.06f, 0.13f), new Vector3(0.03f, 0.14f, 0.06f));          // magazijn
                    mAccent.Box(new Vector3(0, 0.035f, -0.18f), new Vector3(0.04f, 0.08f, 0.22f));       // kolf
                    mMetal.Box(new Vector3(0, 0.1f, 0.08f), new Vector3(0.02f, 0.025f, 0.14f));          // rail
                    // Red dot: open frame met een lichtpunt in het midden, zodat je er bij
                    // het richten doorheen kijkt (oogpunt = hoogte 0.125, zie ads in PlayerController).
                    mMetal.Box(new Vector3(0, 0.1135f, 0.06f), new Vector3(0.024f, 0.003f, 0.05f));     // voet
                    mMetal.Box(new Vector3(-0.0165f, 0.126f, 0.06f), new Vector3(0.003f, 0.028f, 0.05f)); // zijkant links
                    mMetal.Box(new Vector3(0.0165f, 0.126f, 0.06f), new Vector3(0.003f, 0.028f, 0.05f));  // zijkant rechts
                    mMetal.Box(new Vector3(0, 0.1415f, 0.06f), new Vector3(0.036f, 0.003f, 0.05f));     // kap
                    mDot.Box(new Vector3(0, 0.125f, 0.085f), new Vector3(0.0018f, 0.0018f, 0.0005f));  // rode stip
                    muzzleZ = 0.62f;
                    break;
            }
            Attach(mMetal, root.transform, "metaal", metal, firstPerson);
            Attach(mPoly, root.transform, "kunststof", polymer, firstPerson);
            Attach(mAccent, root.transform, "accent", accent, firstPerson);
            Attach(mGlass, root.transform, "glas", glass, firstPerson);
            Attach(mDot, root.transform, "stip", MatLib.Glow(new Color(1f, 0.12f, 0.08f)), firstPerson);

            var muzzle = new GameObject("Monding").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0, 0.06f, muzzleZ);
            return root;
        }

        static void Attach(MeshGen g, Transform parent, string name, Material m, bool firstPerson)
        {
            if (g.Empty) return;
            var go = g.Attach(parent, name, m, !firstPerson);
            if (firstPerson) go.layer = parent.gameObject.layer;
        }

        /// <summary>Mondingsvuur: ster van platte vlakjes + kort licht.</summary>
        public static GameObject MuzzleFlash(Transform muzzle)
        {
            var go = new GameObject("Mondingsvuur");
            go.transform.SetParent(muzzle, false);
            var g = new MeshGen();
            for (int i = 0; i < 3; i++)
            {
                g.M = Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 60f));
                g.Box(new Vector3(0, 0, 0.06f), new Vector3(0.11f, 0.012f, 0.14f));
            }
            g.M = Matrix4x4.identity;
            g.Box(new Vector3(0, 0, 0.02f), new Vector3(0.05f, 0.05f, 0.05f));
            var r = g.Attach(go.transform, "vlam", MatLib.Glow(new Color(1f, 0.75f, 0.35f)), false);
            r.layer = muzzle.gameObject.layer;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.7f, 0.4f);
            light.range = 6f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
            go.SetActive(false);
            return go;
        }
    }
}
