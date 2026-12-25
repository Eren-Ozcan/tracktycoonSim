using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TrackTycoon.Core.Settings;
using TrackTycoon.Core.Texts;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Player.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>
    /// Everything counts at once, except the window: a size the screen cannot show would leave the player in the dark,
    /// so it has to be confirmed and goes back by itself otherwise.
    /// </summary>
    sealed class SettingsPage : Page
    {
        const float SecondsToConfirm = 15f;

        static readonly Dictionary<Language, string> LanguageNames = new Dictionary<Language, string>
        {
            // Each in its own language, for somebody who cannot read the one that is set.
            { Language.Turkish, "T\u00FCrk\u00E7e" },
            { Language.English, "English" },
        };

        WindowMode mode;
        Vector2Int size;
        Button apply;

        public SettingsPage()
        {
            ForgetWindow();
        }

        static GameSettings Current => SettingsKeeper.Current;

        void ForgetWindow()
        {
            mode = Current.WindowMode;
            size = ScreenSize.Of(Current);
        }

        public override void Build(VisualElement panel)
        {
            panel.Add("title", GameText.Of("settings.title"));
            VisualElement list = panel.AddScroll();
            list.Add("section", GameText.Of("settings.game"));
            list.AddChoice("language", GameText.Of("settings.language"), LanguageNames[GameText.Language], by =>
            {
                Language next = Next(Values<Language>(), GameText.Language, by);
                // This builds the page anew, in that language.
                Focus = "language";
                SettingsKeeper.Change(settings => settings.Language = next.ToString());
                return LanguageNames[next];
            });
            list.AddNumber("look-speed", GameText.Of("settings.look-speed"), Current.LookSpeed, GameSettings.SlowestLook, GameSettings.FastestLook, 0.05f,
                value => GameText.Of("ui.percent", Mathf.RoundToInt(value * 100f)), value => SettingsKeeper.Change(settings => settings.LookSpeed = value));
            list.AddSwitch("invert", GameText.Of("settings.invert"), Current.InvertLook, isOn => SettingsKeeper.Change(settings => settings.InvertLook = isOn));
            list.AddNumber("view", GameText.Of("settings.view"), Current.FieldOfView, GameSettings.NarrowestView, GameSettings.WidestView, 5f,
                value => value.ToString("0", CultureInfo.InvariantCulture) + "\u00B0", value => SettingsKeeper.Change(settings => settings.FieldOfView = value));
            list.AddButton("reset-game", GameText.Of("settings.reset-game"), ResetGame);

            list.Add("section", GameText.Of("settings.screen"));
            list.AddChoice("window", GameText.Of("settings.window"), GameText.Of(mode), by =>
            {
                mode = Next(Values<WindowMode>(), mode, by);
                ShowApply();
                return GameText.Of(mode);
            });
            list.AddChoice("size", GameText.Of("settings.size"), Write(size), by =>
            {
                size = Next(ScreenSize.All, size, by);
                ShowApply();
                return Write(size);
            });
            list.AddSwitch("vsync", GameText.Of("settings.vsync"), Current.VSync, isOn =>
            {
                SettingsKeeper.Change(settings => settings.VSync = isOn);
                ScreenSize.Apply(Current);
            });
            apply = list.AddButton("apply", GameText.Of("settings.apply"), TryWindow);
            ShowApply();
            list.AddButton("reset-screen", GameText.Of("settings.reset-screen"), ResetScreen);

            list.Add("section", GameText.Of("settings.keys"));
            list.AddButton("keys", GameText.Of("settings.change-keys"), () => Go(new KeysPage()));
            panel.AddButton("back", GameText.Of("ui.back"), () => Host.Close(this));
        }

        static T[] Values<T>() => (T[])Enum.GetValues(typeof(T));

        static T Next<T>(IReadOnlyList<T> values, T now, int by)
        {
            int index = values.ToList().IndexOf(now);
            return values[index < 0 ? 0 : (index + by + values.Count) % values.Count];
        }

        static string Write(Vector2Int size) => $"{size.x} x {size.y}";

        bool IsWindowNew => mode != Current.WindowMode || size != ScreenSize.Of(Current);

        void ShowApply() => apply.EnableInClassList("quiet", !IsWindowNew);

        void ResetGame()
        {
            var usual = new GameSettings();
            SettingsKeeper.Change(settings =>
            {
                settings.Language = usual.Language;
                settings.LookSpeed = usual.LookSpeed;
                settings.InvertLook = usual.InvertLook;
                settings.FieldOfView = usual.FieldOfView;
            });
            Host.Rebuild();
        }

        void ResetScreen()
        {
            var usual = new GameSettings();
            mode = usual.WindowMode;
            size = ScreenSize.Native;
            SettingsKeeper.Change(settings => settings.VSync = usual.VSync);
            ScreenSize.Apply(Current);
            Host.Rebuild();
            TryWindow();
        }

        /// <summary>Shows the new window at once and keeps it only when the player says that it can be seen.</summary>
        void TryWindow()
        {
            if (!IsWindowNew)
            {
                return;
            }

            void Set(GameSettings settings)
            {
                settings.Window = mode.ToString();
                settings.Width = size.x;
                settings.Height = size.y;
            }

            var wanted = new GameSettings { VSync = Current.VSync };
            Set(wanted);
            ScreenSize.Apply(wanted);
            Go(new QuestionPage(() => GameText.Of("settings.keep-title"), () => GameText.Of("settings.keep-text", GameText.Of(mode), Write(size)), SecondsToConfirm)
                .Answer("settings.keep", () =>
                {
                    SettingsKeeper.Change(Set);
                    Host.Rebuild();
                })
                .Answer("settings.undo", () =>
                {
                    ScreenSize.Apply(Current);
                    ForgetWindow();
                    Host.Rebuild();
                }));
        }
    }
}
