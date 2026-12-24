using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace FF
{
    /// <summary>
    /// Schermdelen van Overdrive: armor, wapenbalk met munitie, lopende powerups met
    /// aftelklok, grote meldingen (frags, medailles, powerups) en je plek in de stand.
    /// </summary>
    public class ArenaHud
    {
        readonly ClientGame _g;
        readonly RectTransform _root;
        readonly Text _armor, _big, _small;
        readonly Image _tint;
        readonly List<(Image back, Text text)> _slots = new List<(Image, Text)>();
        readonly List<(RectTransform rt, Text text, Image bar)> _powers = new List<(RectTransform, Text, Image)>();
        float _bigUntil, _smallUntil;

        public ArenaHud(ClientGame g, RectTransform layer)
        {
            _g = g;
            _root = UiKit.Fill(layer, "Overdrive");
            _tint = UiKit.Panel(UiKit.Fill(_root, "gloed"), Color.clear);
            _tint.raycastTarget = false;

            var ar = UiKit.Rect(_root, "Armor", Vector2.zero, Vector2.zero, new Vector2(390, 40), new Vector2(560, 130));
            UiKit.Panel(ar, new Color(0, 0, 0, 0.35f));
            _armor = Text(ar, 40, TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.3f));

            var bar = UiKit.Rect(_root, "Wapens", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-330, 30), new Vector2(330, 84));
            UiKit.HList(bar, 6);
            foreach (var id in Weapons.ArenaOrder)
            {
                var slot = UiKit.Rect(bar, id, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var back = UiKit.Panel(slot, Color.clear);
                _slots.Add((back, Text(slot, 17, TextAnchor.MiddleCenter, UiKit.TextColor)));
            }

            for (int i = 0; i < (int)Power.Count; i++)
            {
                var rt = UiKit.Rect(_root, "Power", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                rt.sizeDelta = new Vector2(300, 46); rt.pivot = new Vector2(0, 0.5f);
                UiKit.Panel(rt, new Color(0, 0, 0, 0.45f));
                var fill = UiKit.Panel(UiKit.Rect(rt, "tijd", Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 5)), Items.PowerDef(i).Color);
                var t = Text(rt, 22, TextAnchor.MiddleLeft, Items.PowerDef(i).Color);
                ((RectTransform)t.transform).offsetMin = new Vector2(12, 4);
                _powers.Add((rt, t, fill));
            }

            _big = Text(UiKit.Centered(_root, "Groot", new Vector2(1400, 70), new Vector2(0, 250)), 46, TextAnchor.MiddleCenter, UiKit.Accent);
            _small = Text(UiKit.Centered(_root, "Klein", new Vector2(1400, 50), new Vector2(0, 195)), 28, TextAnchor.MiddleCenter, UiKit.TextColor);
            foreach (var t in new[] { _big, _small }) t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
        }

        static Text Text(RectTransform parent, int size, TextAnchor align, Color color)
        {
            var t = UiKit.Label(parent, "", size, align, color, FontStyle.Bold);
            var r = (RectTransform)t.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return t;
        }

        public void Announce(int sound, string text, Color color)
        {
            // Medailles, frags en stand in het midden; powerups een regel lager.
            bool power = sound <= 2;
            var t = power ? _small : _big;
            t.text = text;
            t.color = power ? color : sound == 6 ? new Color(1f, 0.5f, 0.4f) : sound == 4 ? UiKit.TextColor : UiKit.Accent;
            t.fontSize = power ? 28 : sound == 4 ? 34 : 46;
            if (power) _smallUntil = Time.time + 3f; else _bigUntil = Time.time + 2.2f;
        }

        public void Tick()
        {
            _root.gameObject.SetActive(Modes.Arena);
            if (!Modes.Arena) return;
            var p = _g.Player;
            bool alive = p != null;
            _armor.transform.parent.gameObject.SetActive(alive);
            _armor.text = _g.Armor.ToString();
            _armor.color = _g.Armor > 0 ? new Color(1f, 0.8f, 0.3f) : UiKit.Muted;
            _slots[0].back.transform.parent.gameObject.SetActive(alive);
            if (alive)
                for (int i = 0; i < _slots.Count; i++)
                {
                    string id = Weapons.ArenaOrder[i];
                    bool have = p.Ammo.TryGetValue(id, out int n), now = p.WeaponId == id;
                    if (now) n = p.Mag;
                    _slots[i].back.color = now ? new Color(0.55f, 0.33f, 0.1f, 0.9f) : new Color(0, 0, 0, have ? 0.6f : 0.45f);
                    _slots[i].text.text = $"{i + 1} {Short(id)}\n{(!have ? "-" : id == Weapons.ArenaStart ? "∞" : n.ToString())}";
                    _slots[i].text.color = !have || n <= 0 ? new Color(0.78f, 0.78f, 0.78f, 0.75f) : UiKit.TextColor;
                }

            int row = 0; var tint = Color.clear;
            for (int i = 0; i < _powers.Count; i++)
            {
                float left = alive ? _g.PowerLeft((Power)i) : 0;
                var (rt, text, fill) = _powers[i];
                rt.gameObject.SetActive(left > 0);
                if (left <= 0) continue;
                rt.anchoredPosition = new Vector2(40, 60 - row++ * 54);
                text.text = $"{Items.PowerDef(i).Name}  {Mathf.CeilToInt(left)}";
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(left / ArenaRules.PowerTime), 0);
                tint = Items.PowerDef(i).Color;
                tint.a = left < 3f ? 0.03f + 0.05f * Mathf.Abs(Mathf.Sin(Time.time * 6f)) : 0.05f;
            }
            _tint.color = tint;
            Fade(_big, _bigUntil); Fade(_small, _smallUntil);
        }

        static void Fade(Text t, float until)
        {
            var c = t.color; c.a = Mathf.Clamp01((until - Time.time) * 2.5f); t.color = c;
        }

        public static string Short(string id)
        {
            switch (id)
            {
                case "pistol": return "Pistool";
                case "smg": return "Horzel";
                case "rifle": return "FF-7";
                case "shotgun": return "Donderbus";
                case "rocket": return "Hamer";
                default: return "Langboog";
            }
        }

        public static List<ClientGame.RosterEntry> Ranking(ClientGame g) =>
            g.Roster.Values.Where(e => e.Team >= 0).OrderByDescending(e => e.Kills).ThenBy(e => e.Deaths).ThenBy(e => e.Name).ToList();

        /// <summary>Bovenin: jouw frags en plek, en wie er voorstaat (of tweede is).</summary>
        public static string ScoreLine(ClientGame g)
        {
            var r = Ranking(g);
            if (r.Count == 0) return "Overdrive";
            int me = r.FindIndex(e => e.Id == g.MyId);
            string acc = ColorUtility.ToHtmlStringRGB(UiKit.Accent);
            if (me < 0) return $"<color=#{acc}>{r[0].Name}</color>  {r[0].Kills}";
            var other = me == 0 ? (r.Count > 1 ? r[1] : null) : r[0];
            return $"<color=#{acc}>Jij  {r[me].Kills}</color>  ({me + 1}e)" + (other != null ? $"   —   {other.Name}  {other.Kills}" : "");
        }
    }
}
