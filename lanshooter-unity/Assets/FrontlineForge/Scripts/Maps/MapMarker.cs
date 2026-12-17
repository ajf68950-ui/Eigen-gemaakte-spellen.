using UnityEngine;

namespace FF
{
    /// <summary>Spawnplek, botpunt of spectator-start in een bewerkbare map.</summary>
    public class MapMarker : MonoBehaviour
    {
        public enum Kind { SpawnTeam1, SpawnTeam2, BotPoint, Spectator }
        public Kind Type = Kind.SpawnTeam1;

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
                case Kind.Spectator:
                    Gizmos.color = Color.white;
                    Gizmos.DrawWireSphere(p, 0.5f);
                    Gizmos.DrawLine(p, p + transform.forward * 1.5f);
                    break;
            }
        }
    }
}
