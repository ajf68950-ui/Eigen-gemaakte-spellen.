using UnityEngine;

namespace FF
{
    /// <summary>
    /// Spelmodi. "team" = Team Deathmatch zoals altijd. "overdrive" = ieder voor
    /// zich, supersnel, met oppakbare wapens, health, armor en powerups.
    /// Teammodi met een doel: "redding", "vlag", "zones" en "laatste" (zie ServerGoals.cs).
    /// Current wordt gezet door de server (en door de client bij het welkomstbericht);
    /// Weapons.Get kiest daarmee de juiste wapentabel.
    /// </summary>
    public static class Modes
    {
        public const string Team = "team", Overdrive = "overdrive", Rescue = "redding", Flag = "vlag", Zones = "zones", LastTeam = "laatste";
        public static readonly string[] Ids = { Team, Rescue, Flag, Zones, LastTeam, Overdrive };

        public static string Current = Team;
        public static bool Arena => Current == Overdrive;
        /// <summary>Modus met doelen in de map (vermisten, vlaggen of zones).</summary>
        public static bool Goals => Current == Rescue || Current == Flag || Current == Zones;

        public static bool IsValid(string id) => System.Array.IndexOf(Ids, id) >= 0;
        public static string NameOf(string id)
        {
            switch (id)
            {
                case Overdrive: return "Overdrive";
                case Rescue: return "Redding";
                case Flag: return "Vlaggenroof";
                case Zones: return "Zones";
                case LastTeam: return "Laatste Team";
                default: return "Team Deathmatch";
            }
        }

        public static string DescriptionOf(string id)
        {
            switch (id)
            {
                case Overdrive: return "Ieder voor zich. Snel bewegen, wapens en powerups oppakken. Eerste met 30 frags wint.";
                case Rescue: return "Zoek vermiste mensen en breng ze naar jullie ophaalpunt. Eerste team met 7 geredde mensen wint.";
                case Flag: return "Pak de vlag van de ander en breng hem naar je eigen vlag. Eerste team met 3 vlaggen wint.";
                case Zones: return "Verover en bewaak zone A, B en C. Elke zone levert punten op. Eerste team met 150 punten wint.";
                case LastTeam: return "Eén leven per ronde. Het team dat overblijft wint de ronde. Eerste team met 4 rondes wint.";
                default: return "Twee teams, kies je eigen wapen. Eerste team met 50 kills wint.";
            }
        }

        public static int DefaultScoreLimit(string id)
        {
            switch (id)
            {
                case Overdrive: return 30;
                case Rescue: return 7;
                case Flag: return 3;
                case Zones: return 150;
                case LastTeam: return 4;
                default: return 50;
            }
        }
    }

    /// <summary>
    /// Getallen van Redding, Vlaggenroof, Zones en Laatste Team (GOK, later te balanceren).
    /// Zelfde waarden in goal_rules.gd (Godot) en FFGoals.h (Unreal).
    /// </summary>
    public static class GoalRules
    {
        // Redding
        public const int MinLost = 4, MaxLost = 8, MaxFollowers = 2;
        public const float FindRadius = 1.7f, FindTime = 1.5f, FollowGap = 1.3f, FollowSpeed = 6.8f;
        public const float NewLostAfter = 8f, CallEvery = 9f, CallRange = 24f;
        /// <summary>Hoeveel mensen er tegelijk vermist zijn.</summary>
        public static int LostCount(int players) => Mathf.Clamp(3 + players / 4, MinLost, MaxLost);
        // Vlaggenroof
        public const float TouchRadius = 1.3f, FlagReturn = 25f;
        /// <summary>Zonder markering in de map staat de vlag zo ver (m lopen) van de spawn.</summary>
        public const float FlagFromSpawn = 12f;
        // Zones
        public const float ZoneRadius = 4f, CaptureTime = 6f, ZonePointEvery = 2.5f;
        public const int MaxCapturers = 3;
        // Laatste Team
        public const float DuelTime = 150f, DuelPause = 5f;
        // Overal: hoogteverschil waarbij je nog bij een doel bent (zodat een verdieping hoger niet telt)
        public const float MaxHeight = 1.6f;
    }

    /// <summary>Volgorde ligt vast: gaat zo over het netwerk.</summary>
    public enum GoalKind : byte { Person, Rescue, Flag, Zone }
    /// <summary>Person: Hidden/Finding/Follow/Waiting. Flag: Home/Carried/Dropped.</summary>
    public enum GoalState : byte { Idle, Finding, Moving, Dropped }

