using System;
using TrackTycoon.Core.Texts;

namespace TrackTycoon.Core.Settings
{
    public enum WindowMode
    {
        /// <summary>Fills the screen without taking it over, so changing to another window is instant.</summary>
        Borderless,
        Fullscreen,
        Windowed,
    }

    /// <summary>What a player has set, in a file of its own. Fields that a file leaves out keep the values given here.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        public const float SlowestLook = 0.25f;
        public const float FastestLook = 3f;
        public const float NarrowestView = 55f;
        public const float WidestView = 90f;
        public const float UsualView = 70f;

        /// <summary>Name of a <see cref="Texts.Language"/>; empty for the one the computer uses.</summary>
        public string Language = string.Empty;
        /// <summary>Times the usual speed.</summary>
        public float LookSpeed = 1f;
        public bool InvertLook;
        /// <summary>Degrees from top to bottom.</summary>
        public float FieldOfView = UsualView;
        public string Window = nameof(WindowMode.Borderless);
        /// <summary>Zero for the size of the screen.</summary>
        public int Width;
        public int Height;
        public bool VSync = true;
        /// <summary>Changed keys, in the form of the Input System. Empty for none.</summary>
        public string Keys = string.Empty;

        public WindowMode WindowMode => Enum.TryParse(Window, out WindowMode mode) && Enum.IsDefined(typeof(WindowMode), mode) ? mode : WindowMode.Borderless;

        public Language LanguageOr(Language usual) => Enum.TryParse(Language, out Language chosen) && Enum.IsDefined(typeof(Language), chosen) ? chosen : usual;

        /// <summary>Brings everything that a file can say into the range the game can work with.</summary>
        public GameSettings Checked()
        {
            Language = Language ?? string.Empty;
            Keys = Keys ?? string.Empty;
            Window = WindowMode.ToString();
            LookSpeed = Within(LookSpeed, SlowestLook, FastestLook, 1f);
            FieldOfView = Within(FieldOfView, NarrowestView, WidestView, UsualView);
            if (Width < 640 || Height < 480 || Width > 16384 || Height > 16384)
            {
                Width = 0;
                Height = 0;
            }

            return this;
        }

        static float Within(float value, float least, float most, float usual) => float.IsNaN(value) ? usual : Math.Clamp(value, least, most);
    }
}
