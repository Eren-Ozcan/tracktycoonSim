using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TrackTycoon.Core.Texts
{
    public enum Language
    {
        Turkish,
        English,
    }

    /// <summary>
    /// All texts of one language, read from a flat JSON object of names and texts. Stricter than JSON has to be:
    /// a name that comes twice is an error, because the second text would silently win.
    /// </summary>
    public sealed class TextTable
    {
        readonly Dictionary<string, string> texts = new Dictionary<string, string>();
        readonly string json;
        int at;

        TextTable(string json)
        {
            this.json = json;
        }

        public IEnumerable<string> Keys => texts.Keys;

        public bool TryGet(string key, out string text) => texts.TryGetValue(key, out text);

        public static TextTable Parse(string json)
        {
            var table = new TextTable(json);
            table.Read();
            return table;
        }

        void Read()
        {
            Expect('{');
            if (Next() != '}')
            {
                do
                {
                    string key = ReadText();
                    Expect(':');
                    if (!texts.TryAdd(key, ReadText()))
                    {
                        throw Wrong($"'{key}' comes twice");
                    }
                }
                while (Next() == ',' && Step());
            }

            Expect('}');
            if (Next() != '\0')
            {
                throw Wrong("something follows the end");
            }
        }

        /// <summary>The next character that is not a space, without going past it; zero at the end.</summary>
        char Next()
        {
            while (at < json.Length && (char.IsWhiteSpace(json[at]) || json[at] == '\uFEFF'))
            {
                at++;
            }

            return at < json.Length ? json[at] : '\0';
        }

        bool Step()
        {
            at++;
            return true;
        }

        void Expect(char wanted)
        {
            if (Next() != wanted)
            {
                throw Wrong($"'{wanted}' is missing");
            }

            at++;
        }

        string ReadText()
        {
            Expect('"');
            var text = new StringBuilder();
            while (at < json.Length && json[at] != '"')
            {
                char letter = json[at++];
                text.Append(letter == '\\' ? ReadEscape() : letter);
            }

            if (at >= json.Length)
            {
                throw Wrong("a text never ends");
            }

            at++;
            return text.ToString();
        }

        char ReadEscape()
        {
            char letter = at < json.Length ? json[at++] : '\0';
            switch (letter)
            {
                case 'n': return '\n';
                case 't': return '\t';
                case '"':
                case '\\':
                case '/': return letter;
                case 'u' when at + 4 <= json.Length && ushort.TryParse(json.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code):
                    at += 4;
                    return (char)code;
                default: throw Wrong("an unknown escape");
            }
        }

        FormatException Wrong(string what) => new FormatException($"{what}, at character {at}");
    }
}
