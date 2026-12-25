#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Saving;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Player;
using TrackTycoon.Player.Settings;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>Plays, saves, loads the scene again and compares the lots.</summary>
    public class SavingTests : LotTest
    {
        string folder;

        string SaveFile => Path.Combine(folder, "Saves", "lot.json");

        [UnitySetUp]
        public IEnumerator StartAsANewPlayer()
        {
            folder = TestFolder.UseNew();
            yield return LoadKept();
        }

        [UnityTearDown]
        public IEnumerator LeaveTheFolder()
        {
            TestFolder.UseNew();
            yield break;
        }

        IEnumerator LoadKept()
        {
            SessionRequest.Next = SessionRequest.Alone().FromMenu();
            yield return LoadLot();
            Assert.That(session.IsKept, Is.True);
        }

        /// <summary>Everything about the lot goes on where it stopped.</summary>
        IEnumerator AssertItComesBack(string when)
        {
            Assert.That(session.SaveBeforeLeaving(), Is.True);
            string before = LotDigest.Of(session);
            yield return LoadKept();
            Assert.That(LotDigest.Of(session), Is.EqualTo(before), when);
        }

        IEnumerator WaitUntil(Func<bool> done, float seconds, string what)
        {
            Time.captureDeltaTime = 0.1f;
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
        public IEnumerator AnEveningAndADay_ComeBackAsTheyWere()
        {
            yield return AssertItComesBack("a new lot");
            yield return BuildSmallestLap();
            session.Link.Order(Goods.Barrier);
            session.Link.Order(Goods.Barrier);
            session.Link.Order(Goods.Piece, TrackPieceType.WideCorner);
            Assert.That(day.OrderedCount, Is.EqualTo(3));
            // Three quarter turns and a place between the cells.
            yield return TakeFromPile(TrackPieceType.LongStraight);
            yield return LookAt(new Vector3(-20.3f, 0f, -27.7f), 3f);
            yield return Click(mouse.rightButton);
            Assert.That(builder.Carried == null, Is.True);
            yield return AssertItComesBack("a lap and an order");

            yield return UseSwitch();
            yield return ServeOneCustomer(kart: 0);
            yield return WaitForSession();
            yield return UseSwitch();
            yield return WaitUntil(() => day.Phase == DayPhase.Evening, 200f, "The day never ended.");
            // Saved by itself in the frame the evening began, with everything still on the truck.
            Assert.That(day.Truck.IsBusy, Is.True);
            Assert.That(File.ReadAllText(SaveFile), Does.Contain("\"Day\": 2"));
            Assert.That(business.LastDay.TicketsSold, Is.EqualTo(1));
            yield return WaitUntil(() => !business.Customers.Any(), 60f, "The customer never went home.");

            yield return WaitUntil(() => !day.Truck.IsBusy, 90f, "The truck never left.");
            Assert.That(site.Barriers.Count, Is.EqualTo(2));
            FitABarrier();
            session.Link.Order(Goods.Piece, TrackPieceType.Straight);
            SetKarts(new KartRecord { Fuel = 0.4f, Damage = 0.25f }, new KartRecord { Fuel = 0f, Damage = 1f });
            yield return Strand(2, 1f);
            Vector3 stranded = day.Fleet.Find(2).transform.position;
            yield return AssertItComesBack("after a day");
            Assert.That(Vector3.Distance(day.Fleet.Find(2).transform.position, stranded), Is.LessThan(0.01f));
            Assert.That(site.Barriers.Select(barrier => barrier.Place), Is.EquivalentTo(new[] { BarrierPlace.Fitted, BarrierPlace.Stacked }));

            // And it can be played on: the road is a road, and the kart on it is in the way of nobody.
            yield return UseSwitch();
            Assert.That((day.Phase, day.Day), Is.EqualTo((DayPhase.Open, 2)));
        }

        void FitABarrier()
        {
            Assert.That(site.RequestTakeFromStack(0), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.RequestFitBarrier(0, new GridCell(0, 3)), Is.EqualTo(BuildRefusal.None));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GoodsStillOnTheTruck_ComeAgain()
        {
            yield return BuildSmallestLap();
            session.Link.Order(Goods.Barrier);
            session.Link.Order(Goods.Piece, TrackPieceType.WideCorner);
            session.Link.Order(Goods.Piece, TrackPieceType.WideCorner);
            int pieces = site.Describe().Count();
            yield return UseSwitch();
            yield return UseSwitch();
            yield return WaitUntil(() => day.Phase == DayPhase.Evening && site.Describe().Count() == pieces + 1, 90f, "The truck never unloaded anything.");
            Assert.That(day.Truck.IsBusy, Is.True);
            Assert.That(session.SaveBeforeLeaving(), Is.True);
            yield return LoadKept();
            yield return WaitUntil(() => !day.Truck.IsBusy, 90f, "The truck never came again.");
            Assert.That(site.Describe().Count(), Is.EqualTo(pieces + 2), "Nothing is lost and nothing comes twice.");
            Assert.That(site.Barriers.Count, Is.EqualTo(1));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator ADayThatIsLeft_StartsOverFromItsMorning()
        {
            yield return BuildSmallestLap();
            string morning = LotDigest.Of(session);
            yield return UseSwitch();
            yield return ServeOneCustomer(kart: 0);
            Assert.That(business.HeldMoney + business.Money, Is.GreaterThan(business.Tuning.StartMoney));
            Assert.That(session.SaveBeforeLeaving(), Is.True, "By day there is nothing to save.");
            yield return LoadKept();
            Assert.That(LotDigest.Of(session), Is.EqualTo(morning));
            Assert.That(day.HasOpened, Is.True, "Nobody has to be shown twice how to open a lot.");
        }

        [UnityTest]
        public IEnumerator WhatIsInTheHands_LiesAtThePlayersFeet()
        {
            yield return TakeFromPile(TrackPieceType.Straight);
            int number = site.NumberOf(builder.Carried);
            yield return LookAt(new Vector3(-20f, 0f, -27f), 3f);
            Vector3 feet = builder.transform.position;
            Assert.That(session.SaveBeforeLeaving(), Is.True);
            yield return LoadKept();
            PieceState piece = site.Describe().ElementAt(number);
            Assert.That((piece.Type, piece.Place), Is.EqualTo((TrackPieceType.Straight, PiecePlace.Loose)));
            Assert.That(Vector3.Distance(piece.Position, feet), Is.LessThan(4f));
            Assert.That(builder.Carried == null, Is.True);
        }

        /// <summary>A scene is taken down in another order every time, so the pieces may go before the player does.</summary>
        [UnityTest]
        public IEnumerator LeavingWithFullHands_IsQuiet_InWhateverOrderTheLotGoes()
        {
            for (int i = 0; i < 12; i++)
            {
                yield return TakeFromPile(TrackPieceType.Straight);
                // An exception on the way fails the test.
                yield return LoadKept();
                Assert.That(builder.Carried == null, Is.True);
            }
        }

        [UnityTest]
        public IEnumerator DamagedFile_OpensTheLotBeforeIt()
        {
            session.Link.Order(Goods.Barrier);
            Assert.That(session.SaveBeforeLeaving(), Is.True);
            session.Link.Order(Goods.Barrier);
            Assert.That(session.SaveBeforeLeaving(), Is.True);
            // Readable, but no lot that anybody could have built.
            File.WriteAllText(SaveFile, File.ReadAllText(SaveFile).Replace("\"BarriersOrdered\": 2", "\"BarriersOrdered\": -2"));
            yield return LoadKept();
            Assert.That(day.BarriersOrdered, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PlayingAndSaving_LeavesTheFolderOfThePlayerAlone()
        {
            Assert.That(PlayerFiles.Folder, Is.Not.EqualTo(PlayerFiles.RealFolder));
            Assert.That(session.SaveBeforeLeaving(), Is.True);
            SettingsKeeper.Change(settings => settings.LookSpeed = 2f);
            Assert.That(File.Exists(SaveFile), Is.True);
            Assert.That(File.Exists(Path.Combine(folder, "settings.json")), Is.True);
            (string before, string now) = TestFolder.RealFolder;
            Assert.That(now, Is.EqualTo(before));
            yield return null;
        }

        [UnityTest]
        public IEnumerator LotPlayedDirectly_IsNotKept()
        {
            yield return LoadLot();
            Assert.That(session.IsKept, Is.False);
            Assert.That(session.SaveBeforeLeaving(), Is.True);
            Assert.That(File.Exists(SaveFile), Is.False);
        }
    }
}
#endif
