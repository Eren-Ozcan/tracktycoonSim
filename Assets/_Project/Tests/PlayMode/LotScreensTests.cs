#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Texts;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Gameplay.Workshop;
using TrackTycoon.Player;
using TrackTycoon.Player.Screens;
using TrackTycoon.Player.Settings;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>Pause, orders and the first steps, over a lot that is being played.</summary>
    public class LotScreensTests : LotTest
    {
        const ushort Port = 47775;

        Fingers fingers;

        [UnitySetUp]
        public IEnumerator GetReady()
        {
            fingers = new Fingers(input, keyboard, mouse);
            yield break;
        }

        static LotScreens Screens => Object.FindFirstObjectByType<LotScreens>();

        [UnityTest]
        public IEnumerator Pause_StopsTheLot_AndTheHands()
        {
            yield return LookAt(Object.FindObjectsByType<Gameplay.Track.TrackPiece>(FindObjectsSortMode.None).First().transform.position, 1.2f);
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That((Time.timeScale, PlayerControl.IsOnScreen), Is.EqualTo((0f, true)));
            // Beside the page, in the middle of nothing.
            input.Set(mouse.position, Vector2.one, queueEventOnly: true);
            yield return fingers.Press(mouse.leftButton);
            Assert.That(builder.Carried == null, Is.True, "The click belongs to the screen.");
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That((Time.timeScale, PlayerControl.IsOnScreen), Is.EqualTo((1f, false)));

            yield return fingers.Press(keyboard.escapeKey);
            yield return fingers.Choose("settings");
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That(Fingers.Focused, Is.EqualTo("settings"), "One step back, not all the way.");
            yield return fingers.Choose("resume");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator NewLanguage_ReachesHands_Signs_AndCustomers()
        {
            var customer = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CustomerFigure>("Assets/_Project/Prefabs/Customers/Family.prefab"));
            customer.Show(new Verdict(0f, Complaint.TooEasy));
            yield return LookAt(Object.FindFirstObjectByType<BarrierOrder>().transform.position, 1.5f);
            var hint = Object.FindFirstObjectByType<BuildHud>().GetComponentsInChildren<UnityEngine.UI.Text>().Single(line => line.name == "Hint");
            foreach (Language language in new[] { Language.Turkish, Language.English, Language.Turkish })
            {
                SettingsKeeper.Change(settings => settings.Language = language.ToString());
                yield return null;
                yield return null;
                Assert.That(hint.text, Does.Contain(GameText.Of("key.leftButton") + ": "), "The hands");
                Assert.That(customer.GetComponentInChildren<TextMesh>().text, Is.EqualTo(GameText.Of(Complaint.TooEasy)), "The customer");
                foreach (KartGauge gauge in Object.FindObjectsByType<KartGauge>(FindObjectsSortMode.None))
                {
                    float bars = gauge.transform.Find("Visual/Fuel Back").localPosition.x - gauge.transform.Find("Visual/Fuel Back").localScale.x / 2f;
                    foreach (LocalizedText sign in gauge.GetComponentsInChildren<LocalizedText>())
                    {
                        float end = sign.transform.localPosition.x + sign.GetComponent<MeshRenderer>().localBounds.max.x;
                        Assert.That(end, Is.LessThan(bars), $"'{sign.GetComponent<TextMesh>().text}' runs into its bar.");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator InARoom_TimeGoesOn()
        {
            SessionRequest.Next = SessionRequest.Room("127.0.0.1", Port);
            yield return LoadLot();
            yield return fingers.Press(keyboard.escapeKey);
            Assert.That((Time.timeScale, PlayerControl.IsOnScreen), Is.EqualTo((1f, true)));
            Assert.That(Fingers.Text, Does.Contain(GameText.Of("pause.title-room")));
        }

        /// <summary>The screen spends money and nothing else; the truck brings the goods and hands carry them.</summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator OrderScreen_OnlyBuys()
        {
            yield return BuildSmallestLap();
            yield return LookAt(new Vector3(-20f, 0f, -27f), 3f);
            int things = Object.FindObjectsByType<Gameplay.Track.TrackPiece>(FindObjectsSortMode.None).Length;
            string road = string.Join("\n", site.Describe().Select(piece => $"{piece.Type} {piece.Place} {piece.CellX} {piece.CellZ}"));
            yield return fingers.Press(keyboard.tabKey);
            yield return fingers.Choose("buy-StartLine");
            yield return fingers.Click("buy-Barrier");
            Assert.That((day.Ordered.Single(), day.BarriersOrdered), Is.EqualTo((TrackPieceType.StartLine, 1)));
            Assert.That(business.Money, Is.EqualTo(business.Tuning.StartMoney - business.Tuning.PiecePrice - day.Workshop.Tuning.BarrierPrice));
            Assert.That(string.Join("\n", site.Describe().Select(piece => $"{piece.Type} {piece.Place} {piece.CellX} {piece.CellZ}")), Is.EqualTo(road));

            // Until the money is gone. The button stays, and says why.
            for (int i = 0; i < 12; i++)
            {
                yield return fingers.Press(keyboard.enterKey);
            }

            Assert.That(business.Money, Is.GreaterThanOrEqualTo(0).And.LessThan(day.Workshop.Tuning.BarrierPrice));
            Assert.That(Fingers.Focused, Is.EqualTo("buy-Barrier"));
            Assert.That(Fingers.Text, Does.Contain(GameText.Of(Core.Building.BuildRefusal.NotEnoughMoney)));
            int barriers = day.BarriersOrdered;
            yield return fingers.Press(keyboard.tabKey);
            Assert.That(PlayerControl.IsOnScreen, Is.False);

            yield return UseSwitch();
            yield return UseSwitch();
            Time.captureDeltaTime = 0.1f;
            float deadline = Time.time + 90f;
            while ((day.Phase != DayPhase.Evening || day.Truck.IsBusy) && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(site.Barriers.Count, Is.EqualTo(barriers));
            Assert.That(Object.FindObjectsByType<Gameplay.Track.TrackPiece>(FindObjectsSortMode.None).Length, Is.EqualTo(things + 1));
            yield return TakeFromPile(TrackPieceType.StartLine);
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator OneLine_LeadsToTheFirstDay_AndNeverComesBack()
        {
            yield return null;
            Assert.That(Screens.Guide, Is.EqualTo(GameText.Of("first.take", Player.Settings.Keys.NameOf(Player.Settings.Keys.Use))));
            yield return TakeFromPile(TrackPieceType.Straight);
            yield return null;
            Assert.That(Screens.Guide, Does.StartWith("Par\u00E7ay\u0131 arsada"));
            yield return LookAt(new Vector3(-20f, 0f, -27f), 3f);
            yield return Click(mouse.rightButton);
            yield return BuildSmallestLap();
            yield return null;
            Assert.That(Screens.Guide, Is.EqualTo(GameText.Of(Core.FirstStep.PullSwitch)));
            yield return UseSwitch();
            yield return null;
            Assert.That(Screens.Guide, Is.Empty);
            yield return UseSwitch();
            Time.captureDeltaTime = 0.1f;
            float deadline = Time.time + 90f;
            while (day.Phase != DayPhase.Evening && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            yield return null;
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Evening));
            Assert.That(Screens.Guide, Is.Empty);
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator LeavingByDay_SaysWhatIsLost()
        {
            TestFolder.UseNew();
            SessionRequest.Next = SessionRequest.Alone().FromMenu();
            yield return LoadLot();
            yield return BuildSmallestLap();
            yield return UseSwitch();
            yield return fingers.Press(keyboard.escapeKey);
            yield return fingers.Choose("menu");
            Assert.That(Fingers.Text, Does.Contain(GameText.Of("leave.day")));
            Assert.That(Fingers.Focused, Is.EqualTo("answer-1"), "Enter alone must not lose the day.");
            yield return fingers.Press(keyboard.enterKey);
            Assert.That(session.IsRunning, Is.True);
            yield return fingers.Choose("menu");
            yield return fingers.Choose("answer-0");
            yield return Fingers.Until(() => Object.FindFirstObjectByType<MainMenu>() != null, "The menu never came.");
            yield return null;
            yield return null;
            Assert.That(Fingers.Find("continue").enabledInHierarchy, Is.True);
        }
    }
}
#endif
