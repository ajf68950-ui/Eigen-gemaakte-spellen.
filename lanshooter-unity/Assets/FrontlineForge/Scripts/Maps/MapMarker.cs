using UnityEngine;

namespace FF
{
    /// <summary>Spawnplek, botpunt, spectator-start of oppakplek (Overdrive) in een bewerkbare map.</summary>
    public class MapMarker : MonoBehaviour
    {
        public enum Kind { SpawnTeam1, SpawnTeam2, BotPoint, Spectator, Pickup }
        public Kind Type = Kind.SpawnTeam1;
        [Tooltip("Alleen bij Pickup: Powerup (willekeurig), Triple, Turbo, Ghost, Shield, Regen, Mega, Health, HealthBig, Shard, Armor, ArmorHeavy, Ammo, Smg, Rifle, Shotgun, Rocket, Sniper. " +
                 "Zet je zelf geen Pickups in de map, dan kiest het spel de plekken.")]
        public string Item = "";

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
                case Kind.Spectator:
                    Gizmos.color = Color.white;
                    Gizmos.DrawWireSphere(p, 0.5f);
                    Gizmos.DrawLine(p, p + transform.forward * 1.5f);
                    break;
            }
        }
    }
}
