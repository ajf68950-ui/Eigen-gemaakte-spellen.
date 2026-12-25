using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Het soldaatmodel, helemaal in code opgebouwd uit gladde lofts (zoals
    /// character_model.gd): helm (met net), vest, jas met camo, handschoenen,
    /// kniestukken. Bewegende delen hangen aan scharnieren voor een simpele
    /// loop-, hurk-, lig-, leun-, richt- en sterfanimatie. Voeten op y = 0, kijkt naar +Z.
    ///
    /// Maten van lijf en hoofd komen overeen met de hitboxen op de server
    /// (BodyPose.RayHits). Arm-houdingen zijn een GOK; finetunen in Unity.
    /// </summary>
    public class CharacterRig : MonoBehaviour
    {
        public CharacterData Data { get; private set; }
        Transform _hips, _spine, _head, _armL, _armR, _foreL, _foreR, _thighL, _thighR, _shinL, _shinR, _weaponHolder;
        GameObject _weapon;
        string _weaponId;
        float _phase, _speedSmooth, _deathT;
        Vector3 _lastPos;
        readonly List<Renderer> _renderers = new List<Renderer>();

        // Huidige toestand (gezet door Avatar / PlayerController)
        public float Pitch;          // graden, positief = omlaag
        public float Low, Lean;      // houding, zie BodyPose (komt al vloeiend binnen)
        public bool Alive = true, Aiming;
        public float Sit;            // 0..1: op de grond zitten met de benen vooruit (vermisten in Redding)
        public bool Waving;          // alleen zonder wapen: met één arm zwaaien
        public Vector3 Velocity;     // wereld, voor de looppas (anders afgeleid van positie)
        public bool UseMeasuredVelocity = true;

        float _scale = 1f, _width = 1f;

        public static CharacterRig Create(Transform parent, CharacterData data, string weapon)
        {
            var go = new GameObject("Soldaat");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<CharacterRig>();
            rig.Build(data, weapon);
            return rig;
        }

        public void Rebuild(CharacterData data, string weapon)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _renderers.Clear();
            Build(data, weapon);
        }

        Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        void Add(MeshGen g, Transform parent, string name, Material m)
        {
            if (g.Empty) return;
            _renderers.Add(g.Attach(parent, name, m).GetComponent<Renderer>());
        }

        void Build(CharacterData d, string weapon)
        {
            Data = d;
            _scale = new[] { 0.94f, 1f, 1.06f }[d["height"]];
            _width = new[] { 0.9f, 1f, 1.13f }[d["body"]];
            transform.localScale = Vector3.one * _scale;
            float w = _width;

            var skin = MatLib.Solid(d.ColorOf("skin"), 0.35f);
            var hair = MatLib.Solid(d.ColorOf("hair_color"), 0.25f);
            Texture2D camo = d["pattern"] == 0 ? null : TexGen.Camo(d.ColorOf("shirt"), d["pattern"] == 2);
            Texture2D camoPants = d["pattern"] == 0 ? null : TexGen.Camo(d.ColorOf("pants"), d["pattern"] == 2);
            var shirt = MatLib.Solid(camo != null ? Color.white : d.ColorOf("shirt"), 0.12f, 0, camo);
            var pants = MatLib.Solid(camoPants != null ? Color.white : d.ColorOf("pants"), 0.12f, 0, camoPants);
            var boots = MatLib.Solid(new Color(0.12f, 0.1f, 0.08f), 0.35f);
            var gear = MatLib.Solid(Color.Lerp(d.ColorOf("shirt"), new Color(0.15f, 0.15f, 0.13f), 0.6f), 0.15f);
            Color gloveCol = d["gloves"] == 2 ? new Color(0.35f, 0.24f, 0.14f) : new Color(0.08f, 0.08f, 0.08f);
            var gloves = d["gloves"] == 0 ? skin : MatLib.Solid(gloveCol, 0.3f);

            // --- skelet
            _hips = Pivot(transform, "Heup", new Vector3(0, 0.95f, 0));
            _spine = Pivot(_hips, "Rug", new Vector3(0, 0.02f, 0));
            _head = Pivot(_spine, "Hoofd", new Vector3(0, 0.56f, 0.0f));
            _armL = Pivot(_spine, "ArmL", new Vector3(-0.2f * w, 0.47f, 0));
            _armR = Pivot(_spine, "ArmR", new Vector3(0.2f * w, 0.47f, 0));
            _foreL = Pivot(_armL, "OnderarmL", new Vector3(0, -0.29f, 0));
            _foreR = Pivot(_armR, "OnderarmR", new Vector3(0, -0.29f, 0));
            _thighL = Pivot(_hips, "BovenbeenL", new Vector3(-0.1f * w, -0.04f, 0));
            _thighR = Pivot(_hips, "BovenbeenR", new Vector3(0.1f * w, -0.04f, 0));
            _shinL = Pivot(_thighL, "OnderbeenL", new Vector3(0, -0.44f, 0));
            _shinR = Pivot(_thighR, "OnderbeenR", new Vector3(0, -0.44f, 0));
            _weaponHolder = Pivot(_spine, "Wapen", new Vector3(0.13f * w, 0.36f, 0.32f));

            // --- romp
            var g = new MeshGen();
            g.Loft(new[]
            {
                new MeshGen.Ring(0.00f, 0.165f * w, 0.105f), new MeshGen.Ring(0.12f, 0.16f * w, 0.11f),
                new MeshGen.Ring(0.28f, 0.18f * w, 0.12f), new MeshGen.Ring(0.42f, 0.205f * w, 0.125f),
                new MeshGen.Ring(0.50f, 0.19f * w, 0.115f), new MeshGen.Ring(0.55f, 0.08f, 0.07f),
            }, 14);
            Add(g, _spine, "Romp", shirt);
            // bekken
            g = new MeshGen();
            g.Loft(new[] { new MeshGen.Ring(-0.12f, 0.16f * w, 0.105f), new MeshGen.Ring(0.03f, 0.168f * w, 0.108f) }, 14);
            g.Box(new Vector3(0, 0.0f, 0), new Vector3(0.35f * w, 0.05f, 0.23f));   // riem
            Add(g, _hips, "Bekken", pants);

            // --- vest
            if (d["vest"] > 0)
            {
                float extra = d["vest"] == 2 ? 0.04f : 0.025f;
                g = new MeshGen();
                g.Loft(new[]
                {
                    new MeshGen.Ring(0.10f, 0.16f * w + extra, 0.11f + extra), new MeshGen.Ring(0.28f, 0.18f * w + extra, 0.12f + extra),
                    new MeshGen.Ring(0.44f, 0.19f * w + extra * 0.6f, 0.12f + extra), new MeshGen.Ring(0.49f, 0.14f * w, 0.1f),
                }, 14, false, false);
                if (d["vest"] == 1)
                {
                    for (int i = -1; i <= 1; i++)   // magazijnzakjes
                        g.Box(new Vector3(i * 0.075f * w, 0.2f, 0.135f + extra), new Vector3(0.065f, 0.11f, 0.05f));
                    g.Box(new Vector3(0.13f * w, 0.33f, 0.13f + extra), new Vector3(0.06f, 0.07f, 0.04f));   // radio
                }
                else
                {
                    g.Box(new Vector3(0, 0.3f, 0.12f + extra), new Vector3(0.26f * w, 0.24f, 0.03f));   // plaat voor
                    g.Box(new Vector3(0, 0.3f, -0.12f - extra), new Vector3(0.26f * w, 0.24f, 0.03f));  // plaat achter
                    g.Box(new Vector3(0, 0.13f, 0.15f + extra), new Vector3(0.22f * w, 0.07f, 0.04f));
                }
                Add(g, _spine, "Vest", gear);
            }

            // --- hoofd
            g = new MeshGen();
            g.Cyl(new Vector3(0, 0.04f, 0), 0.055f, 0.05f, 0.1f, 10);                       // nek
            g.SpherePart(new Vector3(0, 0.17f, 0.01f), new Vector3(0.093f, 0.118f, 0.108f), 0, 180, 0, 360, 8, 14);
            g.Box(new Vector3(0, 0.16f, 0.118f), new Vector3(0.025f, 0.045f, 0.03f));       // neus
            g.SpherePart(new Vector3(-0.092f, 0.17f, 0.005f), new Vector3(0.015f, 0.03f, 0.022f), 0, 180, 0, 360, 4, 6);  // oren
            g.SpherePart(new Vector3(0.092f, 0.17f, 0.005f), new Vector3(0.015f, 0.03f, 0.022f), 0, 180, 0, 360, 4, 6);
            Add(g, _head, "Hoofd", skin);
            g = new MeshGen();
            g.SpherePart(new Vector3(-0.034f, 0.19f, 0.098f), Vector3.one * 0.011f, 0, 180, 0, 360, 3, 6);
            g.SpherePart(new Vector3(0.034f, 0.19f, 0.098f), Vector3.one * 0.011f, 0, 180, 0, 360, 3, 6);
            g.Box(new Vector3(0, 0.12f, 0.112f), new Vector3(0.04f, 0.008f, 0.01f));        // mond
            Add(g, _head, "Ogen", MatLib.Solid(new Color(0.05f, 0.04f, 0.04f), 0.6f));

            BuildHair(d, hair);
            BuildHeadgear(d, gear);
            BuildFace(d, hair);

            // --- armen
            foreach (var side in new[] { -1, 1 })
            {
                var arm = side < 0 ? _armL : _armR;
                var fore = side < 0 ? _foreL : _foreR;
                g = new MeshGen();
                g.SpherePart(Vector3.zero, new Vector3(0.07f, 0.06f, 0.07f), 0, 180, 0, 360, 5, 10);   // schouder
                g.Loft(new[] { new MeshGen.Ring(0.0f, 0.06f, 0.062f), new MeshGen.Ring(-0.15f, 0.056f, 0.058f), new MeshGen.Ring(-0.3f, 0.048f, 0.05f) }, 10);
                Add(g, arm, "Bovenarm", shirt);
                g = new MeshGen();
                g.Loft(new[] { new MeshGen.Ring(0.0f, 0.048f, 0.05f), new MeshGen.Ring(-0.14f, 0.045f, 0.046f), new MeshGen.Ring(-0.24f, 0.038f, 0.04f) }, 10);
                Add(g, fore, "Onderarm", shirt);
                g = new MeshGen();
                g.Box(new Vector3(0, -0.29f, 0.01f), new Vector3(0.05f, 0.1f, 0.085f));        // hand
                Add(g, fore, "Hand", gloves);
                if (d["gloves"] == 3)
                {
                    g = new MeshGen();
                    g.Box(new Vector3(0, -0.35f, 0.012f), new Vector3(0.045f, 0.035f, 0.08f));   // blote vingers
                    Add(g, fore, "Vingers", skin);
                }
            }

            // --- benen
            foreach (var side in new[] { -1, 1 })
            {
                var thigh = side < 0 ? _thighL : _thighR;
                var shin = side < 0 ? _shinL : _shinR;
                g = new MeshGen();
                g.Loft(new[] { new MeshGen.Ring(0.04f, 0.085f * w, 0.09f), new MeshGen.Ring(-0.2f, 0.075f * w, 0.08f), new MeshGen.Ring(-0.45f, 0.06f, 0.065f) }, 12);
                Add(g, thigh, "Bovenbeen", pants);
                g = new MeshGen();
                g.Loft(new[] { new MeshGen.Ring(0.0f, 0.06f, 0.065f), new MeshGen.Ring(-0.16f, 0.058f, 0.062f), new MeshGen.Ring(-0.34f, 0.048f, 0.05f) }, 12);
                Add(g, shin, "Onderbeen", pants);
                g = new MeshGen();
                g.Loft(new[] { new MeshGen.Ring(-0.3f, 0.055f, 0.06f), new MeshGen.Ring(-0.44f, 0.058f, 0.07f, 0, 0.02f), new MeshGen.Ring(-0.49f, 0.058f, 0.115f, 0, 0.045f) }, 12);
                Add(g, shin, "Laars", boots);
                if (d["kneepads"] == 1)
                {
                    g = new MeshGen();
                    g.SpherePart(new Vector3(0, -0.01f, 0.05f), new Vector3(0.06f, 0.07f, 0.035f), 0, 180, 0, 180, 4, 8);
                    Add(g, shin, "Kniestuk", MatLib.Solid(new Color(0.1f, 0.1f, 0.1f), 0.3f));
                }
            }

            SetWeapon(weapon);
            _lastPos = transform.position;
            ApplyPose(0, 0);
        }

        void BuildHair(CharacterData d, Material hair)
        {
            int h = d["hair"];
            int hg = d["headgear"];
            if (h == 0) return;
            var g = new MeshGen();
            Vector3 c = new Vector3(0, 0.175f, 0.005f);
            switch (h)
            {
                case 1: g.SpherePart(c, new Vector3(0.099f, 0.122f, 0.114f), 0, 72, 0, 360, 5, 14); break;       // kort
                case 2:                                                                                       // stekels
                    g.SpherePart(c, new Vector3(0.098f, 0.12f, 0.112f), 0, 68, 0, 360, 5, 14);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * 40f * Mathf.Deg2Rad;
                        var p = c + new Vector3(Mathf.Cos(a) * 0.05f, 0.1f, Mathf.Sin(a) * 0.05f);
                        g.Cyl(p, 0.022f, 0.002f, 0.06f, 5);
                    }
                    break;
                case 3:                                                                                       // hanenkam
                    g.SpherePart(c, new Vector3(0.096f, 0.12f, 0.111f), 0, 50, 0, 360, 4, 12);
                    g.Box(c + new Vector3(0, 0.12f, -0.01f), new Vector3(0.025f, 0.06f, 0.18f));
                    break;
                case 4:                                                                                       // lang
                    g.SpherePart(c, new Vector3(0.1f, 0.124f, 0.116f), 0, 78, 0, 360, 5, 14);
                    g.SpherePart(c + new Vector3(0, -0.04f, -0.02f), new Vector3(0.1f, 0.15f, 0.1f), 30, 150, 190, 350, 6, 10);
                    break;
                case 5: g.SpherePart(c, new Vector3(0.096f, 0.12f, 0.111f), 0, 70, 0, 360, 5, 14); break;       // millimeter
            }
            // Onder een helm of muts alleen wat haar aan de zijkant laten zien
            if (hg == 1 || hg == 4 || hg == 5) { if (h != 4) return; }
            Add(g, _head, "Haar", h == 5 ? MatLib.Solid(Color.Lerp(Data.ColorOf("hair_color"), Data.ColorOf("skin"), 0.45f), 0.1f) : hair);
        }

        void BuildHeadgear(CharacterData d, Material gear)
        {
            int hg = d["headgear"];
            if (hg == 0) return;
            var g = new MeshGen();
            Vector3 c = new Vector3(0, 0.185f, 0.0f);
            Material mat = gear;
            switch (hg)
            {
                case 1:
                case 5:   // helm (met net)
                    g.SpherePart(c, new Vector3(0.135f, 0.13f, 0.145f), 0, 92, 0, 360, 6, 16);
                    g.Loft(new[] { new MeshGen.Ring(c.y - 0.012f, 0.14f, 0.152f), new MeshGen.Ring(c.y + 0.005f, 0.137f, 0.148f) }, 16, false, false);
                    g.Box(new Vector3(0, 0.07f, 0.06f), new Vector3(0.012f, 0.06f, 0.012f));    // kinband
                    if (hg == 5)
                    {
                        mat = MatLib.Solid(Color.white, 0.05f, 0, TexGen.HelmetNet(Data.ColorOf("shirt")));
                        for (int i = 0; i < 6; i++)   // losse stukjes net/stof
                        {
                            float a = (i * 60f + 20f) * Mathf.Deg2Rad;
                            g.Box(c + new Vector3(Mathf.Cos(a) * 0.12f, 0.06f, Mathf.Sin(a) * 0.12f), new Vector3(0.04f, 0.015f, 0.05f));
                        }
                    }
                    else mat = MatLib.Solid(Color.Lerp(d.ColorOf("shirt"), Color.black, 0.25f), 0.2f);
                    break;
                case 2:   // pet
                    g.SpherePart(c + new Vector3(0, -0.005f, 0), new Vector3(0.105f, 0.1f, 0.118f), 0, 85, 0, 360, 5, 14);
                    g.Box(c + new Vector3(0, -0.01f, 0.15f), new Vector3(0.16f, 0.012f, 0.09f));
                    mat = MatLib.Solid(d.ColorOf("shirt"), 0.1f);
                    break;
                case 3:   // baret
                    g.M = Matrix4x4.TRS(c + new Vector3(-0.02f, 0.035f, 0), Quaternion.Euler(0, 0, 12), Vector3.one);
                    g.SpherePart(Vector3.zero, new Vector3(0.12f, 0.05f, 0.12f), 0, 120, 0, 360, 5, 14);
                    mat = MatLib.Solid(new Color(0.45f, 0.08f, 0.08f), 0.1f);
                    break;
                case 4:   // muts
                    g.SpherePart(c, new Vector3(0.104f, 0.125f, 0.116f), 0, 90, 0, 360, 6, 14);
                    g.Loft(new[] { new MeshGen.Ring(c.y - 0.03f, 0.108f, 0.12f), new MeshGen.Ring(c.y + 0.015f, 0.108f, 0.12f) }, 14, false, false);
                    mat = MatLib.Solid(new Color(0.12f, 0.12f, 0.12f), 0.05f);
                    break;
            }
            Add(g, _head, "Hoofddeksel", mat);
        }

        void BuildFace(CharacterData d, Material hair)
        {
            var g = new MeshGen();
            switch (d["face"])
            {
                case 1: g.Box(new Vector3(0, 0.135f, 0.112f), new Vector3(0.06f, 0.012f, 0.012f)); break;
                case 2: g.SpherePart(new Vector3(0, 0.15f, 0.012f), new Vector3(0.095f, 0.12f, 0.11f), 105, 150, 15, 165, 3, 10); break;
                case 3:
                    g.SpherePart(new Vector3(0, 0.15f, 0.014f), new Vector3(0.097f, 0.125f, 0.113f), 100, 160, 10, 170, 4, 12);
                    g.Box(new Vector3(0, 0.135f, 0.113f), new Vector3(0.06f, 0.014f, 0.014f));
                    break;
            }
            Add(g, _head, "Gezichtshaar", d["face"] == 2 ? MatLib.Solid(Color.Lerp(d.ColorOf("hair_color"), d.ColorOf("skin"), 0.55f), 0.1f) : hair);

            g = new MeshGen();
            if (d["eyewear"] == 1)
            {
                g.Box(new Vector3(-0.035f, 0.19f, 0.107f), new Vector3(0.05f, 0.03f, 0.01f));
                g.Box(new Vector3(0.035f, 0.19f, 0.107f), new Vector3(0.05f, 0.03f, 0.01f));
                g.Box(new Vector3(0, 0.198f, 0.108f), new Vector3(0.12f, 0.008f, 0.008f));
                Add(g, _head, "Bril", MatLib.Solid(new Color(0.03f, 0.03f, 0.04f), 0.9f, 0.3f));
            }
            else if (d["eyewear"] == 2)
            {
                g.Box(new Vector3(0, 0.19f, 0.105f), new Vector3(0.17f, 0.05f, 0.03f));
                g.Loft(new[] { new MeshGen.Ring(0.18f, 0.1f, 0.112f), new MeshGen.Ring(0.2f, 0.1f, 0.112f) }, 14, false, false);
                Add(g, _head, "Stofbril", MatLib.Solid(new Color(0.15f, 0.14f, 0.1f), 0.6f));
            }
        }

        public void SetWeapon(string weapon)
        {
            if (_weaponId == weapon && _weapon != null) return;
            if (_weapon != null) Destroy(_weapon);
            _weaponId = weapon;
            _weapon = null;
            if (string.IsNullOrEmpty(weapon)) return;      // burger: geen wapen
            _weapon = WeaponModels.Build(weapon, _weaponHolder, false);
            foreach (var r in _weapon.GetComponentsInChildren<Renderer>()) _renderers.Add(r);
        }

        /// <summary>Lichaam verbergen (1e persoon) maar schaduw houden.</summary>
        public void SetVisible(bool visible)
        {
            foreach (var r in _renderers)
                if (r != null) r.shadowCastingMode = visible ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

        public void ResetDeath() { _deathT = 0; }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Vector3 vel = Velocity;
            if (UseMeasuredVelocity && dt > 0)
            {
                vel = (transform.position - _lastPos) / dt;
                _lastPos = transform.position;
            }
            vel.y = 0;
            var local = transform.InverseTransformDirection(vel);
            float speed = local.magnitude;
            _speedSmooth = Mathf.Lerp(_speedSmooth, speed, 1f - Mathf.Exp(-10f * dt));
            _deathT = Alive ? 0f : Mathf.Min(1f, _deathT + dt * 2.2f);
            _phase += dt * Mathf.Clamp(_speedSmooth, 0f, 7f) * (Low > 1.5f ? 5f : Low > 0.5f ? 2.6f : 2.0f);
            ApplyPose(_speedSmooth, local.z < -0.3f ? -1f : 1f);
        }

        void ApplyPose(float speed, float dirSign)
        {
            if (_hips == null) return;
            float pr = Mathf.Clamp01(Low - 1f);          // 0 = niet liggen, 1 = plat
            float amount = Mathf.Clamp01(speed / 4.5f) * (1f - pr);
            float s = Mathf.Sin(_phase), c2 = Mathf.Cos(_phase);
            float swing = 32f * amount * dirSign;
            float cr = Mathf.Clamp01(Low) * (1f - pr);
            float up = 1f - pr, lean = new BodyPose(Low, Lean, 0).LeanNow;

            // Heup: zo hoog dat de voorste voet op de grond blijft, onderweg naar liggen op de knieën
            const float thighLen = 0.44f, footLen = 0.49f, kneeRest = 0.075f;
            float down = Mathf.Clamp01(Low), still = 1f - Mathf.Clamp01(speed);    // stil = op één knie, lopend = door de knieën
            float joint = footLen + thighLen * Mathf.Cos(86f * down * Mathf.Deg2Rad);
            joint = Mathf.Lerp(Mathf.Lerp(0.91f, 0.58f, down) - Mathf.Abs(c2) * 0.025f * amount, joint, still * down);
            joint = Mathf.Lerp(joint, 0.16f, Ease(0f, 0.9f, pr));
            _hips.localPosition = new Vector3(0.13f * lean, joint + 0.04f * up, Mathf.Lerp(-0.08f * cr, -0.5f, pr));
            float over = 90f * pr * (1.25f - 0.25f * pr);       // voorover, iets sneller dan de heup zakt
            var hips = Quaternion.Euler(over, 0, -6f * lean);
            _hips.localRotation = hips;

            // Benen: hoeken vanaf recht omlaag, positief = naar achteren
            float onKnee = Mathf.Acos(Mathf.Clamp01((joint - kneeRest) / thighLen)) * Mathf.Rad2Deg;
            float crawl = Mathf.Clamp01(speed / 0.7f) * pr;
            void Leg(Transform thigh, Transform shin, float side, float wave)
            {
                float t = wave * swing, k = t + Mathf.Max(0f, wave) * 45f * amount;
                // Hurken: lopend door beide knieën, stil met links voor en rechts op de knie
                float lowT = Mathf.Lerp(t - 62f, side < 0 ? -86f : onKnee, still), lowK = Mathf.Lerp(k + 43f, side < 0 ? 0f : 100f, still);
                t = Mathf.Lerp(t, lowT, down);
                k = Mathf.Lerp(k, lowK, Mathf.Pow(down, 0.6f));       // voet eerst optillen, dan zakken
                // Liggen: beide knieën op de grond en dan naar achteren schuiven
                t = Mathf.Lerp(t, onKnee, Ease(0f, 0.35f, pr));
                k = Mathf.Lerp(k, 100f, Ease(0f, 0.15f, pr));
                float pull = Mathf.Max(0f, wave) * crawl;             // kruipen: om en om optrekken
                // Leunen: de ene voet blijft staan, de andere stapt opzij
                float spread = side * (2f + 6f * pr + 48f * pull) + (lean * side < 0f ? -2f : 6f) * lean;
                thigh.localRotation = Quaternion.Euler(t - over, 0, spread);
                shin.localRotation = Quaternion.Euler(k - t, 0, -side * 70f * pull);
            }
            Leg(_thighL, _shinL, -1f, -s);
            Leg(_thighR, _shinR, 1f, s);

            // Bovenlijf volgt de kijkrichting omhoog/omlaag (wapen beweegt mee)
            float p = Mathf.Clamp(Pitch, -70f, 70f);
            _spine.localRotation = Quaternion.Euler(0, 0, -18f * lean) * Quaternion.Euler(p * 0.55f * up + 10f * cr * (1f - still) - 17f * pr, 0, 0);
            _head.localRotation = Quaternion.Euler(p * Mathf.Lerp(0.4f, 0.7f, pr) - 71f * pr, 0, 8f * lean);

            if (Sit > 0f) PoseSit(Mathf.SmoothStep(0f, 1f, Sit));
            if (_weapon != null) PoseWeapon(p, pr); else PoseArms(s * swing, cr, pr);

            // Dood: omvallen
            if (_deathT > 0f)
            {
                float t = Mathf.SmoothStep(0, 1, _deathT);
                _hips.localPosition = Vector3.Lerp(_hips.localPosition, new Vector3(0, 0.2f, Mathf.Lerp(-0.3f, -0.5f, pr)), t);
                // Liggend blijf je op je buik liggen, anders val je achterover
                _hips.localRotation = Quaternion.Slerp(hips, pr > 0.5f ? hips * Quaternion.Euler(0, 14f, 0) : Quaternion.Euler(-82f, 0, 12f), t);
                if (pr > 0.5f) _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(-8f, 35f, 0), t);
            }
        }

        void PoseSit(float k)
        {
            _hips.localPosition = Vector3.Lerp(_hips.localPosition, new Vector3(0, 0.13f, -0.05f), k);
            _spine.localRotation = Quaternion.Slerp(_spine.localRotation, Quaternion.Euler(6f, 0, 0), k);
            _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(Waving ? -8f : 16f, 0, 0), k);
            // Links gestrekt, rechts met opgetrokken knie
            _thighL.localRotation = Quaternion.Slerp(_thighL.localRotation, Quaternion.Euler(-86f, 0, -7f), k);
            _shinL.localRotation = Quaternion.Slerp(_shinL.localRotation, Quaternion.Euler(4f, 0, 0), k);
            _thighR.localRotation = Quaternion.Slerp(_thighR.localRotation, Quaternion.Euler(-128f, 0, 8f), k);
            _shinR.localRotation = Quaternion.Slerp(_shinR.localRotation, Quaternion.Euler(96f, 0, 0), k);
        }

        /// <summary>Armen zonder wapen: meezwaaien bij het lopen, op de benen bij zitten en hurken, voor je bij liggen.</summary>
        void PoseArms(float swing, float crouch, float prone)
        {
            float rest = Mathf.Max(crouch, Sit), wave = Mathf.Sin(Time.time * 9f) * 18f;
            float up = Mathf.Lerp(Mathf.Lerp(0f, -38f, rest), -160f, prone), bend = Mathf.Lerp(Mathf.Lerp(-14f, -40f, rest), -35f, prone);
            _armL.localRotation = Quaternion.Euler(up + swing * 0.8f, 0, -5f);
            _foreL.localRotation = Quaternion.Euler(bend, 0, 0);
            _armR.localRotation = Waving && prone < 0.5f ? Quaternion.Euler(-158f, 0, 12f + wave * 0.5f) : Quaternion.Euler(up - swing * 0.8f, 0, 5f);
            _foreR.localRotation = Waving ? Quaternion.Euler(-12f, 0, wave) : Quaternion.Euler(bend, 0, 0);
        }

        static float Ease(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

        /// <summary>Staand hangt het wapen aan de romp, liggend ligt het voor je op de grond. Handen eraan.</summary>
        void PoseWeapon(float pitch, float pr)
        {
            _weaponHolder.localPosition = new Vector3(0.13f * _width, 0.36f + (Aiming ? 0.05f : 0f), 0.32f);
            _weaponHolder.localRotation = Quaternion.identity;
            if (pr > 0f)
            {
                var pos = transform.TransformPoint(new Vector3(0.09f, 0.24f, 0.5f));
                var rot = transform.rotation * Quaternion.Euler(pitch, 0, 0);
                _weaponHolder.SetPositionAndRotation(Vector3.Lerp(_weaponHolder.position, pos, pr), Quaternion.Slerp(_weaponHolder.rotation, rot, pr * 4f));
            }
            // Nooit verder weg dan de linkerhand kan komen
            var gripL = new Vector3(-0.02f, 0f, 0.2f);
            var hand = _weaponHolder.TransformPoint(gripL) - _armL.position;
            float most = 0.57f * _scale;
            if (hand.magnitude > most) _weaponHolder.position -= hand.normalized * (hand.magnitude - most);
            Reach(_armR, _foreR, new Vector3(0f, -0.04f, -0.02f), new Vector3(0.8f, -0.5f, -0.3f));
            Reach(_armL, _foreL, gripL, new Vector3(-0.8f, -0.5f, -0.3f));
        }

        /// <summary>Hand naar een punt op het wapen brengen (twee botten, elleboog naar buiten).</summary>
        void Reach(Transform upper, Transform fore, Vector3 onWeapon, Vector3 elbow)
        {
            const float a = 0.29f, b = 0.29f;     // bovenarm, onderarm tot de hand
            var from = transform.InverseTransformPoint(upper.position);
            var to = transform.InverseTransformPoint(_weaponHolder.TransformPoint(onWeapon)) - from;
            float d = Mathf.Clamp(to.magnitude, 0.05f, a + b - 0.005f);
            var dir = to.normalized;
            var side = Vector3.ProjectOnPlane(elbow, dir).normalized;
            float along = (a * a - b * b + d * d) / (2f * d);
            var joint = dir * along + side * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            upper.rotation = transform.rotation * Quaternion.FromToRotation(Vector3.down, joint);
            fore.rotation = transform.rotation * Quaternion.FromToRotation(Vector3.down, dir * d - joint);
        }
    }

    /// <summary>Texturen die in code gemaakt worden (camo, helmnet).</summary>
    public static class TexGen
    {
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Texture2D Camo(Color baseCol, bool digital)
        {
            string key = "camo" + ColorUtility.ToHtmlStringRGB(baseCol) + digital;
            if (Cache.TryGetValue(key, out var tex) && tex != null) return tex;
            const int n = 128;
            tex = new Texture2D(n, n, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, filterMode = digital ? FilterMode.Point : FilterMode.Bilinear };
            Color dark = Color.Lerp(baseCol, Color.black, 0.45f);
            Color light = Color.Lerp(baseCol, new Color(0.75f, 0.7f, 0.55f), 0.3f);
            Color brown = Color.Lerp(baseCol, new Color(0.3f, 0.22f, 0.14f), 0.5f);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = digital ? Mathf.Floor(x / 4f) * 4f : x, fy = digital ? Mathf.Floor(y / 4f) * 4f : y;
                    float a = Mathf.PerlinNoise(fx * 0.045f + 3.1f, fy * 0.045f + 7.7f);
                    float b = Mathf.PerlinNoise(fx * 0.07f + 13.3f, fy * 0.07f + 1.9f);
                    Color c = baseCol;
                    if (a > 0.58f) c = dark;
                    else if (b > 0.62f) c = brown;
                    else if (a < 0.32f) c = light;
                    float grain = (Mathf.PerlinNoise(x * 0.6f, y * 0.6f) - 0.5f) * 0.06f;
                    px[y * n + x] = new Color(c.r + grain, c.g + grain, c.b + grain);
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            Cache[key] = tex;
            return tex;
        }

        public static Texture2D HelmetNet(Color cloth)
        {
            string key = "net" + ColorUtility.ToHtmlStringRGB(cloth);
            if (Cache.TryGetValue(key, out var tex) && tex != null) return tex;
            const int n = 64;
            tex = new Texture2D(n, n, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat };
            Color shell = Color.Lerp(cloth, Color.black, 0.3f);
            Color net = Color.Lerp(cloth, new Color(0.12f, 0.12f, 0.08f), 0.6f);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool line = ((x + y) % 10 < 2) || ((x - y + 640) % 10 < 2);
                    float noise = Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                    Color c = line ? net : Color.Lerp(shell, cloth, noise * 0.6f);
                    px[y * n + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            Cache[key] = tex;
            return tex;
        }
    }
}
