using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Settings;
using UnityEngine;

namespace TrackTycoon.Player.Settings
{
    /// <summary>The window and the screen it is on.</summary>
    static class ScreenSize
    {
        /// <summary>Every size this screen can show, the largest first.</summary>
        public static IReadOnlyList<Vector2Int> All
        {
            get
            {
                List<Vector2Int> sizes = Screen.resolutions
                    .Select(size => new Vector2Int(size.width, size.height))
                    .Append(Native)
                    .Distinct()
                    .Where(size => size.x >= 1024 && size.y >= 720)
                    .OrderByDescending(size => size.x)
                    .ThenByDescending(size => size.y)
                    .ToList();
                return sizes.Count > 0 ? sizes : new List<Vector2Int> { Native };
            }
        }

        public static Vector2Int Native => new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);

        public static Vector2Int Of(GameSettings settings) => settings.Width > 0 ? new Vector2Int(settings.Width, settings.Height) : Native;

        /// <summary>Does nothing in the Editor, where the size belongs to the Game view and the rest would be written into the project.</summary>
        public static void Apply(GameSettings settings)
        {
            if (Application.isEditor)
            {
                return;
            }

            Vector2Int size = Of(settings);
            Screen.SetResolution(size.x, size.y, ModeOf(settings.WindowMode));
            QualitySettings.vSyncCount = settings.VSync ? 1 : 0;
        }

        static FullScreenMode ModeOf(WindowMode mode)
        {
            switch (mode)
            {
                case WindowMode.Fullscreen: return FullScreenMode.ExclusiveFullScreen;
                case WindowMode.Windowed: return FullScreenMode.Windowed;
                default: return FullScreenMode.FullScreenWindow;
            }
        }
    }
}
