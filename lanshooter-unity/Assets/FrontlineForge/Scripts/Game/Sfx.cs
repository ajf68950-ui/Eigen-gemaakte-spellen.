using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Geluiden die in code worden gemaakt (geen geluidsbestanden nodig):
    /// schoten per wapen, herladen, treffer, headshot, voetstappen.
    /// Later te vervangen door echte samples.
    /// </summary>
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        static readonly List<AudioSource> Pool = new List<AudioSource>();
        static Transform _root;
        const int Rate = 22050;

        static AudioClip Make(string name, float seconds, System.Func<float, float, float> f)
        {
            if (Clips.TryGetValue(name, out var c) && c != null) return c;
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            var rnd = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)rnd.NextDouble() * 2f - 1f;
                data[i] = f(t, noise);
            }
            // zachte afronding tegen klikjes
            for (int i = 0; i < n; i++) { lp = Mathf.Lerp(lp, data[i], 0.6f); data[i] = lp; }
            c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(data, 0);
            Clips[name] = c;
            return c;
        }

        public static AudioClip Shot(string weapon)
        {
            switch (weapon)
            {
                case "sniper": return Make("shot_sniper", 0.9f, (t, n) => (n * Mathf.Exp(-t * 7f) * 0.9f + Mathf.Sin(t * 260f) * Mathf.Exp(-t * 10f) * 0.6f));
                case "smg": return Make("shot_smg", 0.25f, (t, n) => (n * Mathf.Exp(-t * 26f) * 0.7f + Mathf.Sin(t * 480f) * Mathf.Exp(-t * 40f) * 0.4f));
                case "pistol": return Make("shot_pistol", 0.3f, (t, n) => (n * Mathf.Exp(-t * 22f) * 0.75f + Mathf.Sin(t * 400f) * Mathf.Exp(-t * 30f) * 0.5f));
                case "shotgun": return Make("shot_shotgun", 0.7f, (t, n) => (n * Mathf.Exp(-t * 9f) * 0.95f + Mathf.Sin(t * 210f) * Mathf.Exp(-t * 12f) * 0.6f));
                case "rocket": return Make("shot_rocket", 0.6f, (t, n) => (n * Mathf.Exp(-t * 6f) * Mathf.Clamp01(t * 14f) * 0.5f + Mathf.Sin(t * (300f - t * 200f)) * Mathf.Exp(-t * 9f) * 0.6f));
                default: return Make("shot_rifle", 0.4f, (t, n) => (n * Mathf.Exp(-t * 16f) * 0.85f + Mathf.Sin(t * 330f) * Mathf.Exp(-t * 24f) * 0.5f));
            }
        }

        public static AudioClip Reload => Make("reload", 0.5f, (t, n) =>
            (t < 0.04f ? n * 0.5f : 0f) + (t > 0.3f && t < 0.33f ? n * 0.6f : 0f));
        public static AudioClip Hit => Make("hit", 0.08f, (t, n) => Mathf.Sin(t * 2f * Mathf.PI * 1800f) * Mathf.Exp(-t * 40f) * 0.35f);
        public static AudioClip Headshot => Make("headshot", 0.25f, (t, n) => Mathf.Sin(t * 2f * Mathf.PI * 2400f) * Mathf.Exp(-t * 14f) * 0.35f);
        public static AudioClip Step => Make("step", 0.12f, (t, n) => n * Mathf.Exp(-t * 45f) * 0.25f + Mathf.Sin(t * 500f) * Mathf.Exp(-t * 50f) * 0.2f);
        public static AudioClip Hurt => Make("hurt", 0.2f, (t, n) => n * Mathf.Exp(-t * 18f) * 0.4f + Mathf.Sin(t * 900f) * Mathf.Exp(-t * 20f) * 0.2f);
        public static AudioClip Click => Make("click", 0.05f, (t, n) => n * Mathf.Exp(-t * 120f) * 0.4f);

        // ------------------------------------------------------------ Overdrive
        static float Tone(float t, float hz) => Mathf.Sin(t * 2f * Mathf.PI * hz);
        /// <summary>Rijtje noten achter elkaar.</summary>
        static AudioClip Notes(string name, float len, float vol, params float[] hz) => Make(name, len * hz.Length + 0.25f, (t, n) =>
        {
            float v = 0;
            for (int i = 0; i < hz.Length; i++)
            {
                float u = t - i * len;
                if (u > 0) v += (Tone(u, hz[i]) + 0.35f * Tone(u, hz[i] * 2f)) * Mathf.Exp(-u * 9f) * Mathf.Clamp01(u * 200f);
            }
            return v * vol;
        });
        public static AudioClip Boom => Make("boom", 1.1f, (t, n) => n * Mathf.Exp(-t * 5f) * 0.8f + Mathf.Sin(t * (190f - t * 90f)) * Mathf.Exp(-t * 5f) * 0.8f);
        public static AudioClip Jump => Make("jump", 0.12f, (t, n) => n * Mathf.Exp(-t * 40f) * 0.15f + Tone(t, 150f + t * 900f) * Mathf.Exp(-t * 28f) * 0.15f);
        public static AudioClip Take => Notes("take", 0.05f, 0.25f, 620, 930);
        public static AudioClip TakeWeapon => Make("takeweapon", 0.3f, (t, n) => (t < 0.05f ? n * 0.5f : 0f) + (t > 0.12f && t < 0.18f ? n * 0.6f : 0f) + Tone(t, 320f) * Mathf.Exp(-t * 14f) * 0.2f);
        public static AudioClip ItemBack => Notes("itemback", 0.04f, 0.2f, 440, 660);
        public static AudioClip PowerReady => Notes("powerready", 0.13f, 0.28f, 392, 523, 659);
        public static AudioClip PowerTake => Notes("powertake", 0.09f, 0.32f, 330, 494, 659, 988);
        public static AudioClip PowerEnd => Notes("powerend", 0.11f, 0.25f, 659, 494, 330);
        public static AudioClip Medal => Notes("medal", 0.08f, 0.3f, 784, 988, 1175);
        public static AudioClip Frag => Notes("frag", 0.06f, 0.26f, 880, 1320);
        public static AudioClip LeadTaken => Notes("leadtaken", 0.1f, 0.3f, 523, 784);
        public static AudioClip LeadLost => Notes("leadlost", 0.12f, 0.3f, 440, 311);

        // ------------------------------------------------------------ Redding
        /// <summary>Roep om hulp (twee lettergrepen, drie stemmen): keelklank met een klinker eroverheen.</summary>
        public static AudioClip Help(int voice)
        {
            float pitch = new[] { 175f, 235f, 130f }[voice % 3];
            return Make("help" + voice % 3, 0.95f, (t, n) =>
            {
                float u = t < 0.42f ? t / 0.42f : (t - 0.42f) / 0.53f;                   // plek in deze lettergreep
                float env = Mathf.Clamp01(u * 12f) * Mathf.Clamp01((1f - u) * 5f);
                float hz = pitch * (t < 0.42f ? 1.1f + 0.15f * u : 1.3f - 0.35f * u);
                float v = 0;
                for (int k = 1; k <= 9; k++)                                             // boventonen, sterkst rond 700 en 1200 Hz
                {
                    float f = hz * k, a = Mathf.Exp(-Mathf.Pow((f - 700f) / 260f, 2f)) + 0.6f * Mathf.Exp(-Mathf.Pow((f - 1200f) / 300f, 2f)) + 0.25f / k;
                    v += Mathf.Sin(t * 2f * Mathf.PI * hz * k) * a;
                }
                return (v * 0.28f + n * 0.03f) * env;
            });
        }

        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, bool is2D = false)
        {
            if (clip == null) return;
            if (_root == null)
            {
                _root = new GameObject("Geluid").transform;
                Object.DontDestroyOnLoad(_root.gameObject);
            }
            AudioSource src = null;
            foreach (var s in Pool) if (s != null && !s.isPlaying) { src = s; break; }
            if (src == null)
            {
                if (Pool.Count >= 32) src = Pool[0];
                else
                {
                    src = new GameObject("bron").AddComponent<AudioSource>();
                    src.transform.SetParent(_root, false);
                    src.playOnAwake = false;
                    src.rolloffMode = AudioRolloffMode.Linear;
                    src.minDistance = 2f;
                    src.maxDistance = 90f;
                    src.dopplerLevel = 0f;
                    Pool.Add(src);
                }
            }
            src.transform.position = pos;
            src.spatialBlend = is2D ? 0f : 1f;
            src.pitch = pitch * Random.Range(0.95f, 1.05f);
            src.volume = volume;
            src.clip = clip;
            src.Play();
        }

        public static void Play2D(AudioClip clip, float volume = 1f, float pitch = 1f) => Play(clip, Vector3.zero, volume, pitch, true);
    }
}
