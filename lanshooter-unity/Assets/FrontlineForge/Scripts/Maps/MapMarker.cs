using UnityEngine;

namespace FF
{
    /// <summary>Spawnplek, botpunt, spectator-start, oppakplek (Overdrive), verstopplek van een vermiste, ophaalpunt of zone in een bewerkbare map.</summary>
    public class MapMarker : MonoBehaviour
    {
        public enum Kind { SpawnTeam1, SpawnTeam2, BotPoint, Spectator, Pickup, Survivor, Rescue, Zone }
        public Kind Type = Kind.SpawnTeam1;
        [Tooltip("Alleen bij Pickup: Powerup (willekeurig), Triple, Turbo, Ghost, Shield, Regen, Mega, Health, HealthBig, Shard, Armor, ArmorHeavy, Ammo, Smg, Rifle, Shotgun, Rocket, Sniper. " +
                 "Zet je zelf geen Pickups in de map, dan kiest het spel de plekken. " +
                 "Bij Survivor (vermiste): de houding zit, lig of hurk. Bij Rescue (ophaalpunt): straal in meters;team, bijvoorbeeld 3;1. Bij Zone (modus Zones): de letter A, B of C.")]
        public string Item = "";

        /// <summary>Team (1 of 2) van een ophaalpunt uit Item ("straal;team"), anders 1.</summary>
        public static int TeamOf(string item) => (item ?? "").Trim().EndsWith(";2") ? 2 : 1;

        /// <summary>Straal van een ophaalpunt uit Item ("straal;team", punt of komma), anders 3 m.</summary>
        public static float RadiusOf(string item) =>
            float.TryParse((item ?? "").Split(';')[0].Replace(',', '.'), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float r) && r > 0f ? r : 3f;

        void OnDrawGizmos()
        {
            var p = transform.position;
            switch (Type)
            {
                case Kind.SpawnTeam1:
                case Kind.SpawnTeam2:
                    Gizmos.color = Type == Kind.SpawnTeam1 ? new Color(0.3f, 0.55f, 1f) : new Color(1f, 0.35f, 0.3f);
                    Gizmos.DrawWireCube(p + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
                    Gizmos.DrawLine(p + Vector3.up * 1.6f, p + Vector3.up * 1.6f + transform.forward * 0.8f);
                    break;
                case Kind.BotPoint:
                    Gizmos.color = new Color(1f, 0.85f, 0.2f);
                    Gizmos.DrawWireSphere(p + Vector3.up * 0.3f, 0.3f);
                    break;
                case Kind.Pickup:
                    Gizmos.color = new Color(0.7f, 0.35f, 1f);
                    Gizmos.DrawWireCube(p + Vector3.up * 0.6f, Vector3.one * 0.5f);
                    break;
                case Kind.Survivor:
                    Gizmos.color = new Color(1f, 0.55f, 0.1f);
                    Gizmos.DrawWireCube(p + Vector3.up * 0.5f, new Vector3(0.6f, 1f, 0.6f));
                    Gizmos.DrawLine(p + Vector3.up * 0.8f, p + Vector3.up * 0.8f + transform.forward * 0.7f);
                    break;
                case Kind.Rescue:
                    Gizmos.color = new Color(0.2f, 0.9f, 0.4f);
                    Gizmos.DrawWireSphere(p, RadiusOf(Item));
                    break;
                case Kind.Zone:
                    Gizmos.color = new Color(1f, 0.9f, 0.3f);
                    Gizmos.DrawWireSphere(p, GoalRules.ZoneRadius);
                    break;
                case Kind.Spectator:
                    Gizmos.color = Color.white;
                    Gizmos.DrawWireSphere(p, 0.5f);
                    Gizmos.DrawLine(p, p + transform.forward * 1.5f);
                    break;
            }
        }
    }
}
