using System;
using System.IO;
using TrackTycoon.Core.Saving;
using UnityEngine;

namespace TrackTycoon.Gameplay.Saving
{
    public enum SaveState
    {
        /// <summary>There is no saved lot.</summary>
        None,
        Good,
        /// <summary>The last file cannot be used, but the one before it can.</summary>
        FromBackup,
        Damaged,
        /// <summary>Written by a newer version of the game. It is never read and never replaced without asking.</summary>
        Newer,
    }

    /// <summary>
    /// The one saved lot of this player: a file, and the one before it as a backup. What a lot consists of is
    /// decided in <see cref="LotSave"/>, and whether a file can be trusted in <see cref="LotSaveCheck"/>.
    /// </summary>
    public sealed class SaveStore
    {
        readonly string file;
        readonly string backup;

        public SaveStore(string folder)
        {
            file = Path.Combine(folder, "Saves", "lot.json");
            backup = Path.Combine(folder, "Saves", "lot.backup.json");
        }

        public static SaveStore OfThisPlayer() => new SaveStore(PlayerFiles.Folder);

        /// <summary>When the lot was saved last. Only meaningful when there is one.</summary>
        public DateTime SavedAt(SaveState state) => File.GetLastWriteTime(state == SaveState.FromBackup ? backup : file);

        /// <summary>The saved lot, or the one before it when the last one is damaged. Null unless the state is good.</summary>
        /// <param name="problemOf">What keeps a save from being played, or null; without it no lot is asked.</param>
        public LotSave Read(out SaveState state, Func<LotSave, string> problemOf = null)
        {
            problemOf = problemOf ?? (save => LotSaveCheck.ProblemOf(save, LotSaveCheck.AnyLot));
            LotSave found = Read(file, problemOf, out state);
            // A newer file is not damaged. Going back to an older one would sooner or later overwrite it.
            if (state == SaveState.Good || state == SaveState.Newer)
            {
                return found;
            }

            SaveState first = state;
            found = Read(backup, problemOf, out state);
            if (state == SaveState.Good)
            {
                state = SaveState.FromBackup;
                return found;
            }

            state = state == SaveState.None ? first : state;
            return null;
        }

        /// <summary>False when the disk refuses; then the old file is still there.</summary>
        public bool Write(LotSave save)
        {
            save.Version = LotSave.CurrentVersion;
            // A damaged file must not push out the good one before it.
            Read(file, problem => LotSaveCheck.ProblemOf(problem, LotSaveCheck.AnyLot), out SaveState before);
            bool isWorthKeeping = before == SaveState.Good || before == SaveState.Newer;
            return PlayerFiles.Write(file, JsonUtility.ToJson(save, true), isWorthKeeping ? backup : null);
        }

        static LotSave Read(string path, Func<LotSave, string> problemOf, out SaveState state)
        {
            string text = PlayerFiles.Read(path);
            if (text == null)
            {
                state = File.Exists(path) ? SaveState.Damaged : SaveState.None;
                return null;
            }

            LotSave save;
            try
            {
                save = JsonUtility.FromJson<LotSave>(text);
            }
            catch (ArgumentException)
            {
                save = null;
            }

            if (save != null && save.Version > LotSave.CurrentVersion)
            {
                state = SaveState.Newer;
                return null;
            }

            if (save != null && save.Version > 0)
            {
                save.Upgrade();
            }

            string problem = save == null ? "not readable" : problemOf(save);
            state = problem == null ? SaveState.Good : SaveState.Damaged;
            if (problem != null)
            {
                Debug.LogWarning($"{path} is damaged: {problem}.");
            }

            return problem == null ? save : null;
        }
    }
}
