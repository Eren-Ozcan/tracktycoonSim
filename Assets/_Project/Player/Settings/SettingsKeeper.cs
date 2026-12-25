using System;
using System.IO;
using TrackTycoon.Core.Settings;
using TrackTycoon.Gameplay.Saving;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;

namespace TrackTycoon.Player.Settings
{
    /// <summary>
    /// What the player has set: read once when the game starts, written after every change, in a file apart from the
    /// saved lot. A file that cannot be read counts as none.
    /// </summary>
    public static class SettingsKeeper
    {
        public static GameSettings Current { get; private set; } = new GameSettings();

        public static event Action Changed;

        static string FilePath => Path.Combine(PlayerFiles.Folder, "settings.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Load();
            ScreenSize.Apply(Current);
        }

        internal static void Load()
        {
            string text = PlayerFiles.Read(FilePath);
            Current = Parse(text) ?? new GameSettings();
            Use();
        }

        static GameSettings Parse(string text)
        {
            try
            {
                return string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<GameSettings>(text)?.Checked();
            }
            catch (ArgumentException)
            {
                Debug.LogWarning($"{FilePath} cannot be read; everything is set as usual.");
                return null;
            }
        }

        public static void Change(Action<GameSettings> change)
        {
            change(Current);
            Current.Checked();
            PlayerFiles.Write(FilePath, JsonUtility.ToJson(Current, true));
            Use();
        }

        static void Use()
        {
            GameText.Language = Current.LanguageOr(GameText.UsualLanguage);
            Changed?.Invoke();
        }
    }
}
