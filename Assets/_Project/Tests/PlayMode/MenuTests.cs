#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TrackTycoon.Core.Settings;
using TrackTycoon.Core.Texts;
using TrackTycoon.Gameplay.Saving;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Player;
using TrackTycoon.Player.Screens;
using TrackTycoon.Player.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TrackTycoon.Tests
{
    /// <summary>The menu as a player uses it, with arrow keys and Enter or with the mouse.</summary>
    public class MenuTests
    {
        const string LotPath = "Assets/_Project/Scenes/BuildLot.unity";
        const string ThisComputer = "127.0.0.1";
        const ushort Port = 47774;

        readonly InputTestFixture input = new InputTestFixture();
        Keyboard keyboard;
        Fingers fingers;
        string folder;

        string SaveFile => Path.Combine(folder, "Saves", "lot.json");
        static LotSession Lot => UnityEngine.Object.FindFirstObjectByType<LotSession>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            fingers = new Fingers(input, keyboard, InputSystem.AddDevice<Mouse>());
            folder = TestFolder.UseNew();
            yield return OpenMenu();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (LotSession lot in UnityEngine.Object.FindObjectsByType<LotSession>(FindObjectsSortMode.None))
            {
                lot.Close();
            }

            yield return null;
            // Leaves no menu behind that would listen to the next test's keys.
            yield return OpenMenu();
            TestFolder.UseNew();
            input.TearDown();
        }

        static IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            yield return null;
        }

        static IEnumerator WaitForTheLot() => Fingers.Until(() => LotPlayer.Local != null, "Nobody came onto the lot.");

        static IEnumerator WaitForTheMenu()
        {
            yield return Fingers.Until(() => UnityEngine.Object.FindFirstObjectByType<MainMenu>() != null, "The menu never came back.");
            yield return null;
            yield return null;
        }

        static bool IsEnabled(string name) => Fingers.Find(name).enabledInHierarchy;

        [UnityTest]
        public IEnumerator NewPlayer_StartsALot_LeavesIt_AndGoesOnWithIt()
        {
            Assert.That(IsEnabled("continue"), Is.False);
            Assert.That(Fingers.Focused, Is.EqualTo("new"), "The first thing that can be done has the focus.");
            Assert.That(Fingers.Text, Does.Contain("Kay\u0131tl\u0131 oyun yok"));
            yield return fingers.Press(keyboard.enterKey);
            yield return WaitForTheLot();
            Assert.That(Lot.IsKept, Is.True);
            Assert.That(Lot.Request.IsShared, Is.False);
            Lot.Link.Order(Core.Day.Goods.Barrier);

            yield return fingers.Press(keyboard.escapeKey);
            Assert.That(Time.timeScale, Is.Zero);
            yield return fingers.Choose("menu");
            yield return WaitForTheMenu();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(File.Exists(SaveFile), Is.True);
            Assert.That(IsEnabled("continue"), Is.True);

            yield return fingers.Click("continue");
            yield return WaitForTheLot();
            Assert.That(Lot.Day.BarriersOrdered, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NewGame_AsksBeforeItReplacesASavedLot()
        {
            yield return fingers.Choose("new");
            yield return WaitForTheLot();
            Lot.Link.Order(Core.Day.Goods.Barrier);
            Assert.That(Lot.SaveBeforeLeaving(), Is.True);
            Lot.Close();
            yield return OpenMenu();
            string saved = File.ReadAllText(SaveFile);

            yield return fingers.Choose("new");
            Assert.That(Fingers.Focused, Is.EqualTo("answer-1"), "Enter alone must not replace anything.");
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That(Fingers.Focused, Is.EqualTo("new"), "Back where the player was.");
            yield return fingers.Choose("new");
            yield return fingers.Choose("answer-0");
            yield return WaitForTheLot();
            Assert.That(Lot.Day.BarriersOrdered, Is.Zero);
            Assert.That(File.ReadAllText(SaveFile), Is.EqualTo(saved), "Nothing is replaced before the new lot is saved.");
        }

        [UnityTest]
        public IEnumerator SaveThatCannotBeRead_IsSaid_AndLeftAlone([Values("broken", "{\"Version\": 99}")] string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SaveFile));
            File.WriteAllText(SaveFile, text);
            yield return OpenMenu();
            Assert.That(IsEnabled("continue"), Is.False);
            Assert.That(IsEnabled("room"), Is.False);
            Assert.That(Fingers.Text, Does.Contain(GameText.Of(text == "broken" ? SaveState.Damaged : SaveState.Newer)));

            // Also when somebody gets past the menu.
            SessionRequest.Next = SessionRequest.Alone().FromMenu();
            yield return SceneManager.LoadSceneAsync(Lots.LotScene);
            yield return WaitForTheMenu();
            Assert.That(Fingers.Text, Does.Contain(GameText.Of(text == "broken" ? SessionEnd.SaveDamaged : SessionEnd.SaveNewer)));
            Assert.That(File.ReadAllText(SaveFile), Is.EqualTo(text));
        }

        /// <summary>The menu asks for a room that everybody in the network can reach. Tests refuse it, so nothing ever listens.</summary>
        [UnityTest]
        public IEnumerator OnlyThatButton_OpensARoomToOthers()
        {
            Assert.That(SessionTransport.OnlyThisComputer, Is.True);
            yield return fingers.Choose("room");
            Assert.That(Fingers.Text, Does.Contain("Windows"), "The firewall is explained before it asks.");
            Assert.That(ListenersOn(Lots.Port), Is.Empty, "Looking at the page opens nothing.");
            yield return fingers.GoTo("open");
            LogAssert.Expect(LogType.Error, new Regex("could not be opened"));
            input.Press(keyboard.enterKey, queueEventOnly: true);
            yield return Fingers.Until(() => SessionRequest.Next != null, "The room was never asked for.");
            Assert.That((SessionRequest.Next.Address, SessionRequest.Next.Port, SessionRequest.Next.IsJoin), Is.EqualTo(("0.0.0.0", Lots.Port, false)));
            yield return null;
            input.Release(keyboard.enterKey, queueEventOnly: true);
            yield return Fingers.Until(() => Fingers.Text.Contains(GameText.Of(SessionEnd.NotOpened)), "The player is never told.");
            Assert.That(ListenersOn(Lots.Port), Is.Empty);
        }

        static SessionSettings Lots => UnityEditor.AssetDatabase.LoadAssetAtPath<SessionSettings>("Assets/_Project/Data/SessionSettings.asset");

        static string[] ListenersOn(ushort port) => IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners()
            .Where(end => end.Port == port)
            .Select(end => end.Address.ToString())
            .ToArray();

        /// <summary>Both lots are in this game, so the room has to give up its screens for the guest's.</summary>
        [UnityTest]
        public IEnumerator Guest_ComesBackWithTheReason_WhenTheRoomCloses()
        {
            SessionRequest.Next = SessionRequest.Room(ThisComputer, Port);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(LotPath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return WaitForTheLot();
            LotSession host = Lot;
            UnityEngine.Object.Destroy(Fingers.Host.gameObject);
            yield return null;

            SessionRequest.Next = SessionRequest.Join(ThisComputer, Port).FromMenu();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(LotPath, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            LotSession guest = SceneManager.GetSceneAt(SceneManager.sceneCount - 1).GetRootGameObjects().Select(root => root.GetComponent<LotSession>()).First(found => found != null);
            yield return Fingers.Until(() => host.PlayerCount == 2 && guest.PlayerCount == 2, "The guest never came in.");
            Assert.That(guest.IsKept, Is.False, "Only the host saves.");
            host.Close();
            yield return WaitForTheMenu();
            Assert.That(Fingers.Text, Does.Contain(GameText.Of(SessionEnd.Closed)));
            Assert.That(File.Exists(SaveFile), Is.False);
        }

        [UnityTest]
        public IEnumerator Guest_TypesAnAddress_AndCanStopWaiting()
        {
            yield return fingers.Choose("join");
            yield return fingers.Choose("join");
            Assert.That(Fingers.Text, Does.Contain(GameText.Of("join.wrong")));
            ((TextField)Fingers.Find("address")).value = $"{ThisComputer}:{Port}";
            yield return fingers.Choose("join");
            yield return Fingers.Until(() => Lot != null && Fingers.Find("cancel") != null, "There is no way back.");
            yield return fingers.Press(keyboard.escapeKey);
            yield return WaitForTheMenu();
            Assert.That(Fingers.Text, Does.Not.Contain(GameText.Of(SessionEnd.NotFound)));
        }

        [UnityTest]
        public IEnumerator Language_ChangesAtOnce_AndIsKept()
        {
            yield return fingers.Choose("settings");
            Assert.That(Fingers.Text, Does.Contain("Ayarlar"));
            yield return fingers.GoTo("language");
            yield return fingers.Press(keyboard.rightArrowKey);
            Assert.That(Fingers.Text, Does.Contain("Settings").And.Not.Contain("Ayarlar"));
            Assert.That(Fingers.Focused, Is.EqualTo("language"));
            yield return fingers.GoTo("look-speed");
            float speed = SettingsKeeper.Current.LookSpeed;
            yield return fingers.Press(keyboard.leftArrowKey);
            Assert.That(SettingsKeeper.Current.LookSpeed, Is.EqualTo(speed - 0.05f).Within(0.001f));
            yield return fingers.GoTo("invert");
            yield return fingers.Press(keyboard.enterKey);
            Assert.That(SettingsKeeper.Current.InvertLook, Is.True);

            // As if the game was started again.
            TestFolder.Use(folder);
            Assert.That(GameText.Language, Is.EqualTo(Language.English));
            Assert.That(SettingsKeeper.Current.InvertLook, Is.True);
            Assert.That(File.Exists(SaveFile), Is.False, "Settings are no part of the save.");
        }

        [UnityTest]
        public IEnumerator NewWindow_GoesBackByItself_WhenNobodySaysThatItCanBeSeen()
        {
            WindowMode before = SettingsKeeper.Current.WindowMode;
            yield return fingers.Choose("settings");
            yield return fingers.GoTo("window");
            yield return fingers.Press(keyboard.rightArrowKey);
            Assert.That(SettingsKeeper.Current.WindowMode, Is.EqualTo(before), "Nothing is kept before it is applied.");
            yield return fingers.Choose("apply");
            Assert.That(Fingers.Focused, Is.EqualTo("answer-1"));
            yield return Fingers.Until(() => Fingers.Find("answer-1") == null, "The question stays for ever.");
            Assert.That(SettingsKeeper.Current.WindowMode, Is.EqualTo(before));
            Assert.That(Fingers.Text, Does.Contain(GameText.Of(before)));

            yield return fingers.GoTo("window");
            yield return fingers.Press(keyboard.rightArrowKey);
            yield return fingers.Choose("apply");
            yield return fingers.Choose("answer-0");
            Assert.That(SettingsKeeper.Current.WindowMode, Is.Not.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator Keys_CanBeChanged_ButNeverUsedTwice()
        {
            yield return fingers.Choose("settings");
            yield return fingers.Choose("keys");
            string use = Keys.EffectivePath(Keys.PutDown);
            yield return fingers.Choose("key-rotate");
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That(Fingers.Find("key-rotate"), Is.Not.Null, "Escape only stopped the listening.");
            Assert.That(Keys.EffectivePath(Keys.Rotate), Is.EqualTo("<Keyboard>/r"));

            yield return Bind("key-rotate", keyboard.qKey);
            Assert.That(Keys.EffectivePath(Keys.Rotate), Is.EqualTo("<Keyboard>/q"));
            Assert.That(Fingers.Text, Does.Contain("Q"));

            // Taken: first no, then yes.
            yield return Bind("key-put-down", keyboard.qKey);
            Assert.That(Fingers.Text, Does.Contain(GameText.Of("keys.taken-title")));
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That((Keys.EffectivePath(Keys.PutDown), Keys.EffectivePath(Keys.Rotate)), Is.EqualTo((use, "<Keyboard>/q")));
            yield return Bind("key-put-down", keyboard.qKey);
            yield return fingers.Choose("answer-0");
            Assert.That((Keys.EffectivePath(Keys.PutDown), Keys.EffectivePath(Keys.Rotate)), Is.EqualTo(("<Keyboard>/q", use)));

            // The arrow keys always steer too.
            yield return Bind("key-gas", keyboard.downArrowKey);
            Assert.That(Fingers.Text, Does.Contain(GameText.Of("keys.taken-title")));
            Assert.That(Keys.EffectivePath(Keys.Gas), Is.EqualTo("<Keyboard>/w"));
            yield return fingers.Press(keyboard.enterKey);

            // As if the game was started again.
            TestFolder.Use(folder);
            yield return OpenMenu();
            Assert.That((Keys.EffectivePath(Keys.PutDown), Keys.EffectivePath(Keys.Rotate)), Is.EqualTo(("<Keyboard>/q", use)));
            yield return fingers.Choose("settings");
            yield return fingers.Choose("keys");
            yield return fingers.Choose("reset");
            Assert.That((Keys.EffectivePath(Keys.PutDown), Keys.EffectivePath(Keys.Rotate)), Is.EqualTo((use, "<Keyboard>/r")));
        }

        IEnumerator Bind(string name, UnityEngine.InputSystem.Controls.KeyControl key)
        {
            yield return fingers.Choose(name);
            Assert.That(Fingers.Text, Does.Contain(GameText.Of("keys.press")));
            yield return fingers.Press(key);
            // The input system waits a moment for a better match.
            float end = Time.realtimeSinceStartup + 0.3f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }
    }
}
#endif
