using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace FF
{
    /// <summary>
    /// Alles op het scherm tijdens een potje: vizier, leven, munitie, tijd en
    /// stand, killfeed, berichten, schade-indicator, kijker, namen van
    /// teamgenoten, scorebord (Tab / einde ronde) en de menu's: team- en
    /// wapenkeuze (zoals prematch.gd), pauze, instellingen en admin.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        ClientGame _g;
        Canvas _canvas;
        RectTransform _root, _hudLayer, _menuLayer;
        Text _status, _health, _ammo, _weaponName, _score, _time, _center, _fps, _spec;
        Image _healthBar, _hurtFlash, _hurtArrow, _hitMarker, _scope, _scopeL, _scopeR;
        RectTransform _scopeRoot;
        RectTransform _crosshair;
        readonly Image[] _crossBars = new Image[4];
        RectTransform _killfeed, _messages, _scoreboard, _tags;
        readonly List<(GameObject go, float until)> _feedItems = new List<(GameObject, float)>();
        readonly List<(GameObject go, float until)> _msgItems = new List<(GameObject, float)>();
        readonly List<Text> _tagPool = new List<Text>();
        float _hitUntil, _hurtUntil, _fpsT; int _fpsFrames; float _fpsValue;
        Vector3 _hurtFrom;
        RectTransform _menu;
        enum Menu { None, Team, Weapon, Pause, Settings, Admin }
        Menu _open = Menu.None;
        bool _roundBoard;
        Text _adminStatus;
        MapView _map;
        ArenaHud _arena;
        GoalHud _goals;

        public bool AnyMenuOpen => _open != Menu.None;
        public bool MapOpen => _map != null && _map.BigOpen;

        public static Hud Create(ClientGame g)
        {
            var c = UiKit.CreateCanvas("HUD", 10);
            var hud = c.gameObject.AddComponent<Hud>();
            hud._g = g;
            hud._canvas = c;
            hud.Build();
            return hud;
        }

        void Build()
        {
            _root = (RectTransform)_canvas.transform;
            _tags = UiKit.Fill(_root, "Namen");
            _hudLayer = UiKit.Fill(_root, "HUD");

            // Kijker (sluipschutter)
            _scopeRoot = UiKit.Fill(_hudLayer, "Kijker");
            _scope = UiKit.Panel(UiKit.Centered(_scopeRoot, "rond", new Vector2(1080, 1080)), Color.white);
            _scope.sprite = ScopeSprite();
            _scopeL = UiKit.Panel(UiKit.Rect(_scopeRoot, "links", Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero), Color.black);
            _scopeR = UiKit.Panel(UiKit.Rect(_scopeRoot, "rechts", new Vector2(1, 0), Vector2.one, Vector2.zero, Vector2.zero), Color.black);
            _scopeRoot.gameObject.SetActive(false);

            // Schade
            _hurtFlash = UiKit.Panel(UiKit.Fill(_hudLayer, "Schade"), new Color(0.6f, 0f, 0f, 0f));
            _hurtFlash.raycastTarget = false;
            var arrow = UiKit.Centered(_hudLayer, "Richting", new Vector2(60, 18));
            _hurtArrow = UiKit.Panel(arrow, new Color(0.9f, 0.15f, 0.1f, 0f));

            // Vizier
            _crosshair = UiKit.Centered(_hudLayer, "Vizier", new Vector2(4, 4));
            for (int i = 0; i < 4; i++)
            {
                var bar = UiKit.Centered(_crosshair, "streep", i < 2 ? new Vector2(3, 12) : new Vector2(12, 3));
                _crossBars[i] = UiKit.Panel(bar, new Color(1, 1, 1, 0.85f));
            }
            var hm = UiKit.Centered(_hudLayer, "Treffer", new Vector2(26, 26));
            hm.localRotation = Quaternion.Euler(0, 0, 45);
            _hitMarker = UiKit.Panel(hm, new Color(1, 1, 1, 0));
            _hitMarker.sprite = CrossSprite();

            // Leven (linksonder)
            var hp = UiKit.Rect(_hudLayer, "Leven", new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 40), new Vector2(380, 130));
            UiKit.Panel(hp, new Color(0, 0, 0, 0.35f));
            UiKit.VList(hp, 4, 12);
            _health = UiKit.Label(hp, "100", 44, TextAnchor.MiddleLeft, UiKit.TextColor, FontStyle.Bold);
            _health.supportRichText = true;
            _healthBar = UiKit.Bar(hp, 1f, new Color(0.85f, 0.85f, 0.8f), 10);

            // Munitie (rechtsonder)
            var am = UiKit.Rect(_hudLayer, "Munitie", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-420, 40), new Vector2(-40, 130));
            UiKit.Panel(am, new Color(0, 0, 0, 0.35f));
            UiKit.VList(am, 0, 12);
            _ammo = UiKit.Label(am, "30 / 90", 44, TextAnchor.MiddleRight, UiKit.TextColor, FontStyle.Bold);
            _weaponName = UiKit.Label(am, "", 20, TextAnchor.MiddleRight, UiKit.Muted);

            // Stand en tijd (boven)
            var top = UiKit.Rect(_hudLayer, "Stand", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-330, -104), new Vector2(330, -16));
            UiKit.Panel(top, new Color(0, 0, 0, 0.35f));
            UiKit.VList(top, 0, 6);
            _score = UiKit.Label(top, "", 30, TextAnchor.MiddleCenter);
            _score.supportRichText = true;
            _time = UiKit.Label(top, "", 22, TextAnchor.MiddleCenter, UiKit.Muted);

            _killfeed = UiKit.Rect(_hudLayer, "Killfeed", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-560, -330), new Vector2(-30, -30));
            var kv = UiKit.VList(_killfeed, 4);
            kv.childAlignment = TextAnchor.UpperRight;
            _messages = UiKit.Rect(_hudLayer, "Berichten", new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 160), new Vector2(760, 420));
            var mv = UiKit.VList(_messages, 2);
            mv.childAlignment = TextAnchor.LowerLeft;

            _center = UiKit.Label(UiKit.Centered(_hudLayer, "Midden", new Vector2(1200, 200), new Vector2(0, -170)), "", 34, TextAnchor.MiddleCenter);
            _center.supportRichText = true;
            ((RectTransform)_center.transform).anchorMin = Vector2.zero; ((RectTransform)_center.transform).anchorMax = Vector2.one;
            _spec = UiKit.Label(UiKit.Rect(_hudLayer, "Spectator", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-500, 30), new Vector2(500, 90)), "", 24, TextAnchor.MiddleCenter, UiKit.Muted);
            ((RectTransform)_spec.transform).anchorMin = Vector2.zero; ((RectTransform)_spec.transform).anchorMax = Vector2.one;
            _fps = UiKit.Label(UiKit.Rect(_hudLayer, "FPS", new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -50), new Vector2(300, -10)), "", 20, TextAnchor.MiddleLeft, Color.yellow);
            ((RectTransform)_fps.transform).anchorMin = Vector2.zero; ((RectTransform)_fps.transform).anchorMax = Vector2.one;
            _status = UiKit.Label(UiKit.Centered(_root, "Status", new Vector2(900, 80)), "", 36, TextAnchor.MiddleCenter, UiKit.Accent);
            ((RectTransform)_status.transform).anchorMin = Vector2.zero; ((RectTransform)_status.transform).anchorMax = Vector2.one;

            _arena = new ArenaHud(_g, _hudLayer);
            _goals = new GoalHud(_g, _hudLayer);
            _map = new MapView(_g, _hudLayer, UiKit.Fill(_root, "Kaart"));

            _scoreboard = UiKit.Centered(_root, "Scorebord", new Vector2(1500, 860));
            UiKit.Panel(_scoreboard, new Color(0.04f, 0.045f, 0.05f, 0.92f));
            UiKit.VList(_scoreboard, 6, 26);
            _scoreboard.gameObject.SetActive(false);

            _menuLayer = UiKit.Fill(_root, "Menu");
        }

        // ------------------------------------------------------------ meldingen

        public void ShowStatus(string s) => _status.text = s;

        // ------------------------------------------------------------ kaart

        public void MapLoaded() => _map.OnMapLoaded();
        public void ToggleMap() => _map.ToggleBig();
        public void CloseMap() => _map.SetBig(false);

        /// <summary>Killfeed en berichten opzij schuiven als de minimap in hun hoek staat.</summary>
        void LayoutAroundMinimap()
        {
            int corner = _map.Corner;
            float s = _map.MiniSize;
            var kf = _killfeed;
            if (corner == 0) { kf.offsetMin = new Vector2(-560, -330 - s - 20); kf.offsetMax = new Vector2(-30, -30 - s - 20); }
            else { kf.offsetMin = new Vector2(-560, -330); kf.offsetMax = new Vector2(-30, -30); }
            if (corner == 3) { _messages.offsetMin = new Vector2(30 + s + 20, 160); _messages.offsetMax = new Vector2(760 + s, 420); }
            else { _messages.offsetMin = new Vector2(40, 160); _messages.offsetMax = new Vector2(760, 420); }
        }

        public void Message(string s)
        {
            var t = UiKit.Label(_messages, s, 22, TextAnchor.MiddleLeft, UiKit.TextColor);
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            _msgItems.Add((t.gameObject, Time.time + 7f));
            if (_msgItems.Count > 6) { Destroy(_msgItems[0].go); _msgItems.RemoveAt(0); }
        }

        public void KillFeed(string killer, int kTeam, string victim, int vTeam, string weapon, bool head, bool suicide)
        {
            string kc = ColorUtility.ToHtmlStringRGB(UiKit.TeamColor(kTeam)), vc = ColorUtility.ToHtmlStringRGB(UiKit.TeamColor(vTeam));
            string w = Weapons.Get(weapon).Name, hs = head ? " · HEADSHOT" : "";
            if (Modes.Arena)
            {
                // Geen teams: alles wit, alleen jezelf valt op. Kort, zodat de regel altijd past.
                string me = _g.NameOf(_g.MyId);
                kc = killer == me ? ColorUtility.ToHtmlStringRGB(UiKit.Accent) : "FFFFFF";
                vc = victim == me ? "FF7A66" : "FFFFFF";
                w = ArenaHud.Short(weapon);
                hs = head ? " · HS" : "";
            }
            string text = suicide ? $"<color=#{vc}>{victim}</color>  kwam om"
                : $"<color=#{kc}>{killer}</color>  [{w}{hs}]  <color=#{vc}>{victim}</color>";
            var row = UiKit.Rect(_killfeed, "kill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Panel(row, new Color(0, 0, 0, 0.62f));
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
            var t = UiKit.Label(row, text, 20, TextAnchor.MiddleRight);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;   // nooit afbreken naar een tweede regel
            t.supportRichText = true;
            var tr = (RectTransform)t.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(10, 0); tr.offsetMax = new Vector2(-10, 0);
            _feedItems.Add((row.gameObject, Time.time + 6f));
            if (_feedItems.Count > 6) { Destroy(_feedItems[0].go); _feedItems.RemoveAt(0); }
        }

        public void Announce(int sound, string text, Color color) => _arena.Announce(sound, text, color);
        public void GoalNews(string text, int team) => _goals.News(text, team);
        public void PickedUp(ItemDef def)
        {
            string plus = def.Weapon == null && def.Amount > 0 ? $"  +{def.Amount}" : "";
            Message($"<color=#{ColorUtility.ToHtmlStringRGB(def.Color)}>{def.Name}{plus}</color>");
        }

        public void HitMarker(bool head, bool killed)
        {
            _hitUntil = Time.time + (killed ? 0.4f : 0.18f);
            _hitMarker.color = killed ? new Color(1f, 0.25f, 0.2f) : head ? new Color(1f, 0.8f, 0.2f) : Color.white;
        }

        public void Hurt(Vector3 from)
        {
            _hurtUntil = Time.time + 0.7f;
            _hurtFrom = from;
        }

        public void RoundEnded() => _roundBoard = true;

        // ------------------------------------------------------------ elke frame

        void Update()
        {
            if (_g == null) return;
            var p = _g.Player;
            bool alive = p != null;
            var def = Weapons.Get(alive ? p.WeaponId : _g.WantedWeapon);

            _health.text = !alive ? "-" : _g.Hp + (p.Lying ? "  <size=22>Liggend</size>" : p.Crouching ? "  <size=22>Gehurkt</size>" : "");
            _healthBar.rectTransform.anchorMax = new Vector2(alive ? _g.Hp / 100f : 0f, 1);
            _healthBar.color = _g.Hp > 30 ? new Color(0.85f, 0.85f, 0.8f) : new Color(0.9f, 0.25f, 0.2f);
            bool arena = Modes.Arena;
            _ammo.text = !alive ? "" : !arena ? $"{p.Mag} / {p.Reserve}" : p.WeaponId == Weapons.ArenaStart ? "∞" : p.Mag.ToString();
            _weaponName.text = alive ? (p.ReloadUntil > 0 ? "Herladen..." : def.Name) : "";
            _health.transform.parent.gameObject.SetActive(alive);
            _ammo.transform.parent.gameObject.SetActive(alive);

            // Stand
            string c1 = ColorUtility.ToHtmlStringRGB(UiKit.Team1Color), c2 = ColorUtility.ToHtmlStringRGB(UiKit.Team2Color);
            _score.text = $"<color=#{c1}>{_g.TeamNames[0]}  {_g.TeamScores[0]}</color>   —   <color=#{c2}>{_g.TeamScores[1]}  {_g.TeamNames[1]}</color>";
            if (arena) _score.text = ArenaHud.ScoreLine(_g);
            _arena.Tick();
            _goals.Tick();
            float tl = _g.RoundTimeLeft;
            _time.text = _g.RoundOver ? "Ronde voorbij" : tl < 0 ? (arena ? "Volgende frag wint" : "") : $"{(int)(tl / 60):00}:{(int)(tl % 60):00}" + (_g.ScoreLimit > 0 ? $"   ·   eerste tot {_g.ScoreLimit}" : "");

            // Vizier en kijker
            bool scope = alive && p.Aiming && p.WeaponId == "sniper" && !p.ThirdPerson;
            _scopeRoot.gameObject.SetActive(scope);
            if (scope)
            {
                float h = _root.rect.height, w = _root.rect.width, side = Mathf.Max(0, (w - h) / 2f) + 2f;
                ((RectTransform)_scope.transform).sizeDelta = new Vector2(h, h);
                ((RectTransform)_scopeL.transform).offsetMax = new Vector2(side, 0);
                ((RectTransform)_scopeR.transform).offsetMin = new Vector2(-side, 0);
            }
            _crosshair.gameObject.SetActive(alive && !scope && !(p.Aiming && !p.ThirdPerson && p.WeaponId != "sniper"));
            if (alive)
            {
                float spread = arena ? (p.WeaponId == "shotgun" ? def.SpreadHip : 0.5f) : (p.Aiming ? def.SpreadAim : def.SpreadHip) + new Vector3(p.Velocity.x, 0, p.Velocity.z).magnitude * 0.4f;
                float gap = 6f + spread * 6f;
                ((RectTransform)_crossBars[0].transform).anchoredPosition = new Vector2(0, gap + 6);
                ((RectTransform)_crossBars[1].transform).anchoredPosition = new Vector2(0, -gap - 6);
                ((RectTransform)_crossBars[2].transform).anchoredPosition = new Vector2(gap + 6, 0);
                ((RectTransform)_crossBars[3].transform).anchoredPosition = new Vector2(-gap - 6, 0);
            }
            var hc = _hitMarker.color; hc.a = Time.time < _hitUntil ? 1f : 0f; _hitMarker.color = hc;

            // Schade-indicator
            float hurt = Mathf.Clamp01((_hurtUntil - Time.time) / 0.7f);
            _hurtFlash.color = new Color(0.6f, 0, 0, hurt * 0.25f + (alive && _g.Hp < 30 ? 0.12f : 0f));
            if (hurt > 0 && _g.Cam != null)
            {
                var to = _hurtFrom - _g.Cam.transform.position;
                float ang = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - _g.Cam.transform.eulerAngles.y;
                var ar = (RectTransform)_hurtArrow.transform;
                ar.anchoredPosition = new Vector2(Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad)) * 160f;
                ar.localRotation = Quaternion.Euler(0, 0, -ang);
            }
            _hurtArrow.color = new Color(0.9f, 0.15f, 0.1f, hurt);

            // Midden-tekst: dood / respawn / ronde-einde
            string center = "";
            if (_g.RoundOver)
            {
                if (arena) center = _g.WinnerId == ulong.MaxValue ? "Gelijkspel" : _g.WinnerId == _g.MyId ? "<color=#7CFC00>Gewonnen!</color>" : $"{_g.NameOf(_g.WinnerId)} wint";
                else center = _g.Winner < 0 ? "Gelijkspel" : _g.MyTeam == _g.Winner ? "<color=#7CFC00>Gewonnen!</color>" :
                    _g.MyTeam >= 0 ? "<color=#FF6347>Verloren</color>" : $"{_g.TeamNames[_g.Winner]} wint";
                center += $"\n<size=24>Nieuwe ronde over {Mathf.CeilToInt(_g.RoundTimeLeft)} s</size>";
            }
            else if (!alive && _g.MyTeam >= 0 && _g.RespawnAt > 0)
            {
                float left = _g.RespawnAt - Time.time;
                center = (_g.KilledBy != "" ? $"Uitgeschakeld door {_g.KilledBy}\n" : "") +
                         (left > 0 ? $"<size=26>Terug over {Mathf.CeilToInt(left)} s</size>" : "<size=26>Wachten op spawn...</size>");
            }
            else if (!alive && _g.MyTeam >= 0 && Modes.Current == Modes.LastTeam && !_goals.Quiet)
                center = (_g.KilledBy != "" ? $"Uitgeschakeld door {_g.KilledBy}\n" : "") + "<size=26>Volgende ronde doe je weer mee</size>";
            _center.text = center;
            _spec.text = !alive && _welcomedVisible ? _g.SpectatorLabel() + "   ·   klik/RB = volgende, spatie/A = vrije camera, B = " + (arena ? "meedoen" : "team kiezen") + ", M = kaart" : "";

            // Scorebord
            bool board = (GameInput.ScoreboardHeld || _g.RoundOver) && _open == Menu.None;
            if (board || _open != Menu.None) _map.SetBig(false);
            _map.Tick(board || _open != Menu.None || scope);
            LayoutAroundMinimap();
            if (!_g.RoundOver) _roundBoard = false;
            _scoreboard.gameObject.SetActive(board);
            if (board && Time.frameCount % 15 == 0 || board && _scoreboard.childCount == 0) BuildScoreboard();

            // Feeds opruimen
            Expire(_feedItems); Expire(_msgItems);

            // FPS
            _fpsFrames++; _fpsT += Time.unscaledDeltaTime;
            if (_fpsT > 0.5f) { _fpsValue = _fpsFrames / _fpsT; _fpsFrames = 0; _fpsT = 0; }
            _fps.text = Settings.ShowFps ? $"{_fpsValue:0} fps  ·  ping {Net.I.Rtt(0)} ms" : "";

            UpdateTags();
        }

        bool _welcomedVisible => _g.MapId != "";

        static void Expire(List<(GameObject go, float until)> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
                if (Time.time > list[i].until) { Destroy(list[i].go); list.RemoveAt(i); }
        }

        void UpdateTags()
        {
            int used = 0;
            var cam = _g.Cam;
            if (cam != null && _g.MyTeam >= 0 || cam != null && _g.MyTeam == Msg.TeamSpectator)
            {
                foreach (var a in _g.Avatars.Values)
                {
                    if (a == null || !a.Alive) continue;
                    if (_g.MyTeam >= 0 && (Modes.Arena || a.Team != _g.MyTeam)) continue;   // alleen teamgenoten (spectators zien iedereen)
                    var wp = a.transform.position + Vector3.up * 2.05f;
                    var sp = cam.WorldToScreenPoint(wp);
                    if (sp.z < 0.5f || sp.z > 40f) continue;
                    if (used >= _tagPool.Count)
                    {
                        var t = UiKit.Label(_tags, "", 18, TextAnchor.MiddleCenter);
                        t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
                        ((RectTransform)t.transform).sizeDelta = new Vector2(300, 30);
                        ((RectTransform)t.transform).anchorMin = ((RectTransform)t.transform).anchorMax = Vector2.zero;
                        _tagPool.Add(t);
                    }
                    var tag = _tagPool[used++];
                    tag.gameObject.SetActive(true);
                    tag.text = a.Name;
                    tag.color = UiKit.TeamColor(a.Team);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_tags, sp, null, out var local);
                    ((RectTransform)tag.transform).anchoredPosition = local + _tags.rect.size * 0.5f;
                }
            }
            for (int i = used; i < _tagPool.Count; i++) _tagPool[i].gameObject.SetActive(false);
        }

        void BuildScoreboard()
        {
            UiKit.Clear(_scoreboard);
            if (Modes.Arena) { BuildArenaBoard(); return; }
            string title = _g.RoundOver
                ? (_g.Winner < 0 ? "Gelijkspel" : $"{_g.TeamNames[_g.Winner]} wint")
                : $"{Modes.NameOf(Modes.Current)}   ·   {MapRegistry.NameOf(_g.MapId)}";
            UiKit.Label(_scoreboard, title, 34, TextAnchor.MiddleCenter, UiKit.Accent, FontStyle.Bold);
            var cols = UiKit.Row(_scoreboard, 640, 24);
            for (int team = 0; team < 2; team++)
            {
                var col = UiKit.Rect(cols, "team", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                UiKit.VList(col, 2);
                col.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                UiKit.Label(col, $"{_g.TeamNames[team]}   {_g.TeamScores[team]}", 30, TextAnchor.MiddleLeft, UiKit.TeamColor(team), FontStyle.Bold);
                string goal = GoalColumn();
                ScoreRow(col, "Naam", "K", "D", "HS", "Schade", "Gekregen", "Ping", UiKit.Muted, false, goal);
                foreach (var e in _g.Roster.Values.Where(e => e.Team == team).OrderByDescending(e => goal != null ? e.Goals : 0).ThenByDescending(e => e.Kills).ThenBy(e => e.Deaths))
                    ScoreRow(col, (e.Alive ? "" : "† ") + e.Name, e.Kills.ToString(), e.Deaths.ToString(), e.Headshots.ToString(),
                        e.DmgDealt.ToString(), e.DmgTaken.ToString(), e.Bot ? "BOT" : e.Ping.ToString(),
                        e.Id == _g.MyId ? UiKit.Accent : UiKit.TextColor, e.Id == _g.MyId, goal != null ? e.Goals.ToString() : null);
            }
            var specs = _g.Roster.Values.Where(e => e.Team < 0).Select(e => e.Name).ToList();
            UiKit.Label(_scoreboard, specs.Count > 0 ? "Kijken mee: " + string.Join(", ", specs) : "", 20, TextAnchor.MiddleLeft, UiKit.Muted);
        }

        /// <summary>Kop van de extra kolom in deze modus, null = geen.</summary>
        static string GoalColumn()
        {
            switch (Modes.Current)
            {
                case Modes.Rescue: return "Gered";
                case Modes.Flag: return "Vlag";
                case Modes.Zones: return "Zone";
                case Modes.LastTeam: return "Over";
                default: return null;
            }
        }

        /// <summary>Overdrive: één ranglijst, verdeeld over twee kolommen.</summary>
        void BuildArenaBoard()
        {
            var list = ArenaHud.Ranking(_g);
            string title = !_g.RoundOver ? $"Overdrive   ·   {MapRegistry.NameOf(_g.MapId)}"
                : _g.WinnerId == ulong.MaxValue ? "Gelijkspel" : $"{_g.NameOf(_g.WinnerId)} wint";
            UiKit.Label(_scoreboard, title, 34, TextAnchor.MiddleCenter, UiKit.Accent, FontStyle.Bold);
            var cols = UiKit.Row(_scoreboard, 640, 24);
            int half = Mathf.Max(8, Mathf.CeilToInt(list.Count / 2f));
            for (int c = 0; c < 2; c++)
            {
                var col = UiKit.Rect(cols, "kolom", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                UiKit.VList(col, 2);
                col.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                ScoreRow(col, "Naam", "Frags", "D", "HS", "Schade", "Gekregen", "Ping", UiKit.Muted, false);
                for (int i = c * half; i < Mathf.Min(list.Count, (c + 1) * half); i++)
                {
                    var e = list[i];
                    ScoreRow(col, $"{i + 1}. {e.Name}", e.Kills.ToString(), e.Deaths.ToString(), e.Headshots.ToString(), e.DmgDealt.ToString(),
                        e.DmgTaken.ToString(), e.Bot ? "BOT" : e.Ping.ToString(), e.Id == _g.MyId ? UiKit.Accent : UiKit.TextColor, e.Id == _g.MyId);
                }
            }
            var specs = _g.Roster.Values.Where(e => e.Team < 0).Select(e => e.Name).ToList();
            UiKit.Label(_scoreboard, specs.Count > 0 ? "Kijken mee: " + string.Join(", ", specs) : "", 20, TextAnchor.MiddleLeft, UiKit.Muted);
        }

        static void ScoreRow(Transform parent, string name, string k, string d, string hs, string dmg, string taken, string ping, Color c, bool bold, string goal = null)
        {
            var row = UiKit.Row(parent, 30, 4);
            var style = bold ? FontStyle.Bold : FontStyle.Normal;
            var n = UiKit.Label(row, name, 22, TextAnchor.MiddleLeft, c, style);
            n.GetComponent<LayoutElement>().flexibleWidth = 4;
            foreach (var v in goal != null ? new[] { goal, k, d, hs, dmg, taken, ping } : new[] { k, d, hs, dmg, taken, ping })
                UiKit.Label(row, v, 22, TextAnchor.MiddleCenter, c, style).GetComponent<LayoutElement>().flexibleWidth = 1;
        }

        // ------------------------------------------------------------ menu's

        void CloseMenu()
        {
            if (_menu != null) Destroy(_menu.gameObject);
            _menu = null;
            _open = Menu.None;
        }

        RectTransform OpenMenu(Menu which, Vector2 size)
        {
            CloseMenu();
            _open = which;
            var dim = UiKit.Fill(_menuLayer, "menu");
            UiKit.Panel(dim, new Color(0, 0, 0, 0.45f));
            _menu = dim;
            var box = UiKit.Centered(dim, "vak", size);
            UiKit.Panel(box, UiKit.PanelColor);
            UiKit.VList(box, 10, 28);
            return box;
        }

        public void ClosePreMatch()
        {
            if (_open == Menu.Team || _open == Menu.Weapon) CloseMenu();
        }

        /// <summary>Stap 1: team kiezen.</summary>
        public void OpenTeamSelect()
        {
            if (Modes.Arena) { OpenArenaJoin(); return; }
            var box = OpenMenu(Menu.Team, new Vector2(820, 770));
            UiKit.Label(box, "Kies je team", 44, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);
            UiKit.Label(box, $"{_g.ServerName}  ·  {MapRegistry.NameOf(_g.MapId)}  ·  {Modes.NameOf(Modes.Current)}", 22, TextAnchor.MiddleLeft, UiKit.Muted);
            UiKit.Label(box, Modes.DescriptionOf(Modes.Current), 20, TextAnchor.UpperLeft, UiKit.TextColor).GetComponent<LayoutElement>().preferredHeight = 54;
            Button first = null;
            for (int t = 0; t < 2; t++)
            {
                int team = t;
                int count = _g.Roster.Values.Count(e => e.Team == team);
                var b = UiKit.Button(box, $"{_g.TeamNames[team]}   ({count}/{Msg.MaxPerTeam})", () => _g.SendTeam(team), 74, 32);
                b.GetComponentInChildren<Text>().color = UiKit.TeamColor(team);
                if (first == null) first = b;
            }
            UiKit.Button(box, "Automatisch (kleinste team)", () => _g.SendTeam(Msg.TeamAuto), 60);
            UiKit.Button(box, "Meekijken (spectator)", () => _g.SendTeam(Msg.TeamSpectator), 60);
            UiKit.Input(box, "Eigen teamnaam", Settings.TeamNameWish, v => Settings.TeamNameWish = v);
            UiKit.Label(box, "Een eigen teamnaam werkt alleen zolang het team nog \"Team 1\" of \"Team 2\" heet.", 18, TextAnchor.MiddleLeft, UiKit.Muted);
            if (_g.MyTeam != Msg.TeamNone) UiKit.Button(box, "Sluiten", CloseMenu, 52);
            UiKit.Select(first);
        }

        /// <summary>Overdrive heeft geen teams of wapenkeuze: meedoen of meekijken.</summary>
        void OpenArenaJoin()
        {
            var box = OpenMenu(Menu.Team, new Vector2(900, 760));
            UiKit.Label(box, "Overdrive", 44, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);
            UiKit.Label(box, $"{_g.ServerName}  ·  {MapRegistry.NameOf(_g.MapId)}  ·  ieder voor zich", 22, TextAnchor.MiddleLeft, UiKit.Muted);
            var first = UiKit.Button(box, "Meedoen", () => _g.SendTeam(Msg.TeamAuto), 74, 32);
            UiKit.Button(box, "Meekijken (spectator)", () => _g.SendTeam(Msg.TeamSpectator), 60);
            string info = "Loop over wapens, health en armor om ze te pakken. Houd springen vast om snelheid te houden.\n" +
                          "Wapens wisselen: 1 t/m 6, muiswiel of Q/E, controller LB/RB.\n\nPowerups (30 seconden):\n";
            for (int i = 0; i < (int)Power.Count; i++)
            {
                var d = Items.PowerDef(i);
                info += $"<color=#{ColorUtility.ToHtmlStringRGB(d.Color)}>{d.Name}</color>  {d.Info}\n";
            }
            var t = UiKit.Label(box, info, 21, TextAnchor.UpperLeft, UiKit.TextColor);
            t.supportRichText = true;
            t.GetComponent<LayoutElement>().preferredHeight = 330;
            if (_g.MyTeam != Msg.TeamNone) UiKit.Button(box, "Sluiten", CloseMenu, 52);
            UiKit.Select(first);
        }

        /// <summary>Stap 2: wapen kiezen.</summary>
        public void OpenWeaponSelect()
        {
            var box = OpenMenu(Menu.Weapon, new Vector2(1500, 720));
            UiKit.Label(box, "Kies je wapen", 44, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);
            var row = UiKit.Row(box, 520, 18);
            Button first = null;
            foreach (var id in Weapons.Order)
            {
                var d = Weapons.Get(id);
                var card = UiKit.Rect(row, "kaart", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                UiKit.Panel(card, new Color(1, 1, 1, id == _g.WantedWeapon ? 0.1f : 0.04f));
                UiKit.VList(card, 6, 16);
                UiKit.Label(card, d.Name, 28, TextAnchor.MiddleLeft, UiKit.TextColor, FontStyle.Bold);
                UiKit.Label(card, d.Kind, 20, TextAnchor.MiddleLeft, UiKit.Accent);
                var info = UiKit.Label(card, d.Info, 18, TextAnchor.UpperLeft, UiKit.Muted);
                info.GetComponent<LayoutElement>().preferredHeight = 54;
                foreach (var (label, v) in Weapons.Bars(id))
                {
                    UiKit.Label(card, label, 17, TextAnchor.MiddleLeft, UiKit.Muted).GetComponent<LayoutElement>().preferredHeight = 22;
                    UiKit.Bar(card, v, UiKit.Accent, 8);
                }
                UiKit.Label(card, $"{d.Mag} kogels · {d.Reserve} reserve", 17, TextAnchor.MiddleLeft, UiKit.Muted);
                string wid = id;
                var b = UiKit.Button(card, "Kiezen", () => { _g.SendLoadout(wid); CloseMenu(); }, 54);
                if (id == _g.WantedWeapon || first == null) first = b;
            }
            UiKit.Label(box, "Wissel je later van wapen, dan krijg je het bij je volgende spawn.", 18, TextAnchor.MiddleLeft, UiKit.Muted);
            UiKit.Select(first);
        }

        public void TogglePause()
        {
            if (_open != Menu.None)
            {
                if (_open == Menu.Team && _g.MyTeam == Msg.TeamNone) return;
                CloseMenu();
                return;
            }
            var box = OpenMenu(Menu.Pause, new Vector2(620, 620));
            UiKit.Label(box, "Menu", 44, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);
            var resume = UiKit.Button(box, "Verder spelen", CloseMenu);
            UiKit.Button(box, Modes.Arena ? "Meedoen of meekijken" : "Team kiezen", OpenTeamSelect);
            if (!Modes.Arena) UiKit.Button(box, "Wapen kiezen", () => { if (_g.MyTeam >= 0) OpenWeaponSelect(); else OpenTeamSelect(); });
            UiKit.Button(box, "Instellingen", OpenSettings);
            if (_g.IsAdmin) UiKit.Button(box, "Admin (F2)", OpenAdmin);
            UiKit.Button(box, Net.I.IsHost ? "Stoppen (server gaat ook uit)" : "Verlaten", () => App.I.ShowMenu(null));
            UiKit.Select(resume);
        }

        void OpenSettings()
        {
            CloseMenu();
            _open = Menu.Settings;
            var dim = UiKit.Fill(_menuLayer, "menu");
            UiKit.Panel(dim, new Color(0, 0, 0, 0.45f));
            _menu = dim;
            SettingsPanel.Build(dim, () =>
            {
                CloseMenu();
                if (_g.Cam != null) GraphicsQuality.ApplyCamera(_g.Cam);
            });
        }

        // ------------------------------------------------------------ admin

        public void OpenAdmin()
        {
            var box = OpenMenu(Menu.Admin, new Vector2(1300, 900));
            UiKit.Label(box, "Admin", 44, TextAnchor.MiddleLeft, UiKit.Accent, FontStyle.Bold);
            _adminStatus = UiKit.Label(box, Net.I.IsHost ? "Je bent host, dus admin." : "", 20, TextAnchor.MiddleLeft, UiKit.Muted);

            for (int t = 0; t < 2; t++)
            {
                int team = t;
                string name = _g.TeamNames[t];
                var row = UiKit.Row(box, 52, 10);
                var field = UiKit.Input(row, $"Naam team {t + 1}", name, v => name = v);
                field.transform.parent.GetComponent<LayoutElement>().flexibleWidth = 4;
                var b = UiKit.Button(row, "Opslaan", () => _g.SendAdmin("teamname", team.ToString(), name), 52, 24);
                b.GetComponent<LayoutElement>().flexibleWidth = 1;
            }

            int mapIdx = Mathf.Max(0, System.Array.IndexOf(MapRegistry.Ids, _g.MapId));
            int bots = _g.Roster.Values.Count(e => e.Bot);
            var r2 = UiKit.Row(box, 52, 10);
            var ms = UiKit.Rect(r2, "map", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.VList(ms); ms.gameObject.AddComponent<LayoutElement>().flexibleWidth = 3;
            UiKit.Stepper(ms, "Map", () => MapRegistry.NameOf(MapRegistry.Ids[mapIdx]), d => mapIdx = (mapIdx + d + MapRegistry.Ids.Length) % MapRegistry.Ids.Length);
            UiKit.Button(r2, "Wissel map", () => _g.SendAdmin("map", MapRegistry.Ids[mapIdx], ""), 52, 24).GetComponent<LayoutElement>().flexibleWidth = 1;
            int modeIdx = Mathf.Max(0, System.Array.IndexOf(Modes.Ids, Modes.Current));
            var rm = UiKit.Row(box, 52, 10);
            var mo = UiKit.Rect(rm, "modus", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.VList(mo); mo.gameObject.AddComponent<LayoutElement>().flexibleWidth = 3;
            UiKit.Stepper(mo, "Modus", () => Modes.NameOf(Modes.Ids[modeIdx]), d => modeIdx = (modeIdx + d + Modes.Ids.Length) % Modes.Ids.Length);
            UiKit.Button(rm, "Wissel modus", () => _g.SendAdmin("mode", Modes.Ids[modeIdx], ""), 52, 24).GetComponent<LayoutElement>().flexibleWidth = 1;
            var r3 = UiKit.Row(box, 52, 10);
            var bs = UiKit.Rect(r3, "bots", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.VList(bs); bs.gameObject.AddComponent<LayoutElement>().flexibleWidth = 3;
            UiKit.Stepper(bs, "Bots", () => bots.ToString(), d => bots = Mathf.Clamp(bots + d, 0, 24));
            UiKit.Button(r3, "Toepassen", () => _g.SendAdmin("bots", bots.ToString(), ""), 52, 24).GetComponent<LayoutElement>().flexibleWidth = 1;
            UiKit.Button(box, "Ronde opnieuw starten", () => _g.SendAdmin("restart", "", ""), 52, 24);

            UiKit.Label(box, "Spelers", 28, TextAnchor.MiddleLeft, UiKit.Accent);
            foreach (var e in _g.Roster.Values.OrderBy(e => e.Team).ThenBy(e => e.Name).Take(12))
            {
                var row = UiKit.Row(box, 38, 6);
                var n = UiKit.Label(row, $"{e.Name}  ({(e.Team >= 0 ? _g.TeamNames[e.Team] : "spectator")})", 20, TextAnchor.MiddleLeft, UiKit.TeamColor(e.Team));
                n.GetComponent<LayoutElement>().flexibleWidth = 4;
                string id = e.Id.ToString();
                UiKit.Button(row, "Team 1", () => { _g.SendAdmin("move", id, "0"); }, 38, 18);
                UiKit.Button(row, "Team 2", () => { _g.SendAdmin("move", id, "1"); }, 38, 18);
                UiKit.Button(row, "Spec", () => { _g.SendAdmin("move", id, "-1"); }, 38, 18);
                if (e.Id != _g.MyId) UiKit.Button(row, "Kick", () => { _g.SendAdmin("kick", id, ""); }, 38, 18);
            }
            var close = UiKit.Button(box, "Sluiten", CloseMenu, 52);
            UiKit.Select(close);
        }

        public void AdminReply(bool ok, string msg)
        {
            if (_adminStatus != null) { _adminStatus.text = msg; _adminStatus.color = ok ? new Color(0.5f, 0.9f, 0.5f) : new Color(1f, 0.45f, 0.4f); }
            Message("[admin] " + msg);
        }

        // ------------------------------------------------------------ plaatjes

        static Sprite ScopeSprite()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - n / 2f) / (n / 2f), dy = (y - n / 2f) / (n / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01((r - 0.9f) * 40f) * 255);
                    bool cross = (Mathf.Abs(x - n / 2) < 1 || Mathf.Abs(y - n / 2) < 1) && r < 0.9f;
                    px[y * n + x] = cross ? new Color32(0, 0, 0, 255) : new Color32(0, 0, 0, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        static Sprite CrossSprite()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool on = (Mathf.Abs(x - n / 2) < 2 || Mathf.Abs(y - n / 2) < 2) && (Mathf.Abs(x - n / 2) > 5 || Mathf.Abs(y - n / 2) > 5);
                    px[y * n + x] = on ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
