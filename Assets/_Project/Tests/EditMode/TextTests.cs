using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TrackTycoon.Core;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Settings;
using TrackTycoon.Core.Texts;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Saving;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrackTycoon.Tests
{
    public class TextTests
    {
        const string Root = "Assets/_Project/";
        const string TurkishLetters = "\u00E7\u011F\u0131\u00F6\u015F\u00FC\u00C7\u011E\u0130\u00D6\u015E\u00DC";

        /// <summary>Used by the low-poly lot, which is made by a script of its own.</summary>
        static readonly string[] UsedElsewhere = { "sign.orders" };

        static readonly Language[] Languages = (Language[])Enum.GetValues(typeof(Language));

        static TextTable TableOf(Language language) => TextTable.Parse(Resources.Load<TextAsset>(GameText.FileOf(language)).text);

        static string TextOf(TextTable table, string key)
        {
            table.TryGet(key, out string text);
            return text;
        }

        static IEnumerable<string> CodeFiles => new[] { "Core", "Gameplay", "Player" }
            .SelectMany(folder => Directory.GetFiles(Root + folder, "*.cs", SearchOption.AllDirectories));

        static IEnumerable<string> LinesOf(string file) => File.ReadAllLines(file).Select(line => Regex.Replace(line, @"(^|\s)//.*$", string.Empty));

        /// <summary>Names that are put together from a type and its value.</summary>
        static IEnumerable<string> NamesOfValues => new[]
            {
                typeof(BuildRefusal), typeof(TrackPieceType), typeof(ToolKind), typeof(Complaint), typeof(TrackIssueKind), typeof(SessionEnd), typeof(SaveState), typeof(WindowMode),
            }
            .SelectMany(type => Enum.GetValues(type).Cast<Enum>())
            .Concat(new Enum[] { FirstStep.AddStartLine, FirstStep.EmptyHands, FirstStep.PullSwitch })
            // These say that nothing is the matter.
            .Except(new Enum[] { BuildRefusal.None, SessionEnd.None, SaveState.Good })
            .Select(GameText.KeyOf);

        /// <summary>Everything between quotes that looks like a name, also inside another text.</summary>
        static IEnumerable<string> NamesInCode => CodeFiles
            .SelectMany(LinesOf)
            .SelectMany(line => Regex.Matches(line, "\"([a-z]+(?:-[a-z]+)*\\.[a-z-]+)\"").Select(match => match.Groups[1].Value))
            .Where(name => !name.EndsWith(".json"));

        static IEnumerable<string> NamesOnSigns()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" }))
            {
                foreach (LocalizedText sign in AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponentsInChildren<LocalizedText>(true))
                {
                    yield return sign.Key;
                }
            }

            foreach (string name in Regex.Matches(File.ReadAllText(Root + "Scenes/BuildLot.unity"), @"^  key: (\S+)", RegexOptions.Multiline).Select(match => match.Groups[1].Value))
            {
                yield return name;
            }
        }

        [Test]
        public void EveryLanguage_HasTheSameTexts()
        {
            string[] first = TableOf(Languages[0]).Keys.ToArray();
            foreach (Language language in Languages)
            {
                Assert.That(TableOf(language).Keys, Is.EquivalentTo(first), $"{language}");
            }
        }

        [Test]
        public void EveryText_HasTheSameValuesInIt_InEveryLanguage()
        {
            TextTable first = TableOf(Languages[0]);
            foreach (string key in first.Keys)
            {
                foreach (Language language in Languages)
                {
                    string text = TextOf(TableOf(language), key);
                    Assert.That(text, Is.Not.Empty, $"{language} {key}");
                    Assert.That(ValuesIn(text), Is.EqualTo(ValuesIn(TextOf(first, key))), $"{language} {key}");
                    Assert.DoesNotThrow(() => string.Format(text, "a", "b", "c", "d"), $"{language} {key}");
                }
            }
        }

        static string[] ValuesIn(string text) => Regex.Matches(text, @"\{\d+\}").Select(match => match.Value).Distinct().OrderBy(value => value).ToArray();

        [Test]
        public void EveryTextThatIsUsed_IsThere_AndNoneIsLeftOver()
        {
            string[] there = TableOf(Languages[0]).Keys.ToArray();
            string[] used = NamesInCode.Concat(NamesOfValues).Concat(NamesOnSigns()).Distinct().ToArray();
            Assert.That(used.Except(there), Is.Empty, "missing");
            string[] built = { "key.", "key-for." };
            Assert.That(there.Except(used).Except(UsedElsewhere).Where(key => !built.Any(key.StartsWith)), Is.Empty, "left over");
        }

        [Test]
        public void Code_HasNoTurkishTextInIt()
        {
            var found = CodeFiles.SelectMany(file => LinesOf(file).Where(line => line.Any(letter => TurkishLetters.IndexOf(letter) >= 0)).Select(line => $"{file}: {line}"));
            Assert.That(found, Is.Empty);
        }

        /// <summary>A sign either has a name in the text files, or it is empty until code writes on it.</summary>
        [TestCase("BuildLot")]
        [TestCase("LowPolyLot")]
        public void Signs_SayNothingOfTheirOwn(string name)
        {
            var scene = EditorSceneManager.OpenPreviewScene($"{Root}Scenes/{name}.unity");
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                foreach (TextMesh sign in roots.SelectMany(root => root.GetComponentsInChildren<TextMesh>(true)))
                {
                    AssertSaysNothing(sign);
                }

                foreach (UnityEngine.UI.Text text in roots.SelectMany(root => root.GetComponentsInChildren<UnityEngine.UI.Text>(true)))
                {
                    Assert.That(text.text, Is.Empty, text.name);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" }))
            {
                foreach (TextMesh sign in AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponentsInChildren<TextMesh>(true))
                {
                    AssertSaysNothing(sign);
                }
            }
        }

        static void AssertSaysNothing(TextMesh sign)
        {
            Assert.That(sign.text.Length == 0 || sign.GetComponent<LocalizedText>() != null, Is.True, $"{sign.name} says '{sign.text}' in every language.");
        }

        [Test]
        public void Fonts_HaveEveryLetter()
        {
            string letters = string.Concat(Languages.SelectMany(language => TableOf(language).Keys.Select(key => TextOf(TableOf(language), key)))) + TurkishLetters;
            char[] missing = letters.Distinct().Where(letter => letter > ' ').ToArray();
            var sign = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Assert.That(missing.Where(letter => !sign.HasCharacter(letter)), Is.Empty);
        }

        [Test]
        public void TextFile_IsReadStrictly()
        {
            TextTable table = TextTable.Parse("\uFEFF { \"a\" : \"1\\n\\\"2\\\" \\u0130\" , \"b\":\"\" } ");
            Assert.That(TextOf(table, "a"), Is.EqualTo("1\n\"2\" \u0130"));
            Assert.That(table.Keys, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(TextTable.Parse("{}").Keys, Is.Empty);
            foreach (string wrong in new[] { "", "{", "{\"a\":\"1\"", "{\"a\":1}", "{\"a\":\"1\",}", "{\"a\":\"1\" \"b\":\"2\"}", "{\"a\":\"1\",\"a\":\"2\"}", "{\"a\":\"1\"} x", "{\"a\":\"\\q\"}", "{\"a" })
            {
                Assert.Throws<FormatException>(() => TextTable.Parse(wrong), wrong);
            }
        }
    }
}
