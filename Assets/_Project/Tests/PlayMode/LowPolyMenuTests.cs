#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Day;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Player;
using TrackTycoon.Player.Screens;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TrackTycoon.Tests
{
    /// <summary>
    /// The lot that a new game opens from the main menu, played until it is saved and opened again.
    /// </summary>
    public class LowPolyMenuTests : LotTest
    {
        const string LotScene = "LowPolyLot";

        protected override string ScenePath => $"Assets/_Project/Scenes/{LotScene}.unity";

        Fingers fingers;

        [UnitySetUp]
        public IEnumerator OpenTheMenu()
        {
            fingers = new Fingers(input, keyboard, mouse);
            TestFolder.UseNew();
            session.Close();
            yield return null;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForTheMenu();
        }

        [UnityTearDown]
        public IEnumerator CloseTheMenu()
        {
            foreach (LotSession lot in Object.FindObjectsByType<LotSession>(FindObjectsSortMode.None))
            {
                lot.Close();
            }

            yield return null;
            // Leaves no screens behind that would listen to the next test's keys.
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            TestFolder.UseNew();
        }

        IEnumerator WaitForTheMenu()
        {
            yield return Fingers.Until(() => Object.FindFirstObjectByType<MainMenu>() != null, "The menu never came.");
            yield return null;
            yield return null;
        }

        /// <summary>The hands of the test on the lot that the menu has opened.</summary>
        IEnumerator WaitForTheLot()
        {
            yield return Fingers.Until(() => LotPlayer.Local != null, "Nobody came onto the lot.");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(LotScene));
            session = Object.FindFirstObjectByType<LotSession>();
            builder = LotPlayer.Local.Builder;
            site = builder.Site;
            day = site.GetComponent<DayManager>();
            business = day.Business;
            builder.NeedsLockedCursor = false;
            eyes = builder.GetComponentInChildren<Camera>().transform;
            builder.GetComponent<FirstPersonController>().enabled = false;
            builder.GetComponent<CharacterController>().enabled = false;
            Assert.That(session.IsKept, Is.True);
            Assert.That(session.Request.IsShared, Is.False);
        }

        IEnumerator WaitUntil(Func<bool> done, float seconds, string what)
        {
            Time.captureDeltaTime = FastForward;
            float deadline = Time.time + seconds;
            while (!done() && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(done(), Is.True, what);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator NewGame_IsSavedInTheEvening_AndComesBackAsItWas()
        {
            yield return fingers.Choose("new");
            yield return WaitForTheLot();
            yield return BuildSmallestLap();
            session.Link.Order(Goods.Barrier);
            session.Link.Order(Goods.Piece, Core.Track.TrackPieceType.WideCorner);
            yield return UseSwitch();
            yield return ServeOneCustomer(kart: 0);
            yield return WaitForSession();
            yield return UseSwitch();
            yield return WaitUntil(() => day.Phase == DayPhase.Evening, 200f, "The day never ended.");
            yield return WaitUntil(() => !day.Truck.IsBusy && !business.Customers.Any(), 150f, "The truck or the customer never left.");
            Assert.That((day.Day, site.Barriers.Count, business.LastDay.TicketsSold), Is.EqualTo((2, 1, 1)));
            string before = LotDigest.Of(session);

            yield return fingers.Press(keyboard.escapeKey);
            yield return fingers.Choose("menu");
            yield return WaitForTheMenu();
            yield return fingers.Choose("continue");
            yield return WaitForTheLot();
            Assert.That(LotDigest.Of(session), Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator Hint_NamesEscape_OnlyWhereItDoesSomething()
        {
            string withEscape = GameText.Of("ui.hint-back");
            Assert.That(Fingers.Text, Does.Contain(GameText.Of("ui.hint")).And.Not.Contain(withEscape));
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That(Fingers.Find("new"), Is.Not.Null, "Escape does nothing on the first page.");
            yield return fingers.Choose("settings");
            Assert.That(Fingers.Text, Does.Contain(withEscape));
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That(Fingers.Focused, Is.EqualTo("settings"));
        }
    }
}
#endif
