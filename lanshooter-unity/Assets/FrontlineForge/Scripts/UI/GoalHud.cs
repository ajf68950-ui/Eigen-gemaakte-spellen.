using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace FF
{
    /// <summary>
    /// Schermdelen van de teammodi met een doel: regel met wat je moet doen, meldingen,
    /// voortgangsbalk, wijzers naar doelen (blijven aan de rand als ze buiten beeld zijn)
    /// en de stand van de zones.
    /// </summary>
    public class GoalHud
    {
        readonly ClientGame _g;
        readonly RectTransform _root, _tags, _bar;
        readonly Text _task, _news, _barText;
        readonly Image _fill;
        readonly List<(RectTransform rt, Text text)> _pool = new List<(RectTransform, Text)>();
        readonly List<(RectTransform rt, Image back, Image fill, Text text)> _zones = new List<(RectTransform, Image, Image, Text)>();
        float _newsUntil;
        /// <summary>Er staat net een melding in beeld.</summary>
        public bool Quiet => Time.time < _newsUntil;
        static readonly Color Good = new Color(0.55f, 0.95f, 0.5f), Bad = new Color(1f, 0.5f, 0.4f), Lost = new Color(1f, 0.85f, 0.3f);

        public GoalHud(ClientGame g, RectTransform layer)
        {
            _g = g;
            _root = UiKit.Fill(layer, "Doelen");
            _tags = UiKit.Fill(_root, "Wijzers");
            _task = Text(UiKit.Rect(_root, "Opdracht", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-600, -146), new Vector2(600, -110)), 24, UiKit.TextColor);
            _news = Text(UiKit.Centered(_root, "Melding", new Vector2(1400, 60), new Vector2(0, 230)), 38, UiKit.Accent);
            _bar = UiKit.Centered(_root, "Voortgang", new Vector2(360, 34), new Vector2(0, -90));
            UiKit.Panel(_bar, new Color(0, 0, 0, 0.55f));
            _fill = UiKit.Panel(UiKit.Rect(_bar, "vulling", Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero), new Color(0.85f, 0.62f, 0.2f, 0.85f));
            _barText = Text(UiKit.Fill(_bar, "tekst"), 20, Color.white);
        }

        static Text Text(RectTransform parent, int size, Color color)
        {
            var t = UiKit.Label(parent, "", size, TextAnchor.MiddleCenter, color, FontStyle.Bold);
            var r = (RectTransform)t.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            t.supportRichText = true;
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
            return t;
        }

        public void News(string text, int team)
        {
            bool good = team >= 0 && (_g.MyTeam < 0 || team == _g.MyTeam);
            _news.text = text;
            _news.color = team < 0 || _g.MyTeam < 0 ? UiKit.Accent : good ? Good : Bad;
            _newsUntil = Time.time + 3f;
            Sfx.Play2D(team < 0 ? Sfx.PowerReady : good ? Sfx.LeadTaken : Sfx.LeadLost, 0.5f);
        }

        public void Tick()
        {
            bool on = Modes.Goals || Modes.Current == Modes.LastTeam;
            _root.gameObject.SetActive(on);
            if (!on) return;
            var c = _news.color; c.a = Mathf.Clamp01((_newsUntil - Time.time) * 2f); _news.color = c;

            var items = _g.Goals.Items;
            int me = _g.MyTeam;
            string task = "", bar = null;
            float part = 0;
            int used = 0;
            foreach (var z in _zones) z.rt.gameObject.SetActive(false);

            switch (Modes.Current)
            {
                case Modes.Rescue:
                {
                    int missing = items.Count(i => i.Kind == GoalKind.Person && i.State != GoalState.Moving);
                    int with = items.Count(i => i.Kind == GoalKind.Person && i.State == GoalState.Moving && i.Mine);
                    task = with > 0 ? $"Breng {(with == 1 ? "de vermiste" : $"{with} vermisten")} naar jullie ophaalpunt" : $"Zoek vermisten: nog {missing}. Luister naar geroep.";
                    foreach (var i in items)
                    {
                        if (i.Kind == GoalKind.Rescue && i.Team == me && with > 0) Pointer(ref used, i.Pos + Vector3.up * 1.6f, "Ophaalpunt", Good);
                        if (i.Kind == GoalKind.Person && i.State == GoalState.Dropped) Pointer(ref used, i.Pos + Vector3.up * 1.5f, "Vermiste", Lost);
                        if (i.Kind == GoalKind.Person && i.State == GoalState.Finding && i.Mine) { bar = "Helpen..."; part = i.Progress; }
                    }
                    break;
                }
                case Modes.Flag:
                {
                    var own = items.FirstOrDefault(i => i.Kind == GoalKind.Flag && i.Team == me);
                    var other = items.FirstOrDefault(i => i.Kind == GoalKind.Flag && i.Team != me);
                    if (own != null && other != null)
                        task = other.Mine ? (own.State == GoalState.Idle ? "Breng de vlag naar jullie eigen vlag" : "Eerst moet jullie eigen vlag terug zijn")
                            : own.State != GoalState.Idle ? "Jullie vlag is weg: haal hem terug" : other.State == GoalState.Moving ? "Bescherm de drager van de vlag" : "Pak de vlag van de tegenstander";
                    foreach (var i in items)
                        if (i.Kind == GoalKind.Flag && !i.Mine)
                            Pointer(ref used, i.Pos + Vector3.up * 2.5f, i.State == GoalState.Idle ? "Vlag" : i.State == GoalState.Moving ? "Vlag onderweg" : "Vlag op de grond", UiKit.TeamColor(i.Team));
                    break;
                }
                case Modes.Zones:
                {
                    int k = 0;
                    foreach (var i in items)
                    {
                        if (i.Kind != GoalKind.Zone) continue;
                        ZoneBox(k++, items.Count, i);
                        var col = i.Team >= 0 ? UiKit.TeamColor(i.Team) : Color.white;
                        bool inside = _g.Player != null && Flat(_g.Player.transform.position - i.Pos) <= i.Radius && Mathf.Abs(_g.Player.transform.position.y - i.Pos.y) <= GoalRules.MaxHeight;
                        if (!inside) { Pointer(ref used, i.Pos + Vector3.up * 2f, "Zone " + GoalView.Letter(i), col); continue; }
                        if (i.State == GoalState.Finding) { bar = "Omstreden"; part = Mathf.Abs(i.Progress); }
                        else if (i.State == GoalState.Moving) { bar = "Veroveren..."; part = Mathf.Abs(i.Progress); }
                    }
                    break;
                }
                case Modes.LastTeam:
                {
                    int[] alive = { 0, 0 }, all = { 0, 0 };
                    foreach (var e in _g.Roster.Values) if (e.Team >= 0 && e.Team < 2) { all[e.Team]++; if (e.Alive) alive[e.Team]++; }
                    task = all[0] == 0 || all[1] == 0 ? "Wachten op tegenstanders"
                        : $"In leven:  <color=#{Hex(0)}>{alive[0]}</color>  tegen  <color=#{Hex(1)}>{alive[1]}</color>";
                    break;
                }
            }
            _task.text = _g.RoundOver ? "" : task;
            _bar.gameObject.SetActive(bar != null && !_g.RoundOver);
            if (bar != null) { _barText.text = bar; _fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(part), 1); }
            for (int i = used; i < _pool.Count; i++) _pool[i].rt.gameObject.SetActive(false);
        }

        static string Hex(int team) => ColorUtility.ToHtmlStringRGB(UiKit.TeamColor(team));
        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>Naam en afstand op de plek van het doel, of aan de rand van het scherm als het buiten beeld is.</summary>
        void Pointer(ref int used, Vector3 world, string name, Color color)
        {
            var cam = _g.Cam;
            if (cam == null || _g.RoundOver) return;
            if (used >= _pool.Count)
            {
                var rt = UiKit.Rect(_tags, "wijzer", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                rt.sizeDelta = new Vector2(240, 48);
                _pool.Add((rt, Text(rt, 18, Color.white)));
            }
            var (box, text) = _pool[used++];
            box.gameObject.SetActive(true);
            var v = cam.WorldToViewportPoint(world);
            var p = new Vector2(v.x - 0.5f, v.y - 0.5f);
            if (v.z < 0) { p = -p; if (p.y > -0.1f) p.y = -0.1f; p *= 10f; }        // achter je: onderaan
            float over = Mathf.Max(Mathf.Abs(p.x) / 0.44f, p.y > 0 ? p.y / 0.32f : -p.y / 0.36f);
            if (over > 1f) p /= over;
            box.anchoredPosition = Vector2.Scale(p + Vector2.one * 0.5f, _tags.rect.size);
            float dist = Vector3.Distance(cam.transform.position, world);
            float dy = world.y - cam.transform.position.y;
            string floor = dy > 3f ? ", boven" : dy < -2.5f ? ", beneden" : "";
            text.text = $"{name}\n<size=15>{dist:0} m{floor}</size>";
            color.a = over > 1f ? 0.7f : 0.95f;
            text.color = color;
        }

        void ZoneBox(int k, int n, GoalView.Item i)
        {
            while (_zones.Count <= k)
            {
                var rt = UiKit.Rect(_root, "zone", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
                rt.sizeDelta = new Vector2(46, 46);
                var back = UiKit.Panel(rt, Color.black);
                var fill = UiKit.Panel(UiKit.Rect(rt, "vulling", Vector2.zero, new Vector2(1, 0), Vector2.zero, Vector2.zero), Color.white);
                _zones.Add((rt, back, fill, Text(rt, 26, Color.white)));
            }
            var z = _zones[k];
            z.rt.gameObject.SetActive(!_g.RoundOver);
            z.rt.anchoredPosition = new Vector2((k - (n - 1) / 2f) * 58f, -136f);
            z.back.color = new Color(0, 0, 0, 0.5f);
            var c = i.Progress > 0 ? UiKit.Team1Color : UiKit.Team2Color;
            c.a = i.State == GoalState.Finding ? 0.4f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 6f)) : 0.85f;
            z.fill.color = c;
            z.fill.rectTransform.anchorMax = new Vector2(1, Mathf.Abs(i.Progress));
            z.text.text = GoalView.Letter(i);
        }
    }
}
