using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FF
{
    /// <summary>
    /// Kaart van de map: een minimap in een hoek van het scherm (hoek, grootte
    /// en meedraaien instelbaar in Instellingen) en een grote kaart op M
    /// (controller: d-pad omlaag).
    ///
    /// Het kaartplaatje wordt bij het laden van een map één keer "afgetast"
    /// met de botsvormen onder World.Current.Root. Zo werkt het voor elke map,
    /// ook voor maps die in de editor zijn aangepast, zonder extra camera of
    /// render-werk (goed voor de OptiPlex).
    ///
    /// Op de kaart: jijzelf (pijl), je teamgenoten (stip met kijkrichting).
    /// Tegenstanders staan er niet op. Spectators zien iedereen.
    /// </summary>
    public class MapView
    {
        public static readonly string[] CornerNames = { "Rechtsboven", "Linksboven", "Rechtsonder", "Linksonder", "Uit" };
        public static readonly string[] SizeNames = { "Klein", "Middel", "Groot" };
        static readonly float[] SizePx = { 210f, 270f, 340f };

        const float Res = 0.25f;           // meter per pixel van het kaartplaatje
        const float MiniRange = 48f;        // meter van rand tot rand op de minimap
        const float GridCell = 10f;         // vakken op de grote kaart (A1, B2, ...)

        readonly ClientGame _g;
        readonly RectTransform _hudLayer, _bigLayer;

        // Gebakken kaart
        MapBase _bakedFor;
        Texture2D _tex;
        float _minX, _minZ, _w, _h;        // wereldgrenzen (meter)

        // Minimap
        RectTransform _mini, _miniMask, _miniMap, _miniSelf, _north;
        RawImage _miniImg;
        readonly List<Image> _miniDots = new List<Image>();
        int _lastCorner = -1, _lastSize = -1;

        // Grote kaart
        RectTransform _big, _bigMap, _bigGrid;
        RawImage _bigImg;
        Text _bigTitle;
        readonly List<(Image dot, Text name)> _bigDots = new List<(Image, Text)>();
        Image _bigSelf;
        public bool BigOpen { get; private set; }

        static Sprite _dotSprite, _arrowSprite;

        public MapView(ClientGame g, RectTransform hudLayer, RectTransform bigLayer)
        {
            _g = g;
            _hudLayer = hudLayer;
            _bigLayer = bigLayer;
            BuildMini();
            BuildBig();
        }

        /// <summary>Waar de minimap nu staat (voor de HUD-indeling), of null als hij uit staat.</summary>
        public int Corner => Settings.MinimapCorner;
        public float MiniSize => SizePx[Settings.MinimapSize];

        // ================================================================ bakken

        /// <summary>Direct na het laden van een map aanroepen (voordat er spelers staan).</summary>
        public void OnMapLoaded()
        {
            _bakedFor = null;
            EnsureBaked();
        }

        void EnsureBaked()
        {
            var map = World.Current;
            if (map == _bakedFor && (map == null || _tex != null)) return;
            _bakedFor = map;
            if (_tex != null) Object.Destroy(_tex);
            _tex = null;
            if (map == null || map.Root == null) return;
            Bake(map.Root);
            _miniImg.texture = _tex;
            _bigImg.texture = _tex;
            BuildGrid();
            _bigTitle.text = map.DisplayName;
        }

        void Bake(GameObject root)
        {
            var t0 = Time.realtimeSinceStartup;
            Physics.SyncTransforms();

            // Grenzen uit alle botsvormen van de map (grond, muren, hek).
            var cols = root.GetComponentsInChildren<Collider>();
            bool any = false;
            Bounds b = default;
            foreach (var c in cols)
            {
                if (c.isTrigger) continue;
                var cb = c.bounds;
                if (cb.size.x > 400f || cb.size.z > 400f) continue;   // reuzenvloer onder alles: negeren
                if (!any) { b = cb; any = true; } else b.Encapsulate(cb);
            }
            if (!any) b = new Bounds(Vector3.zero, new Vector3(60, 10, 60));
            _minX = b.min.x - 2f; _minZ = b.min.z - 2f;
            _w = b.size.x + 4f; _h = b.size.z + 4f;

            int tw = Mathf.Clamp(Mathf.CeilToInt(_w / Res), 16, 1024);
            int th = Mathf.Clamp(Mathf.CeilToInt(_h / Res), 16, 1024);
            float rx = _w / tw, rz = _h / th;

            var px = new Color32[tw * th];
            var kind = new byte[tw * th];   // 0 leeg, 1 buiten, 2 binnen, 3 meubel, 4 hoog ding, 5 muur
            var floorY = new float[tw * th];
            var half = new Vector3(rx * 0.45f, 0.45f, rz * 0.45f);
            const int mask = Physics.DefaultRaycastLayers;
            var q = QueryTriggerInteraction.Ignore;

            // Ronde 1: wat ligt er onder elk punt (gezien van net onder het plafond)?
            var heights = new Dictionary<int, int>();
            for (int j = 0; j < th; j++)
            {
                float z = _minZ + (j + 0.5f) * rz;
                for (int i = 0; i < tw; i++)
                {
                    float x = _minX + (i + 0.5f) * rx;
                    bool hit = Physics.Raycast(new Vector3(x, 2.6f, z), Vector3.down, out var fh, 2.6f - b.min.y + 1f, mask, q);
                    floorY[j * tw + i] = hit ? fh.point.y : float.NaN;
                    if (hit)
                    {
                        int key = Mathf.RoundToInt(fh.point.y * 10f);
                        heights.TryGetValue(key, out var cnt);
                        heights[key] = cnt + 1;
                    }
                }
            }
            // Vloerniveau = de hoogte die het vaakst voorkomt
            int best = 0, bestKey = 0;
            foreach (var kv in heights) if (kv.Value > best) { best = kv.Value; bestKey = kv.Key; }
            float ground = bestKey / 10f;

            // Ronde 2: indelen
            for (int j = 0; j < th; j++)
            {
                float z = _minZ + (j + 0.5f) * rz;
                for (int i = 0; i < tw; i++)
                {
                    float x = _minX + (i + 0.5f) * rx;
                    float fy = floorY[j * tw + i];
                    byte k;
                    if (Physics.CheckBox(new Vector3(x, ground + 1.45f, z), half, Quaternion.identity, mask, q))
                    {
                        // Iets op borsthoogte: muur (tot het plafond) of hoog ding (auto, kast, hek)
                        bool top = Physics.Raycast(new Vector3(x, ground + 2.85f, z), Vector3.down, out var tp, 2.0f, mask, q);
                        k = top && tp.point.y < ground + 2.6f ? (byte)4 : (byte)5;
                    }
                    else if (float.IsNaN(fy)) k = 0;
                    else if (fy > ground + 0.3f) k = 3;   // tafel, bank, bar
                    else k = Physics.Raycast(new Vector3(x, ground + 1.5f, z), Vector3.up, 6f, mask, q) ? (byte)2 : (byte)1;
                    kind[j * tw + i] = k;
                }
            }

            // Kleuren, met een donkere rand langs muren zodat ze scherp ogen.
            var cEmpty = new Color32(14, 15, 16, 235);
            var cOut = new Color32(52, 62, 48, 235);
            var cIn = new Color32(92, 86, 76, 240);
            var cFurn = new Color32(64, 59, 52, 240);
            var cTall = new Color32(140, 132, 118, 245);
            var cWall = new Color32(226, 220, 205, 255);
            var cEdge = new Color32(20, 20, 20, 255);
            for (int j = 0; j < th; j++)
                for (int i = 0; i < tw; i++)
                {
                    byte k = kind[j * tw + i];
                    Color32 c;
                    switch (k)
                    {
                        case 5: c = cWall; break;
                        case 4: c = cTall; break;
                        case 3: c = cFurn; break;
                        case 2: c = cIn; break;
                        case 1: c = cOut; break;
                        default: c = cEmpty; break;
                    }
                    if (k < 4 && k > 0)
                    {
                        // Naast een muur? Iets donkerder (schaduwrand).
                        bool nearWall = false;
                        for (int dj = -1; dj <= 1 && !nearWall; dj++)
                            for (int di = -1; di <= 1; di++)
                            {
                                int ii = i + di, jj = j + dj;
                                if (ii < 0 || jj < 0 || ii >= tw || jj >= th) continue;
                                if (kind[jj * tw + ii] == 5) { nearWall = true; break; }
                            }
                        if (nearWall) c = Color32.Lerp(c, cEdge, 0.45f);
                    }
                    px[j * tw + i] = c;
                }

            _tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { name = "Kaart", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _tex.SetPixels32(px);
            _tex.Apply(false, true);
            Debug.Log($"[Kaart] {tw}x{th} px voor {_w:0}x{_h:0} m in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms.");
        }

        Vector2 ToMap(Vector3 world, float ppm) => new Vector2((world.x - _minX) * ppm, (world.z - _minZ) * ppm);

        // ================================================================ minimap

        void BuildMini()
        {
            _mini = UiKit.Rect(_hudLayer, "Minimap", Vector2.one, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Panel(_mini, new Color(0, 0, 0, 0.55f));
            _miniMask = UiKit.Rect(_mini, "masker", Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            _miniMask.gameObject.AddComponent<RectMask2D>();
            UiKit.Panel(_miniMask, new Color(0.055f, 0.06f, 0.065f, 0.9f));

            _miniMap = UiKit.Rect(_miniMask, "kaart", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _miniImg = _miniMap.gameObject.AddComponent<RawImage>();
            _miniImg.raycastTarget = false;

            _miniSelf = UiKit.Centered(_miniMask, "ik", new Vector2(22, 22));
            var self = UiKit.Panel(_miniSelf, UiKit.Accent);
            self.sprite = ArrowSprite();
            self.raycastTarget = false;

            var n = UiKit.Centered(_mini, "N", new Vector2(26, 26));
            UiKit.Panel(n, new Color(0, 0, 0, 0.7f)).sprite = DotSprite();
            var nl = UiKit.Label(n, "N", 18, TextAnchor.MiddleCenter, UiKit.Accent, FontStyle.Bold);
            var nr = (RectTransform)nl.transform; nr.anchorMin = Vector2.zero; nr.anchorMax = Vector2.one; nr.offsetMin = nr.offsetMax = Vector2.zero;
            _north = n;
        }

        void PlaceMini()
        {
            int corner = Settings.MinimapCorner, size = Settings.MinimapSize;
            if (corner == _lastCorner && size == _lastSize) return;
            _lastCorner = corner; _lastSize = size;
            if (corner >= 4) return;
            float s = SizePx[size];
            bool right = corner == 0 || corner == 2, top = corner == 0 || corner == 1;
            var a = new Vector2(right ? 1 : 0, top ? 1 : 0);
            _mini.anchorMin = _mini.anchorMax = a;
            _mini.pivot = a;
            // Vrij van FPS-teller (linksboven) en leven/munitie (onder)
            float x = right ? -30f : 30f;
            float y = top ? (corner == 1 ? -56f : -30f) : 150f;
            _mini.anchoredPosition = new Vector2(x, y);
            _mini.sizeDelta = new Vector2(s, s);
        }

        void TickMini(Vector3 pos, float yaw)
        {
            float inner = _miniMask.rect.width;
            float ppm = inner / MiniRange;
            float rot = Settings.MinimapRotate ? yaw : 0f;

            _miniMap.sizeDelta = new Vector2(_w * ppm, _h * ppm);
            _miniMap.pivot = new Vector2((pos.x - _minX) / _w, (pos.z - _minZ) / _h);
            _miniMap.anchoredPosition = Vector2.zero;
            _miniMap.localRotation = Quaternion.Euler(0, 0, rot);
            _miniSelf.localRotation = Quaternion.Euler(0, 0, rot - yaw);

            // Noord-markering op de rand
            float r = _mini.rect.width * 0.5f - 6f;
            float a = rot * Mathf.Deg2Rad;
            _north.anchoredPosition = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * r;

            int used = 0;
            foreach (var av in Visible())
            {
                if (used >= _miniDots.Count)
                {
                    var rt = UiKit.Rect(_miniMap, "stip", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    rt.sizeDelta = new Vector2(16, 16);
                    var img = UiKit.Panel(rt, Color.white);
                    img.raycastTarget = false;
                    _miniDots.Add(img);
                }
                var dot = _miniDots[used++];
                dot.gameObject.SetActive(true);
                dot.sprite = av.Team == _g.MyTeam || _g.MyTeam < 0 ? ArrowSprite() : DotSprite();
                dot.color = UiKit.TeamColor(av.Team);
                var drt = (RectTransform)dot.transform;
                drt.anchoredPosition = ToMap(av.transform.position, ppm);
                drt.localRotation = Quaternion.Euler(0, 0, -av.Yaw);
            }
            void Dot(Vector3 at, Color color)
            {
                if (used >= _miniDots.Count)
                {
                    var rt = UiKit.Rect(_miniMap, "stip", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    rt.sizeDelta = new Vector2(16, 16);
                    var img = UiKit.Panel(rt, Color.white);
                    img.raycastTarget = false;
                    _miniDots.Add(img);
                }
                var dot = _miniDots[used++];
                dot.gameObject.SetActive(true);
                dot.sprite = DotSprite();
                dot.color = color;
                ((RectTransform)dot.transform).anchoredPosition = ToMap(at, ppm);
            }
            // Overdrive: powerups, megahart en zwaar pantser die nu klaarliggen
            if (Modes.Arena && _g.World3D != null)
                foreach (var it in _g.World3D.Items.Values)
                    if (it.Active && Items.IsMajor(it.Kind)) Dot(it.Pos, Items.Get(it.Kind).Color);
            // Teammodi: vlaggen, zones, ophaalpunt en gevonden mensen
            if (Modes.Goals && _g.Goals != null)
                foreach (var goal in _g.Goals.OnMap()) Dot(goal.pos, goal.color);
            for (int i = used; i < _miniDots.Count; i++) _miniDots[i].gameObject.SetActive(false);
        }

        // ================================================================ grote kaart

        void BuildBig()
        {
            _big = UiKit.Fill(_bigLayer, "Grote kaart");
            UiKit.Panel(_big, new Color(0.02f, 0.025f, 0.03f, 0.82f));
            _bigTitle = UiKit.Label(UiKit.Rect(_big, "titel", new Vector2(0, 1), new Vector2(1, 1), new Vector2(60, -80), new Vector2(-60, -20)), "", 36, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);
            StretchText(_bigTitle);
            var help = UiKit.Label(UiKit.Rect(_big, "uitleg", new Vector2(0, 0), new Vector2(1, 0), new Vector2(60, 16), new Vector2(-60, 56)),
                "M / Esc = sluiten   ·   pijl = jij   ·   gekleurde pijlen = je team", 20, TextAnchor.MiddleLeft, UiKit.Muted);
            StretchText(help);

            _bigMap = UiKit.Rect(_big, "kaart", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _bigMap.anchoredPosition = new Vector2(0, -10);
            UiKit.Panel(UiKit.Rect(_bigMap, "rand", Vector2.zero, Vector2.one, new Vector2(-4, -4), new Vector2(4, 4)), new Color(0, 0, 0, 0.8f));
            var imgRt = UiKit.Fill(_bigMap, "plaatje");
            _bigImg = imgRt.gameObject.AddComponent<RawImage>();
            _bigImg.raycastTarget = false;
            _bigGrid = UiKit.Fill(_bigMap, "raster");

            var selfRt = UiKit.Rect(_bigMap, "ik", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            selfRt.sizeDelta = new Vector2(30, 30);
            _bigSelf = UiKit.Panel(selfRt, UiKit.Accent);
            _bigSelf.sprite = ArrowSprite();
            _bigSelf.raycastTarget = false;
            _big.gameObject.SetActive(false);
        }

        static void StretchText(Text t)
        {
            var r = (RectTransform)t.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        /// <summary>Raster met vakken A1, B2, ... zodat je elkaar kunt zeggen waar je bent.</summary>
        void BuildGrid()
        {
            UiKit.Clear(_bigGrid);
            int cols = Mathf.Max(1, Mathf.CeilToInt(_w / GridCell)), rows = Mathf.Max(1, Mathf.CeilToInt(_h / GridCell));
            var line = new Color(1, 1, 1, 0.09f);
            for (int i = 1; i < cols; i++)
            {
                float u = i * GridCell / _w;
                var l = UiKit.Rect(_bigGrid, "v", new Vector2(u, 0), new Vector2(u, 1), new Vector2(-0.5f, 0), new Vector2(0.5f, 0));
                UiKit.Panel(l, line).raycastTarget = false;
            }
            for (int j = 1; j < rows; j++)
            {
                float v = 1f - j * GridCell / _h;   // nummers van boven (noord) naar beneden
                var l = UiKit.Rect(_bigGrid, "h", new Vector2(0, v), new Vector2(1, v), new Vector2(0, -0.5f), new Vector2(0, 0.5f));
                UiKit.Panel(l, line).raycastTarget = false;
            }
            var lc = new Color(1, 1, 1, 0.45f);
            for (int i = 0; i < cols; i++)
            {
                float u = Mathf.Min(1f, (i + 0.5f) * GridCell / _w);
                var t = UiKit.Label(UiKit.Rect(_bigGrid, "kol", new Vector2(u, 1), new Vector2(u, 1), new Vector2(-20, 4), new Vector2(20, 34)), ((char)('A' + i % 26)).ToString(), 20, TextAnchor.MiddleCenter, lc, FontStyle.Bold);
                StretchText(t);
            }
            for (int j = 0; j < rows; j++)
            {
                float v = Mathf.Max(0f, 1f - (j + 0.5f) * GridCell / _h);
                var t = UiKit.Label(UiKit.Rect(_bigGrid, "rij", new Vector2(0, v), new Vector2(0, v), new Vector2(-40, -15), new Vector2(-6, 15)), (j + 1).ToString(), 20, TextAnchor.MiddleRight, lc, FontStyle.Bold);
                StretchText(t);
            }
        }

        public void ToggleBig() => SetBig(!BigOpen);

        public void SetBig(bool open)
        {
            BigOpen = open && _tex != null;
            _big.gameObject.SetActive(BigOpen);
        }

        void TickBig(Vector3 pos, float yaw, bool haveSelf)
        {
            // Passend op het scherm, verhouding behouden
            var area = _big.rect.size - new Vector2(160, 200);
            float ppm = Mathf.Min(area.x / _w, area.y / _h);
            _bigMap.sizeDelta = new Vector2(_w * ppm, _h * ppm);

            _bigSelf.gameObject.SetActive(haveSelf);
            var srt = (RectTransform)_bigSelf.transform;
            srt.anchoredPosition = ToMap(pos, ppm);
            srt.localRotation = Quaternion.Euler(0, 0, -yaw);
            srt.SetAsLastSibling();

            int used = 0;
            void Dot(Vector3 at, float turn, Color color, string text, Sprite sprite)
            {
                if (used >= _bigDots.Count)
                {
                    var rt = UiKit.Rect(_bigMap, "speler", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    rt.sizeDelta = new Vector2(22, 22);
                    var img = UiKit.Panel(rt, Color.white);
                    img.sprite = ArrowSprite();
                    img.raycastTarget = false;
                    var nrt = UiKit.Rect(_bigMap, "naam", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    nrt.sizeDelta = new Vector2(240, 26);
                    var name = UiKit.Label(nrt, "", 17, TextAnchor.MiddleCenter);
                    StretchText(name);
                    name.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
                    _bigDots.Add((img, name));
                }
                var (dot, label) = _bigDots[used++];
                dot.gameObject.SetActive(true);
                label.transform.parent.gameObject.SetActive(true);
                dot.sprite = sprite;
                dot.color = label.color = color;
                label.text = text;
                var p = ToMap(at, ppm);
                var drt = (RectTransform)dot.transform;
                drt.anchoredPosition = p;
                drt.localRotation = Quaternion.Euler(0, 0, -turn);
                ((RectTransform)label.transform.parent).anchoredPosition = p + new Vector2(0, 22);
            }
            foreach (var av in Visible()) Dot(av.transform.position, av.Yaw, UiKit.TeamColor(av.Team), av.Name, ArrowSprite());
            if (Modes.Goals && _g.Goals != null)
                foreach (var goal in _g.Goals.OnMap()) Dot(goal.pos, 0f, goal.color, goal.name, DotSprite());
            for (int i = used; i < _bigDots.Count; i++)
            {
                _bigDots[i].dot.gameObject.SetActive(false);
                _bigDots[i].name.transform.parent.gameObject.SetActive(false);
            }
        }

        // ================================================================ elke frame

        /// <summary>Wie er op de kaart mag: je team, of iedereen als je meekijkt.</summary>
        IEnumerable<Avatar> Visible()
        {
            foreach (var a in _g.Avatars.Values)
            {
                if (a == null || !a.Alive) continue;
                if (a.Id == _g.MyId) continue;
                if (_g.MyTeam >= 0 && (Modes.Arena || a.Team != _g.MyTeam)) continue;
                yield return a;
            }
        }

        /// <param name="hideMini">true als het scorebord of een menu open is.</param>
        public void Tick(bool hideMini)
        {
            EnsureBaked();
            bool ready = _tex != null;

            Vector3 pos; float yaw; bool self;
            if (_g.Player != null) { pos = _g.Player.transform.position; yaw = _g.Player.Yaw; self = true; }
            else if (_g.Cam != null) { pos = _g.Cam.transform.position; yaw = _g.Cam.transform.eulerAngles.y; self = false; }
            else { pos = Vector3.zero; yaw = 0; self = false; }

            if (BigOpen && !ready) SetBig(false);
            if (BigOpen) TickBig(pos, yaw, self);

            PlaceMini();
            bool mini = ready && Settings.MinimapCorner < 4 && !BigOpen && !hideMini;
            _mini.gameObject.SetActive(mini);
            if (mini)
            {
                _miniSelf.gameObject.SetActive(self);
                TickMini(pos, yaw);
            }
        }

        // ================================================================ plaatjes

        static Sprite DotSprite()
        {
            if (_dotSprite != null) return _dotSprite;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - n / 2f + 0.5f, dy = y - n / 2f + 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01(n / 2f - 1f - r) * 255);
                    byte v = r > n / 2f - 4f ? (byte)30 : (byte)255;   // donkere rand
                    px[y * n + x] = new Color32(v, v, v, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return _dotSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Pijl die naar boven wijst (wit, met donkere rand), te kleuren met Image.color.</summary>
        static Sprite ArrowSprite()
        {
            if (_arrowSprite != null) return _arrowSprite;
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            // Driehoek met inkeping: punt boven, twee voeten onder
            Vector2 tip = new Vector2(24, 45), l = new Vector2(7, 4), r = new Vector2(41, 4), notch = new Vector2(24, 15);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(InTri(p, tip, l, notch), InTri(p, tip, notch, r));
                    // d < 0 = binnen; afstand tot rand voor rand en zachte kant
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255);
                    byte v = d > -2.2f ? (byte)25 : (byte)255;
                    px[y * n + x] = new Color32(v, v, v, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return _arrowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Getekende afstand tot een driehoek (negatief = binnen).</summary>
        static float InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float e0 = Edge(p, a, b), e1 = Edge(p, b, c), e2 = Edge(p, c, a);
            // Zorg dat de volgorde niet uitmaakt
            float s = Edge(c, a, b) > 0 ? 1f : -1f;
            return Mathf.Max(-e0 * s, Mathf.Max(-e1 * s, -e2 * s));
        }

        static float Edge(Vector2 p, Vector2 a, Vector2 b)
        {
            var e = b - a;
            return (e.x * (p.y - a.y) - e.y * (p.x - a.x)) / e.magnitude;
        }
    }
}
