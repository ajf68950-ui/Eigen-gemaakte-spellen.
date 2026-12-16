using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Materialen voor maps, karakters en wapens (URP Lit). Sjabloon-materialen
    /// staan in Resources/FFMaterials (gemaakt door "Frontline Forge > Project
    /// opzetten"), zodat de juiste shader-varianten in de build zitten.
    /// Tabel is overgenomen uit de Godot-versie (map_kit.gd):
    /// textuur, meters per herhaling, kleur, ruwheid, normal-sterkte.
    /// </summary>
    public static class MatLib
    {
        struct Def
        {
            public string Tex; public float Tile; public Color Col; public float Rough; public float Normal;
            public float Metal; public bool Glass; public Color Emission; public bool NoShadow;
            public Def(string tex, float tile, Color col, float rough, float normal, float metal = 0f)
            { Tex = tex; Tile = tile; Col = col; Rough = rough; Normal = normal; Metal = metal; Glass = false; Emission = Color.black; NoShadow = false; }
        }

        static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        static readonly Dictionary<string, Def> Defs = new Dictionary<string, Def>
        {
            ["plaster"] = new Def("plaster", 2.0f, C(1, 1, 1), 0.92f, 0.4f),
            ["plaster_warm"] = new Def("plaster", 2.0f, C(1.0f, 0.93f, 0.84f), 0.92f, 0.4f),
            ["plaster_green"] = new Def("plaster", 2.0f, C(0.80f, 0.90f, 0.82f), 0.92f, 0.4f),
            ["brick"] = new Def("brick", 1.8f, C(1, 1, 1), 0.95f, 1.0f),
            ["tiles_corridor"] = new Def("tiles_corridor", 1.2f, C(1, 1, 1), 0.55f, 0.8f),
            ["tiles_toilet"] = new Def("tiles_toilet", 1.2f, C(1, 1, 1), 0.35f, 0.8f),
            ["tiles_wall"] = new Def("tiles_toilet", 1.2f, C(0.92f, 0.97f, 1.0f), 0.3f, 0.6f),
            ["pavement"] = new Def("pavement", 1.2f, C(1, 1, 1), 0.9f, 1.0f),
            ["planks"] = new Def("planks", 2.4f, C(1, 1, 1), 0.6f, 0.8f),
            ["vinyl"] = new Def("vinyl", 2.0f, C(1, 1, 1), 0.7f, 0.3f),
            ["carpet"] = new Def("carpet", 1.0f, C(1, 1, 1), 1.0f, 0.6f),
            ["ceiling"] = new Def("ceiling", 1.2f, C(1, 1, 1), 0.85f, 0.6f),
            ["gravel"] = new Def("gravel", 2.0f, C(1, 1, 1), 1.0f, 0.8f),
            ["asphalt"] = new Def("asphalt", 3.0f, C(1, 1, 1), 0.85f, 0.6f),
            ["corrugated"] = new Def("corrugated", 2.0f, C(1, 1, 1), 0.5f, 1.0f, 0.4f),
            ["corrugated_blue"] = new Def("corrugated", 2.0f, C(0.55f, 0.65f, 0.95f), 0.5f, 1.0f, 0.4f),
            ["car_white"] = new Def("", 1, C(0.90f, 0.90f, 0.92f), 0.25f, 0, 0.3f),
            ["car_grey"] = new Def("", 1, C(0.42f, 0.44f, 0.47f), 0.25f, 0, 0.5f),
            ["car_black"] = new Def("", 1, C(0.08f, 0.08f, 0.09f), 0.25f, 0, 0.5f),
            ["car_red"] = new Def("", 1, C(0.55f, 0.06f, 0.05f), 0.25f, 0, 0.4f),
            ["teal"] = new Def("", 1, C(0.20f, 0.55f, 0.52f), 0.5f, 0),
            ["line_white"] = new Def("", 1, C(0.88f, 0.88f, 0.85f), 0.8f, 0),
            ["grass"] = new Def("grass", 3.0f, C(1, 1, 1), 1.0f, 0.6f),
            ["wood"] = new Def("wood", 1.0f, C(1, 1, 1), 0.6f, 0.3f),
            ["wood_dark"] = new Def("wood_dark", 1.0f, C(1, 1, 1), 0.55f, 0.3f),
            ["wood_white"] = new Def("plaster", 1.0f, C(1.08f, 1.08f, 1.06f), 0.45f, 0.1f),
            ["fabric_blue"] = new Def("fabric", 0.5f, C(0.30f, 0.38f, 0.55f), 1.0f, 0.5f),
            ["fabric_red"] = new Def("fabric", 0.5f, C(0.60f, 0.20f, 0.18f), 1.0f, 0.5f),
            ["fabric_grey"] = new Def("fabric", 0.5f, C(0.42f, 0.43f, 0.45f), 1.0f, 0.5f),
            ["fabric_green"] = new Def("fabric", 0.5f, C(0.30f, 0.45f, 0.32f), 1.0f, 0.5f),
            ["leather"] = new Def("fabric", 0.5f, C(0.18f, 0.12f, 0.09f), 0.5f, 0.2f),
            ["granite"] = new Def("granite", 1.0f, C(1, 1, 1), 0.25f, 0f),
            ["metal"] = new Def("metal", 1.0f, C(1, 1, 1), 0.35f, 0f, 0.7f),
            ["leaves"] = new Def("leaves", 1.0f, C(1, 1, 1), 0.9f, 1.0f),
            ["leaves_dark"] = new Def("leaves", 1.0f, C(0.7f, 0.8f, 0.7f), 0.9f, 1.0f),
            ["bark"] = new Def("wood_dark", 0.6f, C(0.9f, 0.85f, 0.8f), 1.0f, 0.5f),
            ["trim"] = new Def("", 1, C(0.22f, 0.23f, 0.25f), 0.6f, 0),
            ["frame"] = new Def("", 1, C(0.92f, 0.92f, 0.90f), 0.45f, 0),
            ["door"] = new Def("", 1, C(0.72f, 0.74f, 0.76f), 0.5f, 0),
            ["door_wood"] = new Def("wood", 1.0f, C(1.1f, 1.05f, 1.0f), 0.5f, 0.2f),
            ["black"] = new Def("", 1, C(0.06f, 0.06f, 0.07f), 0.4f, 0),
            ["plastic"] = new Def("", 1, C(0.16f, 0.17f, 0.19f), 0.5f, 0),
            ["plastic_white"] = new Def("", 1, C(0.85f, 0.86f, 0.87f), 0.4f, 0),
            ["chrome"] = new Def("", 1, C(0.80f, 0.81f, 0.83f), 0.15f, 0, 0.9f),
            ["locker"] = new Def("", 1, C(0.30f, 0.40f, 0.52f), 0.45f, 0, 0.4f),
            ["ceramic"] = new Def("", 1, C(0.95f, 0.95f, 0.96f), 0.12f, 0),
            ["red"] = new Def("", 1, C(0.75f, 0.08f, 0.06f), 0.35f, 0),
            ["terracotta"] = new Def("", 1, C(0.62f, 0.32f, 0.20f), 0.9f, 0),
            ["soil"] = new Def("", 1, C(0.20f, 0.14f, 0.10f), 1.0f, 0),
            ["cork"] = new Def("granite", 0.6f, C(2.6f, 1.9f, 1.2f), 1.0f, 0),
            ["paper"] = new Def("", 1, C(0.95f, 0.95f, 0.92f), 0.9f, 0),
            ["poster_a"] = new Def("", 1, C(0.85f, 0.55f, 0.15f), 0.8f, 0),
            ["poster_b"] = new Def("", 1, C(0.20f, 0.45f, 0.70f), 0.8f, 0),
            ["poster_c"] = new Def("", 1, C(0.55f, 0.25f, 0.50f), 0.8f, 0),
            ["poster_d"] = new Def("", 1, C(0.30f, 0.60f, 0.35f), 0.8f, 0),
            ["mirror"] = new Def("", 1, C(0.72f, 0.78f, 0.82f), 0.08f, 0, 0.2f),
            ["bottle_green"] = new Def("", 1, C(0.10f, 0.35f, 0.15f), 0.1f, 0),
            ["bottle_brown"] = new Def("", 1, C(0.35f, 0.18f, 0.05f), 0.1f, 0),
            ["bottle_clear"] = new Def("", 1, C(0.70f, 0.80f, 0.82f), 0.1f, 0),
            ["art0"] = new Def("art0", 1, C(1, 1, 1), 0.7f, 0),
            ["art1"] = new Def("art1", 1, C(1, 1, 1), 0.7f, 0),
            ["art2"] = new Def("art2", 1, C(1, 1, 1), 0.7f, 0),
            ["art3"] = new Def("art3", 1, C(1, 1, 1), 0.7f, 0),
            ["glass"] = new Def("", 1, C(0.70f, 0.85f, 0.95f, 0.25f), 0.05f, 0) { Glass = true, NoShadow = true },
            ["screen"] = new Def("", 1, C(0.05f, 0.08f, 0.12f), 0.2f, 0) { Emission = C(0.20f, 0.35f, 0.55f), NoShadow = true },
            ["sign_green"] = new Def("", 1, C(0.10f, 0.60f, 0.25f), 0.5f, 0) { Emission = C(0.10f, 0.80f, 0.30f), NoShadow = true },
            ["lamp"] = new Def("", 1, C(1.0f, 0.95f, 0.85f), 0.5f, 0) { Emission = C(1.0f, 0.92f, 0.75f) * 2.5f, NoShadow = true },
        };

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static Material _lit, _litNormal, _litEmissive, _glass, _unlit;

        static Material Template(ref Material slot, string name, string shader)
        {
            if (slot != null) return slot;
            slot = Resources.Load<Material>("FFMaterials/" + name);
            if (slot == null)
            {
                // Setup nog niet gedraaid: in de editor werkt Shader.Find nog wel.
                var sh = Shader.Find(shader) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                slot = new Material(sh);
                Debug.LogWarning("[MatLib] Sjabloon " + name + " ontbreekt. Draai 'Frontline Forge > Project opzetten'.");
            }
            return slot;
        }

        public static Material Lit => Template(ref _lit, "_lit", "Universal Render Pipeline/Lit");
        public static Material LitNormal => Template(ref _litNormal, "_lit_normal", "Universal Render Pipeline/Lit");
        public static Material LitEmissive => Template(ref _litEmissive, "_lit_emissive", "Universal Render Pipeline/Lit");
        public static Material GlassTemplate => Template(ref _glass, "_glass", "Universal Render Pipeline/Lit");
        public static Material UnlitTemplate => Template(ref _unlit, "_unlit", "Universal Render Pipeline/Unlit");

        public static bool Has(string name) => Defs.ContainsKey(name);
        public static float Tile(string name) => Defs.TryGetValue(name, out var d) ? d.Tile : 1f;
        public static bool IsTextured(string name) => Defs.TryGetValue(name, out var d) && d.Tex != "";
        public static bool IsArt(string name) => name.StartsWith("art");
        public static bool CastsShadow(string name) => !(Defs.TryGetValue(name, out var d) && d.NoShadow);

        /// <summary>Materiaal uit de tabel (gedeeld, niet aanpassen).</summary>
        public static Material Get(string name)
        {
            if (Cache.TryGetValue(name, out var m)) return m;
            if (!Defs.TryGetValue(name, out var d)) d = new Def("", 1, Color.magenta, 0.5f, 0);
            Texture2D tex = d.Tex != "" ? Resources.Load<Texture2D>("FFTextures/" + d.Tex) : null;
            Texture2D nrm = d.Tex != "" && d.Normal > 0 ? Resources.Load<Texture2D>("FFTextures/" + d.Tex + "_n") : null;

            Material baseMat = d.Glass ? GlassTemplate : d.Emission.maxColorComponent > 0 ? LitEmissive : nrm != null ? LitNormal : Lit;
            m = new Material(baseMat) { name = "FF_" + name };
            m.SetColor("_BaseColor", d.Col);
            m.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
            m.SetFloat("_Smoothness", 1f - d.Rough);
            m.SetFloat("_Metallic", d.Metal);
            if (nrm != null)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", d.Normal);
                m.EnableKeyword("_NORMALMAP");
            }
            else if (!d.Glass && d.Emission.maxColorComponent <= 0)
            {
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
            }
            if (d.Emission.maxColorComponent > 0)
            {
                m.SetColor("_EmissionColor", d.Emission);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            Cache[name] = m;
            return m;
        }

        static readonly Dictionary<(long, Texture2D), Material> ColorCache = new Dictionary<(long, Texture2D), Material>();

        /// <summary>Effen kleur (karakters, wapens). Gedeeld per kleur.</summary>
        public static Material Solid(Color c, float smoothness = 0.3f, float metallic = 0f, Texture2D tex = null)
        {
            // Sleutel = kleur + glans + metaal + textuur (GetInstanceID mag niet meer in Unity 6.7)
            var key = (((long)(c.r * 255) << 40) ^ ((long)(c.g * 255) << 32) ^ ((long)(c.b * 255) << 24) ^
                       ((long)(smoothness * 100) << 16) ^ ((long)(metallic * 100) << 8), tex);
            if (ColorCache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Lit) { name = "FF_solid" };
            m.SetColor("_BaseColor", c);
            m.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            ColorCache[key] = m;
            return m;
        }

        /// <summary>Gloeiend, zonder licht (mondingsvuur, kogelsporen).</summary>
        public static Material Glow(Color c)
        {
            var m = new Material(UnlitTemplate) { name = "FF_glow" };
            m.SetColor("_BaseColor", c);
            return m;
        }
    }
}
