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
