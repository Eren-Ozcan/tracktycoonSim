using UnityEngine;

namespace TrackTycoon.Player
{
    /// <summary>
    /// Whether mouse and keys move the player or a screen. While a screen is open the player stands still, and the
    /// cursor is free.
    /// </summary>
    public static class PlayerControl
    {
        public static bool IsOnScreen { get; private set; }

        /// <summary>A screen has been opened over the lot, or the last one has been closed.</summary>
        internal static void GiveToScreen(bool toScreen, bool someoneIsThere)
        {
            IsOnScreen = toScreen;
            LockCursor(!toScreen && someoneIsThere);
        }

        /// <summary>Hides the cursor for a player who walks or drives; never while a screen needs it.</summary>
        internal static void LockCursor(bool locked)
        {
            locked &= !IsOnScreen;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => IsOnScreen = false;
    }
}
