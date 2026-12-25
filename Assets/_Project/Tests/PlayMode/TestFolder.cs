#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using NUnit.Framework.Interfaces;
using TrackTycoon.Gameplay.Saving;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Player.Settings;
using TrackTycoon.Tests;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(TestFolder))]

namespace TrackTycoon.Tests
{
    /// <summary>
    /// Every test run works in a folder of its own, speaks Turkish and is heard on this computer only. Every copy of
    /// the project shares the folder of the player, so nothing here may ever write there.
    /// </summary>
    public sealed class TestFolder : ITestRunCallback
    {
        static string realBefore;
        static string root;

        /// <summary>What the player's folder looked like when the run began, and what it looks like now.</summary>
        public static (string Before, string Now) RealFolder => (realBefore, DescribeRealFolder());

        public void RunStarted(ITest testsToRun)
        {
            realBefore = DescribeRealFolder();
            root = Path.Combine(Path.GetTempPath(), "TrackTycoonTests", Guid.NewGuid().ToString("N"));
            SessionTransport.OnlyThisComputer = true;
            UseNew();
        }

        public void RunFinished(ITestResult testResults)
        {
            SessionTransport.OnlyThisComputer = false;
            Use(null);
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }

        public void TestStarted(ITest test)
        {
        }

        public void TestFinished(ITestResult result)
        {
        }

        /// <summary>A player who has never played, with a Turkish computer.</summary>
        public static string UseNew()
        {
            string folder = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "settings.json"), "{\"Language\":\"Turkish\"}");
            Use(folder);
            return folder;
        }

        public static void Use(string folder)
        {
            PlayerFiles.UseFolder(folder);
            SettingsKeeper.Load();
        }

        static string DescribeRealFolder()
        {
            string saves = Path.Combine(PlayerFiles.RealFolder, "Saves");
            string[] files = Directory.Exists(saves) ? Directory.GetFiles(saves, "*", SearchOption.AllDirectories) : Array.Empty<string>();
            return string.Join("\n", files.Concat(Directory.GetFiles(PlayerFiles.RealFolder, "settings.json*"))
                .OrderBy(file => file, StringComparer.Ordinal)
                .Select(file => $"{file} {File.GetLastWriteTimeUtc(file):O} {Convert.ToBase64String(File.ReadAllBytes(file))}"));
        }
    }
}
#endif
