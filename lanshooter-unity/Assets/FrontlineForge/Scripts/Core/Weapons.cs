using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Alle wapens op één plek. Server en client lezen dezelfde tabel, dus
    /// schade hoeft nooit over het netwerk. Waarden zijn dezelfde (GOK) als in
    /// de Godot-versie en later te balanceren. 100 levenspunten.
    /// </summary>
    public class WeaponDef
    {
        public string Id, Name, Kind, Info;
        public int Damage;           // schade per kogel op het lijf, dichtbij
        public float HeadMult;       // vermenigvuldiging bij een headshot
        public float Interval;       // seconden tussen schoten
        public bool Auto;            // vasthouden = blijven vuren
        public int Mag, Reserve;     // kogels in magazijn / extra
        public float Reload;         // herlaadtijd
        public float SpreadHip, SpreadAim; // afwijking in graden
        public float FalloffStart, FalloffEnd, FalloffMin;
        public float Range;
        public float ZoomFov;        // beeldhoek tijdens richten
        public float Kick;           // terugslag (radialen omhoog)
    }

    public static class Weapons
    {
        public const float HeadHeight = 1.5f;    // alles boven deze hoogte (vanaf de voeten) telt als hoofd
        public const float CrouchHeadHeight = 1.14f;
        public const int MaxHealth = 100;
        public const string Default = "rifle";
        public static readonly string[] Order = { "rifle", "smg", "sniper", "pistol" };

        static readonly Dictionary<string, WeaponDef> List = new Dictionary<string, WeaponDef>
        {
            ["rifle"] = new WeaponDef
            {
                Id = "rifle", Name = "FF-7 Aanvalsgeweer", Kind = "Aanvalsgeweer", Info = "Allrounder voor elke afstand.",
                Damage = 30, HeadMult = 2.0f, Interval = 0.1f, Auto = true, Mag = 30, Reserve = 90, Reload = 2.2f,
                SpreadHip = 1.6f, SpreadAim = 0.25f, FalloffStart = 35, FalloffEnd = 80, FalloffMin = 0.65f, Range = 200,
                ZoomFov = 55, Kick = 0.012f,
            },
            ["smg"] = new WeaponDef
            {
                Id = "smg", Name = "Horzel SMG", Kind = "Machinepistool", Info = "Snel vuur, sterk op korte afstand.",
                Damage = 21, HeadMult = 1.8f, Interval = 0.065f, Auto = true, Mag = 32, Reserve = 128, Reload = 1.8f,
                SpreadHip = 2.4f, SpreadAim = 0.9f, FalloffStart = 12, FalloffEnd = 40, FalloffMin = 0.5f, Range = 120,
                ZoomFov = 65, Kick = 0.008f,
            },
            ["sniper"] = new WeaponDef
            {
                Id = "sniper", Name = "Langboog .338", Kind = "Sluipschuttersgeweer", Info = "Eén headshot is genoeg. Richt met rechtermuis.",
                Damage = 90, HeadMult = 2.5f, Interval = 1.3f, Auto = false, Mag = 5, Reserve = 20, Reload = 3.0f,
                SpreadHip = 7.0f, SpreadAim = 0.0f, FalloffStart = 100, FalloffEnd = 300, FalloffMin = 0.9f, Range = 400,
                ZoomFov = 18, Kick = 0.06f,
            },
            ["pistol"] = new WeaponDef
            {
                Id = "pistol", Name = "P9 Pistool", Kind = "Pistool", Info = "Licht en snel. Voor wie graag snel herlaadt.",
                Damage = 26, HeadMult = 2.0f, Interval = 0.17f, Auto = false, Mag = 12, Reserve = 60, Reload = 1.3f,
                SpreadHip = 1.4f, SpreadAim = 0.45f, FalloffStart = 15, FalloffEnd = 45, FalloffMin = 0.55f, Range = 100,
                ZoomFov = 68, Kick = 0.02f,
            },
        };

        // ------------------------------------------------------------ Overdrive

        /// <summary>Volgorde in Overdrive = toetsen 1 t/m 6.</summary>
        public static readonly string[] ArenaOrder = { "pistol", "smg", "rifle", "shotgun", "rocket", "sniper" };
        public const string ArenaStart = "pistol";   // oneindig munitie

        /// <summary>
        /// Zelfde wapens, maar voor Overdrive: niet herladen, precies vanaf de heup en
        /// minder schade per kogel, zodat een gevecht iets langer duurt.
        /// Mag = munitie bij oppakken, Reserve = maximum dat je kunt dragen.
        /// </summary>
        static readonly Dictionary<string, WeaponDef> ArenaList = new Dictionary<string, WeaponDef>
        {
            ["pistol"] = Arena("pistol", "P9 Pistool", 12, 1.5f, 0.16f, 999, 999, 0.5f, 60, 0.008f),
            ["smg"] = Arena("smg", "Horzel SMG", 9, 1.4f, 0.065f, 80, 200, 1.8f, 62, 0.004f, 14, 45, 0.6f),
            ["rifle"] = Arena("rifle", "FF-7 Aanvalsgeweer", 14, 1.5f, 0.1f, 50, 150, 0.6f, 50, 0.006f),
            ["shotgun"] = Arena("shotgun", "Donderbus", 10, 1.2f, 0.95f, 10, 30, 7.5f, 65, 0.04f, 8, 25, 0.35f),
            ["rocket"] = Arena("rocket", "Hamer raketwerper", 100, 1f, 0.8f, 8, 30, 0f, 60, 0.03f),
            ["sniper"] = Arena("sniper", "Langboog .338", 80, 1.8f, 1.4f, 6, 20, 0f, 22, 0.04f),
        };

        static WeaponDef Arena(string id, string name, int dmg, float head, float interval, int mag, int max, float spread,
            float zoom, float kick, float fs = 60, float fe = 200, float fm = 0.8f) => new WeaponDef
        {
            Id = id, Name = name, Kind = "Overdrive", Info = "", Damage = dmg, HeadMult = head, Interval = interval, Auto = true,
            Mag = mag, Reserve = max, Reload = 0.1f, SpreadHip = spread, SpreadAim = spread * (id == "shotgun" ? 0.8f : 0.5f),
            FalloffStart = fs, FalloffEnd = fe, FalloffMin = fm, Range = 250, ZoomFov = zoom, Kick = kick,
        };

        /// <summary>Hagelkorrel i van een schot. Client en server rekenen met hetzelfde schotnummer dezelfde uit.</summary>
        public static Vector3 Pellet(Vector3 dir, int seq, int i, float spread)
        {
            var rnd = new System.Random(seq * 397 + i * 7919);
            float roll = (float)rnd.NextDouble() * 360f, off = Mathf.Sqrt((float)rnd.NextDouble()) * spread * 0.5f;
            var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.98f ? Vector3.right : Vector3.up).normalized;
            return Quaternion.AngleAxis(roll, dir) * Quaternion.AngleAxis(off, side) * dir;
        }

        // ------------------------------------------------------------

        /// <summary>Te kiezen in het wapenscherm (teammodus).</summary>
        public static bool IsValid(string id) => id != null && List.ContainsKey(id);
        public static bool IsArena(string id) => id != null && ArenaList.ContainsKey(id);

        public static WeaponDef Get(string id)
        {
            if (Modes.Arena) return IsArena(id) ? ArenaList[id] : ArenaList[ArenaStart];
            if (IsValid(id)) return List[id];
            return IsArena(id) ? ArenaList[id] : List[Default];
        }

        /// <summary>Schade na afstandsverlies en eventuele headshot.</summary>
        public static int DamageAt(string id, float dist, bool headshot)
        {
            var d = Get(id);
            float t = Mathf.Clamp01((dist - d.FalloffStart) / Mathf.Max(d.FalloffEnd - d.FalloffStart, 0.01f));
            float dmg = d.Damage * Mathf.Lerp(1f, d.FalloffMin, t);
            if (headshot) dmg *= d.HeadMult;
            return Mathf.Max(1, Mathf.RoundToInt(dmg));
        }

        /// <summary>Waarden 0..1 voor de balkjes in het wapenscherm.</summary>
        public static (string, float)[] Bars(string id)
        {
            var d = Get(id);
            return new[]
            {
                ("Schade", Mathf.Clamp(d.Damage / 90f, 0.05f, 1f)),
                ("Vuursnelheid", Mathf.Clamp(0.065f / d.Interval, 0.05f, 1f)),
                ("Bereik", Mathf.Clamp(d.FalloffEnd / 300f + 0.1f, 0.05f, 1f)),
                ("Precisie", Mathf.Clamp(1f - d.SpreadHip / 8f, 0.05f, 1f)),
                ("Magazijn", Mathf.Clamp(d.Mag / 32f, 0.05f, 1f)),
            };
        }
    }
}