    /// <summary>Getallen van Overdrive op één plek (GOK, later te balanceren).</summary>
    public static class ArenaRules
    {
        public const int MaxPlayers = 24;
        public const float RespawnTime = 1.5f, SpawnProtection = 1.2f;
        public const int SoftMax = 100, HardMax = 200;      // boven 100 loopt health/armor langzaam terug
        public const float ArmorAbsorb = 0.66f;
        // Beweging
        public const float Speed = 8f, CrouchSpeed = 3.5f, Jump = 6.6f, Gravity = 19f;
        public const float Friction = 6f, GroundAccel = 11f, AirAccel = 1.6f, AirControl = 3.5f, MaxSpeed = 17f;
        public const float SwitchTime = 0.2f;
        // Powerups
        public const float PowerTime = 30f, PowerFirst = 20f, PowerRespawn = 75f;
        public const float TripleMult = 3f, ShieldMult = 0.33f, TurboSpeed = 1.35f, TurboFire = 1.35f, RegenPerSec = 12f;
        // Raketten
        public const float RocketSpeed = 27f, SplashRadius = 3.4f, KnockBack = 12.5f, SelfDamage = 0.5f;
        public const int Pellets = 10;
    }

    public enum Power { Triple, Turbo, Ghost, Shield, Regen, Count }

    public enum ItemKind : byte
    {
        Health, HealthBig, Mega, Shard, Armor, ArmorHeavy, Ammo,
        Smg, Rifle, Shotgun, Rocket, Sniper,
        Triple, Turbo, Ghost, Shield, Regen,
    }

    public class ItemDef
    {
        public string Name; public Color Color; public float Respawn; public string Weapon; public int Power = -1;
        public int Amount; public string Info = "";
    }

    public static class Items
    {
        static readonly ItemDef[] Defs =
        {
            new ItemDef { Name = "Verband", Color = new Color(0.35f, 0.9f, 0.4f), Respawn = 20, Amount = 25 },
            new ItemDef { Name = "Medkit", Color = new Color(0.95f, 0.85f, 0.3f), Respawn = 25, Amount = 50 },
            new ItemDef { Name = "Megahart", Color = new Color(0.25f, 0.65f, 1f), Respawn = 45, Amount = 100, Info = "+100 health" },
            new ItemDef { Name = "Pantserplaatje", Color = new Color(0.6f, 0.75f, 0.6f), Respawn = 20, Amount = 5 },
            new ItemDef { Name = "Kogelvest", Color = new Color(1f, 0.8f, 0.2f), Respawn = 25, Amount = 50 },
            new ItemDef { Name = "Zwaar pantser", Color = new Color(1f, 0.3f, 0.2f), Respawn = 30, Amount = 100 },
            new ItemDef { Name = "Munitie", Color = new Color(0.8f, 0.6f, 0.35f), Respawn = 20 },
            new ItemDef { Name = "Horzel SMG", Color = new Color(0.9f, 0.9f, 0.5f), Respawn = 8, Weapon = "smg" },
            new ItemDef { Name = "FF-7 Aanvalsgeweer", Color = new Color(0.9f, 0.65f, 0.3f), Respawn = 8, Weapon = "rifle" },
            new ItemDef { Name = "Donderbus", Color = new Color(1f, 0.5f, 0.2f), Respawn = 8, Weapon = "shotgun" },
            new ItemDef { Name = "Hamer raketwerper", Color = new Color(1f, 0.25f, 0.15f), Respawn = 8, Weapon = "rocket" },
            new ItemDef { Name = "Langboog .338", Color = new Color(0.4f, 0.9f, 0.6f), Respawn = 8, Weapon = "sniper" },
            new ItemDef { Name = "Drieklapper", Color = new Color(0.65f, 0.3f, 1f), Power = 0, Info = "3x schade" },
            new ItemDef { Name = "Turbo", Color = new Color(1f, 0.85f, 0.1f), Power = 1, Info = "sneller lopen en schieten" },
            new ItemDef { Name = "Schim", Color = new Color(0.6f, 0.95f, 1f), Power = 2, Info = "bijna onzichtbaar" },
            new ItemDef { Name = "Bolwerk", Color = new Color(0.95f, 0.55f, 0.15f), Power = 3, Info = "veel minder schade" },
            new ItemDef { Name = "Oplader", Color = new Color(1f, 0.25f, 0.45f), Power = 4, Info = "health loopt op tot 200" },
        };

        public static ItemDef Get(ItemKind k) => Defs[Mathf.Clamp((int)k, 0, Defs.Length - 1)];
        public static ItemKind OfPower(int power) => (ItemKind)((int)ItemKind.Triple + power);
        public static ItemDef PowerDef(int power) => Get(OfPower(power));
        public static bool IsPower(ItemKind k) => k >= ItemKind.Triple;
        public static bool IsMajor(ItemKind k) => IsPower(k) || k == ItemKind.Mega || k == ItemKind.ArmorHeavy;

        public static ItemKind? OfWeapon(string weapon)
        {
            for (int i = 0; i < Defs.Length; i++) if (Defs[i].Weapon == weapon) return (ItemKind)i;
            return null;
        }

        /// <summary>Naam uit een MapMarker ("Rocket", "Mega", "Powerup"). Powerup = elke keer een willekeurige.</summary>
        public static bool TryParse(string s, out ItemKind kind, out bool randomPower)
        {
            randomPower = string.IsNullOrWhiteSpace(s) || s.Trim().ToLowerInvariant() == "powerup";
            kind = ItemKind.Triple;
            return randomPower || System.Enum.TryParse(s.Trim(), true, out kind);
        }
    }
}
