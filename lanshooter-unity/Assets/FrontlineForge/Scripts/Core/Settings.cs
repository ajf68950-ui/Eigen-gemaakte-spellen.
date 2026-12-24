using System;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Alle instellingen van de speler (opgeslagen in PlayerPrefs) plus hulp
    /// om serverinstellingen uit de commandoregel of omgevingsvariabelen te lezen.
    /// </summary>
    public static class Settings
    {
        public const string GameName = "Frontline Forge";
        public const string Version = "0.1-unity";

        // ------------------------------------------------------------ speler
        public static string PlayerName
        {
            get => PlayerPrefs.GetString("ff.name", "Speler" + UnityEngine.Random.Range(10, 99));
            set => PlayerPrefs.SetString("ff.name", Clean(value, 20, "Speler"));
        }
        public static string TeamNameWish
        {
            get => PlayerPrefs.GetString("ff.teamname", "");
            set => PlayerPrefs.SetString("ff.teamname", Clean(value, 20, ""));
        }
        public static string LastServer
        {
            get => PlayerPrefs.GetString("ff.server", "127.0.0.1");
            set => PlayerPrefs.SetString("ff.server", value.Trim());
        }
        public static string LastWeapon
        {
            get => PlayerPrefs.GetString("ff.weapon", Weapons.Default);
            set => PlayerPrefs.SetString("ff.weapon", value);
        }
        public static string LastMap
        {
            get => PlayerPrefs.GetString("ff.map", MapRegistry.DefaultMap);
            set => PlayerPrefs.SetString("ff.map", value);
        }
        public static string LastMode
        {
            get { var m = PlayerPrefs.GetString("ff.mode", Modes.Team); return Modes.IsValid(m) ? m : Modes.Team; }
            set => PlayerPrefs.SetString("ff.mode", value);
        }
        public static int SoloBots
        {
            get => PlayerPrefs.GetInt("ff.bots", 5);
            set => PlayerPrefs.SetInt("ff.bots", Mathf.Clamp(value, 0, 23));
        }

        // ------------------------------------------------------------ besturing
        public static float MouseSensitivity
        {
            get => PlayerPrefs.GetFloat("ff.sens", 1.0f);
            set => PlayerPrefs.SetFloat("ff.sens", Mathf.Clamp(value, 0.1f, 5f));
        }
        public static float PadSensitivity
        {
            get => PlayerPrefs.GetFloat("ff.padsens", 1.0f);
            set => PlayerPrefs.SetFloat("ff.padsens", Mathf.Clamp(value, 0.1f, 5f));
        }
        public static bool InvertY
        {
            get => PlayerPrefs.GetInt("ff.invert", 0) == 1;
            set => PlayerPrefs.SetInt("ff.invert", value ? 1 : 0);
        }
        public static bool ThirdPerson
        {
            get => PlayerPrefs.GetInt("ff.third", 0) == 1;
            set => PlayerPrefs.SetInt("ff.third", value ? 1 : 0);
        }

        // ------------------------------------------------------------ beeld en geluid
        public static float Fov
        {
            get => PlayerPrefs.GetFloat("ff.fov", 80f);
            set => PlayerPrefs.SetFloat("ff.fov", Mathf.Clamp(value, 60f, 100f));
        }
        public static float Volume
        {
            get => PlayerPrefs.GetFloat("ff.volume", 0.8f);
            set { PlayerPrefs.SetFloat("ff.volume", Mathf.Clamp01(value)); AudioListener.volume = Volume; }
        }
        /// <summary>Alleen voor testen: -kwaliteit 0..2 op de opdrachtregel, zonder de bewaarde keuze te veranderen.</summary>
        static readonly int TestQuality = ArgInt("kwaliteit", null, -1);
        /// <summary>0 = Laag, 1 = Midden, 2 = Hoog.</summary>
        public static int Quality
        {
            get => TestQuality >= 0 ? Mathf.Min(TestQuality, 2) : PlayerPrefs.GetInt("ff.quality", 1);
            set => PlayerPrefs.SetInt("ff.quality", Mathf.Clamp(value, 0, 2));
        }
        public static bool Fullscreen
        {
            get => PlayerPrefs.GetInt("ff.fullscreen", 1) == 1;
            set => PlayerPrefs.SetInt("ff.fullscreen", value ? 1 : 0);
        }
        /// <summary>Hoek van de minimap: 0 rechtsboven, 1 linksboven, 2 rechtsonder, 3 linksonder, 4 uit.</summary>
        public static int MinimapCorner
        {
            get => PlayerPrefs.GetInt("ff.minimap", 0);
            set => PlayerPrefs.SetInt("ff.minimap", ((value % 5) + 5) % 5);
        }
        /// <summary>0 Klein, 1 Middel, 2 Groot.</summary>
        public static int MinimapSize
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("ff.minimapsize", 1), 0, 2);
            set => PlayerPrefs.SetInt("ff.minimapsize", ((value % 3) + 3) % 3);
        }
        /// <summary>Minimap draait mee met je kijkrichting (anders noord altijd boven).</summary>
        public static bool MinimapRotate
        {
            get => PlayerPrefs.GetInt("ff.minimaprot", 1) == 1;
            set => PlayerPrefs.SetInt("ff.minimaprot", value ? 1 : 0);
        }
        public static bool ShowFps
        {
            get => PlayerPrefs.GetInt("ff.fps", 0) == 1;
            set => PlayerPrefs.SetInt("ff.fps", value ? 1 : 0);
        }

        public static string CharacterCode
        {
            get => PlayerPrefs.GetString("ff.character", CharacterData.Defaults().Encode());
            set => PlayerPrefs.SetString("ff.character", CharacterData.Decode(value).Encode());
        }

        public static void Save() => PlayerPrefs.Save();

        public static string Clean(string s, int max, string fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            var chars = s.Trim().ToCharArray();
            var sb = new System.Text.StringBuilder();
            foreach (var c in chars)
            {
                if (char.IsControl(c) || c == '|' || c == ';') continue;
                sb.Append(c);
                if (sb.Length >= max) break;
            }
            return sb.Length == 0 ? fallback : sb.ToString();
        }

        // ------------------------------------------------------------ commandoregel / Docker
        /// <summary>
        /// Leest "-sleutel waarde" of "--sleutel=waarde" van de commandoregel,
        /// anders de omgevingsvariabele (handig in Docker), anders de standaard.
        /// </summary>
        public static string Arg(string key, string env, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                var a = args[i];
                if (a.StartsWith("--" + key + "=", StringComparison.OrdinalIgnoreCase))
                    return a.Substring(key.Length + 3);
                if (string.Equals(a, "-" + key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "--" + key, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) return args[i + 1];
                    return "true";
                }
            }
            if (!string.IsNullOrEmpty(env))
            {
                var e = Environment.GetEnvironmentVariable(env);
                if (!string.IsNullOrEmpty(e)) return e;
            }
            return fallback;
        }

        public static bool HasFlag(string key)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (string.Equals(a, "-" + key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "--" + key, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static int ArgInt(string key, string env, int fallback)
        {
            return int.TryParse(Arg(key, env, ""), out var v) ? v : fallback;
        }
    }
}
