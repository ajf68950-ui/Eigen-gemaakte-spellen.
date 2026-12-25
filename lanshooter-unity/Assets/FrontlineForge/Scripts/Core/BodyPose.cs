using UnityEngine;

namespace FF
{
    /// <summary>
    /// Houding van een speler. Alles wat ervan afhangt (ooghoogte, trefvlakken, model) komt
    /// hier vandaan, zodat de camera, de server en wat anderen zien altijd gelijk lopen.
    /// Low: 0 = staan, 1 = hurken, 2 = liggen; ertussenin = onderweg.
    /// Lean: -1 = helemaal naar links leunen, +1 = naar rechts.
    /// </summary>
    public struct BodyPose
    {
        public float Low, Lean, Yaw;

        public BodyPose(float low, float lean, float yaw) { Low = low; Lean = lean; Yaw = yaw; }

        public const float Crouched = 1f, Prone = 2f;
        public const float LeanSide = 0.40f;       // zo ver gaan hoofd en ogen opzij (m)
        public const float LeanRoll = 10f;         // graden dat het beeld meekantelt
        public const float StandHeight = 1.8f, CrouchHeight = 1.25f, ProneHeight = 0.66f;
        public const float ProneBehind = 1.5f;     // zo ver steken je benen achter je uit

        public static BodyPose Lerp(BodyPose a, BodyPose b, float f) =>
            new BodyPose(Mathf.Lerp(a.Low, b.Low, f), Mathf.Lerp(a.Lean, b.Lean, f), Mathf.LerpAngle(a.Yaw, b.Yaw, f));

        /// <summary>Waarde bij staan, hurken en liggen, vloeiend ertussen.</summary>
        static Vector3 Mix(float low, Vector3 stand, Vector3 crouch, Vector3 prone) =>
            low <= 1f ? Vector3.Lerp(stand, crouch, low) : Vector3.Lerp(crouch, prone, low - 1f);

        /// <summary>Hoeveel het leunen telt: liggend niet.</summary>
        public float LeanNow => Mathf.Clamp(Lean, -1f, 1f) * Mathf.Clamp01(2f - Low);

        Vector3 World(Vector3 feet, Vector3 local, float side)
        {
            float l = LeanNow;
            local.x += l * side;
            local.y -= Mathf.Abs(l) * side * 0.18f;    // schuin = ook iets lager
            return feet + Quaternion.Euler(0, Yaw, 0) * local;
        }

        public Vector3 Eye(Vector3 feet) => World(feet, Mix(Low, new Vector3(0, 1.64f, 0), new Vector3(0, 1.22f, 0), new Vector3(0, 0.46f, 0.2f)), LeanSide);
        /// <summary>Ogen zonder leunen (om te kijken hoeveel ruimte er opzij is).</summary>
        public Vector3 EyeUpright(Vector3 feet) => new BodyPose(Low, 0, Yaw).Eye(feet);

        /// <summary>
        /// Raakt deze straal de speler? Hoofd = bol, romp en benen = capsules. Zelfde maten
        /// als CharacterRig.
        /// </summary>
        public bool RayHits(Vector3 o, Vector3 d, Vector3 feet, out float t, out bool head)
        {
            t = float.MaxValue; head = false;
            var headC = World(feet, Mix(Low, new Vector3(0, 1.68f, 0), new Vector3(0, 1.3f, 0), new Vector3(0, 0.49f, 0.11f)), LeanSide);
            var chest = World(feet, Mix(Low, new Vector3(0, 1.38f, 0), new Vector3(0, 1.02f, 0), new Vector3(0, 0.21f, -0.02f)), 0.27f);
            var hip = World(feet, Mix(Low, new Vector3(0, 0.95f, 0), new Vector3(0, 0.62f, 0), new Vector3(0, 0.22f, -0.5f)), 0.13f);
            var foot = World(feet, Mix(Low, new Vector3(0, 0.25f, 0), new Vector3(0, 0.25f, 0.17f), new Vector3(0, 0.18f, -1.3f)), 0f);
            float r = Low <= 1f ? 0.32f : Mathf.Lerp(0.32f, 0.23f, Low - 1f);

            float th = RaySphere(o, d, headC, 0.17f);
            float tb = Nearest(RayCapsule(o, d, hip, chest, r), RayCapsule(o, d, foot, hip, r));
            if (th >= 0 && (tb < 0 || th <= tb)) { t = th; head = true; return true; }
            if (tb < 0) return false;
            t = tb;
            // Staand en gehurkt steekt de romp-capsule tot in de hals: daarboven is ook hoofd.
            if (Low < 1.2f) head = (o + d * tb).y - feet.y > Mathf.Lerp(Weapons.HeadHeight, Weapons.CrouchHeadHeight, Low);
            return true;
        }

        static float Nearest(float a, float b) => a < 0 ? b : b < 0 ? a : Mathf.Min(a, b);

        static float RaySphere(Vector3 ro, Vector3 rd, Vector3 c, float r)
        {
            var oc = ro - c;
            float b = Vector3.Dot(oc, rd), cc = Vector3.Dot(oc, oc) - r * r, h = b * b - cc;
            if (h < 0) return -1;
            float t = -b - Mathf.Sqrt(h);
            return t >= 0 ? t : -1;
        }

        static float RayCapsule(Vector3 ro, Vector3 rd, Vector3 pa, Vector3 pb, float r)
        {
            Vector3 ba = pb - pa, oa = ro - pa;
            float baba = Vector3.Dot(ba, ba), bard = Vector3.Dot(ba, rd), baoa = Vector3.Dot(ba, oa);
            float rdoa = Vector3.Dot(rd, oa), oaoa = Vector3.Dot(oa, oa);
            float a = baba - bard * bard, b = baba * rdoa - baoa * bard, c = baba * oaoa - baoa * baoa - r * r * baba;
            float y = baoa;
            if (a > 1e-6f)
            {
                float h = b * b - a * c;
                if (h < 0f) return -1;
                float t = (-b - Mathf.Sqrt(h)) / a;
                y = baoa + t * bard;
                if (y > 0f && y < baba) return t >= 0 ? t : -1;
            }
            else if (c > 0f) return -1;                 // evenwijdig aan de as en ernaast
            else y = bard > 0f ? 0f : baba;             // recht van voren of van achteren: eerst de dop
            return RaySphere(ro, rd, y <= 0f ? pa : pb, r);
        }
    }
}
