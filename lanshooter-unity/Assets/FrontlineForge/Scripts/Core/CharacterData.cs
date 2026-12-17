using System.Text;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Het eigen karakter: welke keuzes er zijn, standaardwaarden en een korte
    /// code ("1.1.1.1...") om over het netwerk te sturen. Decode() controleert
    /// alles, dus de server weert zo rare waarden van clients.
    /// Zelfde keuzes als de Godot-versie.
    /// </summary>
    public class CharacterData
    {
        public static readonly Color[] SkinColors =
        {
            new Color(0.96f, 0.8f, 0.69f), new Color(0.9f, 0.72f, 0.58f), new Color(0.78f, 0.58f, 0.42f),
            new Color(0.6f, 0.42f, 0.28f), new Color(0.44f, 0.3f, 0.2f), new Color(0.3f, 0.2f, 0.14f),
        };
        public static readonly Color[] HairColors =
        {
            new Color(0.08f, 0.07f, 0.07f), new Color(0.22f, 0.14f, 0.09f), new Color(0.4f, 0.27f, 0.15f),
            new Color(0.85f, 0.7f, 0.4f), new Color(0.6f, 0.25f, 0.1f), new Color(0.6f, 0.6f, 0.6f),
        };
        public static readonly Color[] ClothColors =
        {
            new Color(0.24f, 0.32f, 0.2f), new Color(0.72f, 0.6f, 0.42f), new Color(0.4f, 0.4f, 0.24f),
            new Color(0.42f, 0.44f, 0.46f), new Color(0.13f, 0.13f, 0.14f), new Color(0.16f, 0.22f, 0.34f),
            new Color(0.86f, 0.88f, 0.9f),
        };
        static readonly string[] SkinNames = { "Licht", "Licht getint", "Getint", "Bruin", "Donkerbruin", "Donker" };
        static readonly string[] HairNames = { "Zwart", "Donkerbruin", "Bruin", "Blond", "Rood", "Grijs" };
        static readonly string[] ClothNames = { "Bosgroen", "Woestijn", "Olijf", "Stedelijk grijs", "Zwart", "Marine", "Sneeuw" };

        public class Option
        {
            public string Key, Label;
            public string[] Names;
            public Color[] Colors;
        }

        /// <summary>Volgorde in de karaktermaker en in de code.</summary>
        public static readonly Option[] Options =
        {
            new Option { Key = "body", Label = "Postuur", Names = new[] { "Slank", "Normaal", "Stevig" } },
            new Option { Key = "height", Label = "Lengte", Names = new[] { "Klein", "Normaal", "Lang" } },
            new Option { Key = "skin", Label = "Huidskleur", Names = SkinNames, Colors = SkinColors },
            new Option { Key = "hair", Label = "Kapsel", Names = new[] { "Kaal", "Kort", "Stekels", "Hanenkam", "Lang", "Millimeter" } },
            new Option { Key = "hair_color", Label = "Haarkleur", Names = HairNames, Colors = HairColors },
            new Option { Key = "face", Label = "Gezichtshaar", Names = new[] { "Geen", "Snor", "Stoppels", "Baard" } },
            new Option { Key = "headgear", Label = "Hoofddeksel", Names = new[] { "Geen", "Helm", "Pet", "Baret", "Muts", "Helm met net" } },
            new Option { Key = "eyewear", Label = "Bril", Names = new[] { "Geen", "Zonnebril", "Stofbril" } },
            new Option { Key = "shirt", Label = "Jas", Names = ClothNames, Colors = ClothColors },
            new Option { Key = "pants", Label = "Broek", Names = ClothNames, Colors = ClothColors },
            new Option { Key = "pattern", Label = "Patroon", Names = new[] { "Effen", "Camo", "Digitale camo" } },
            new Option { Key = "vest", Label = "Vest", Names = new[] { "Geen", "Tactisch vest", "Kogelwerend vest" } },
            new Option { Key = "gloves", Label = "Handschoenen", Names = new[] { "Geen", "Zwart", "Bruin", "Vingerloos" } },
            new Option { Key = "kneepads", Label = "Kniestukken", Names = new[] { "Geen", "Ja" } },
        };

        static readonly int[] DefaultValues = { 1, 1, 1, 1, 1, 0, 5, 0, 0, 0, 1, 1, 1, 0 };

        public int[] Values = (int[])DefaultValues.Clone();

        public static CharacterData Defaults() => new CharacterData();

        public static int IndexOf(string key)
        {
            for (int i = 0; i < Options.Length; i++) if (Options[i].Key == key) return i;
            return -1;
        }

        public int this[string key]
        {
            get { int i = IndexOf(key); return i < 0 ? 0 : Values[i]; }
            set { int i = IndexOf(key); if (i >= 0) Values[i] = Mathf.Clamp(value, 0, Options[i].Names.Length - 1); }
        }

        public Color ColorOf(string key)
        {
            int i = IndexOf(key);
            var cols = Options[i].Colors;
            return cols == null ? Color.white : cols[Mathf.Clamp(Values[i], 0, cols.Length - 1)];
        }

        public string Encode()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Values.Length; i++)
            {
                if (i > 0) sb.Append('.');
                sb.Append(Values[i]);
            }
            return sb.ToString();
        }

        /// <summary>Geeft altijd een geldig karakter terug.</summary>
        public static CharacterData Decode(string code)
        {
            var d = new CharacterData();
            if (string.IsNullOrEmpty(code)) return d;
            var parts = code.Split('.');
            for (int i = 0; i < Options.Length && i < parts.Length; i++)
                if (int.TryParse(parts[i], out var v))
                    d.Values[i] = Mathf.Clamp(v, 0, Options[i].Names.Length - 1);
            return d;
        }

        public static CharacterData Randomized()
        {
            var d = new CharacterData();
            for (int i = 0; i < Options.Length; i++) d.Values[i] = Random.Range(0, Options[i].Names.Length);
            return d;
        }
    }
}
