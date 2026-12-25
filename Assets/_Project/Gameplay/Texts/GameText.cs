using System;
using System.Collections.Generic;
using System.Globalization;
using TrackTycoon.Core.Texts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Texts
{
    /// <summary>
    /// Every text a player can read, in the language that is chosen. The texts are in tr.json and en.json; code
    /// and scenes know only their names.
    /// </summary>
    public static class GameText
    {
        const string Folder = "Texts/";

        static readonly Dictionary<Language, TextTable> Tables = new Dictionary<Language, TextTable>();
        static Language language = UsualLanguage;

        /// <summary>Raised after the language has changed. Whatever shows a text writes it anew.</summary>
        public static event Action Changed;

        /// <summary>The language of the computer when the game speaks it, otherwise English.</summary>
        public static Language UsualLanguage => Application.systemLanguage == SystemLanguage.Turkish ? Language.Turkish : Language.English;

        public static Language Language
        {
            get => language;
            set
            {
                if (language != value)
                {
                    language = value;
                    Changed?.Invoke();
                }
            }
        }

        public static string FileOf(Language language) => Folder + (language == Language.Turkish ? "tr" : "en");

        /// <param name="values">What stands in the text as {0}, {1} and so on.</param>
        public static string Of(string key, params object[] values)
        {
            if (!TryGet(key, out string text))
            {
                Debug.LogError($"No text '{key}' in {FileOf(language)}.");
                return key;
            }

            return values.Length > 0 ? string.Format(CultureInfo.InvariantCulture, text, values) : text;
        }

        /// <summary>The name of a value, such as a piece or a refusal. Its key is the type and the value.</summary>
        public static string Of(Enum value) => Of(KeyOf(value));

        public static string KeyOf(Enum value) => $"{value.GetType().Name}.{value}";

        public static bool TryGet(string key, out string text) => TableOf(language).TryGet(key, out text);

        static TextTable TableOf(Language wanted)
        {
            if (!Tables.TryGetValue(wanted, out TextTable table))
            {
                table = TextTable.Parse(Resources.Load<TextAsset>(FileOf(wanted)).text);
                Tables.Add(wanted, table);
            }

            return table;
        }
    }
}
