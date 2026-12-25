using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace TrackTycoon.Gameplay.Saving
{
    /// <summary>
    /// The folder with everything the game keeps for this player. Tests are given a folder of their own before
    /// anything is read, because every copy of the project would otherwise share the player's.
    /// </summary>
    public static class PlayerFiles
    {
        static string folder;

        public static string Folder => folder ?? RealFolder;

        internal static string RealFolder => Application.persistentDataPath;

        internal static void UseFolder(string other) => folder = other;

        /// <summary>
        /// Replaces a file in one go: whoever reads it finds the old text or the new one, never half of either,
        /// also when the computer loses power. False when the disk refuses.
        /// </summary>
        /// <param name="backup">Where the old file goes; null to forget it.</param>
        public static bool Write(string path, string text, string backup = null)
        {
            string draft = path + ".new";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var file = new FileStream(draft, FileMode.Create, FileAccess.Write))
                {
                    byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(draft, path, backup);
                }
                else
                {
                    File.Move(draft, path);
                }

                return true;
            }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{path} could not be written: {problem.Message}");
                return false;
            }
        }

        /// <summary>Null when there is no such file or it cannot be read.</summary>
        public static string Read(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{path} could not be read: {problem.Message}");
                return null;
            }
        }
    }
}
