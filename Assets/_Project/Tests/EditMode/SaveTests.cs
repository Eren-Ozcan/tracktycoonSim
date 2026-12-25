using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Saving;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Saving;
using UnityEngine;

namespace TrackTycoon.Tests
{
    /// <summary>The file itself, in a folder of its own. What a lot looks like after loading is tested in PlayMode.</summary>
    public class SaveTests
    {
        const string FirstVersion = "Assets/_Project/Tests/EditMode/Saves/lot-version-1.json";
        static readonly LotArea Lot = new LotArea { MinX = -10, MinZ = -10, MaxX = 10, MaxZ = 10 };

        string folder;
        SaveStore store;

        string MainFile => Path.Combine(folder, "Saves", "lot.json");
        string Backup => Path.Combine(folder, "Saves", "lot.backup.json");

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "TrackTycoonSaveTests", Guid.NewGuid().ToString("N"));
            store = new SaveStore(folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }

        static LotSave Sample(int day = 3) => new LotSave
        {
            Version = LotSave.CurrentVersion,
            Day = day,
            HasOpened = true,
            Money = 1234,
            Today = new int[DaySummary.NumberCount],
            LastDay = Enumerable.Range(1, DaySummary.NumberCount).ToArray(),
            Karts = 3,
            KartsOrdered = 1,
            Ordered = new[] { "Straight", "WideCorner" },
            BarriersOrdered = 2,
            OnTruck = new[] { "StartLine" },
            BarriersOnTruck = 1,
            Pieces = new[]
            {
                new PieceSave { Type = "StartLine", IsFitted = true, CellX = 0, CellZ = 2 },
                new PieceSave { Type = "CornerRight", IsFitted = true, CellX = 0, CellZ = 3, Turns = 0 },
                new PieceSave { Type = "CornerLeft", Place = new PlaceSave { X = 12.345678f, Y = 0.1f, Z = -7.654321f, Yaw = 33.3333f } },
            },
            Barriers = new[] { LotSave.OnStack, 1 },
            KartStates = new[]
            {
                new KartSave { Fuel = 0.123456789f, Damage = 0.5f },
                new KartSave { Fuel = 0f, Damage = 1f, IsStranded = true, Place = new PlaceSave { X = 1f, Y = 0.1f, Z = 2f, Yaw = 90f } },
                new KartSave { Fuel = 1f },
            },
            EveningKart = new PlaceSave { X = 4f, Z = 5f, Yaw = 270f },
        };

        [Test]
        public void WhatIsWritten_IsReadBackExactly()
        {
            Assert.That(store.Write(Sample()), Is.True);
            LotSave read = store.Read(out SaveState state);
            Assert.That(state, Is.EqualTo(SaveState.Good));
            Assert.That(JsonUtility.ToJson(read), Is.EqualTo(JsonUtility.ToJson(Sample())));
            Assert.That(read.Pieces[2].Place.X, Is.EqualTo(12.345678f));
            Assert.That(read.KartStates[0].Fuel, Is.EqualTo(0.123456789f));
        }

        [Test]
        public void WithoutAFile_ThereIsNoSave_AndLookingMakesNone()
        {
            Assert.That(store.Read(out SaveState state), Is.Null);
            Assert.That(state, Is.EqualTo(SaveState.None));
            Assert.That(Directory.Exists(folder), Is.False);
        }

        [Test]
        public void SavingAgain_KeepsTheOneBefore()
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            store.Write(Sample(3));
            Assert.That(store.Read(out _).Day, Is.EqualTo(3));
            Assert.That(File.ReadAllText(Backup), Does.Contain("\"Day\": 2"));
            Assert.That(Directory.GetFiles(Path.GetDirectoryName(MainFile)).Length, Is.EqualTo(2), "Nothing is left lying around.");
        }

        [TestCase("")]
        [TestCase("not a save")]
        [TestCase("{}")]
        [TestCase("null")]
        [TestCase("{\"Version\": 1}")]
        [TestCase("half")]
        public void DamagedFile_FallsBackToTheOneBefore_AndNeverPushesItOut(string text)
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            string whole = File.ReadAllText(MainFile);
            File.WriteAllText(MainFile, text == "half" ? whole.Substring(0, whole.Length / 2) : text);
            Assert.That(store.Read(out SaveState state).Day, Is.EqualTo(1));
            Assert.That(state, Is.EqualTo(SaveState.FromBackup));

            store.Write(Sample(5));
            Assert.That(store.Read(out state).Day, Is.EqualTo(5));
            Assert.That(state, Is.EqualTo(SaveState.Good));
            Assert.That(File.ReadAllText(Backup), Does.Contain("\"Day\": 1"));
        }

        [Test]
        public void LostFile_FallsBackToTheOneBefore()
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            File.Delete(MainFile);
            Assert.That(store.Read(out SaveState state).Day, Is.EqualTo(1));
            Assert.That(state, Is.EqualTo(SaveState.FromBackup));
        }

        [Test]
        public void TwoDamagedFiles_AreNotPlayed()
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            File.WriteAllText(MainFile, "x");
            File.WriteAllText(Backup, "x");
            Assert.That(store.Read(out SaveState state), Is.Null);
            Assert.That(state, Is.EqualTo(SaveState.Damaged));
        }

        [Test]
        public void NewerFile_IsRefused_LeftAlone_AndNotReplacedByAnOlderOne()
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            string newer = File.ReadAllText(MainFile).Replace("\"Version\": 1", "\"Version\": 2");
            File.WriteAllText(MainFile, newer);
            Assert.That(store.Read(out SaveState state), Is.Null);
            Assert.That(state, Is.EqualTo(SaveState.Newer));
            Assert.That(File.ReadAllText(MainFile), Is.EqualTo(newer));

            // Only after the player has said that a new game may take its place; even then it stays as the one before.
            store.Write(Sample(1));
            Assert.That(File.ReadAllText(Backup), Is.EqualTo(newer));
        }

        /// <summary>The file was written by version 1 and is never changed. Every later version has to read it.</summary>
        [Test]
        public void FileOfTheFirstVersion_IsStillRead()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MainFile));
            File.Copy(FirstVersion, MainFile);
            LotSave read = store.Read(out SaveState state);
            Assert.That(state, Is.EqualTo(SaveState.Good));
            Assert.That((read.Day, read.Money, read.Karts, read.KartsOrdered), Is.EqualTo((3, 1234, 3, 1)));
            Assert.That(read.Pieces.Select(piece => piece.Type), Is.EqualTo(new[] { "StartLine", "CornerRight", "CornerLeft" }));
            Assert.That(read.Barriers, Is.EqualTo(new[] { LotSave.OnStack, 1 }));
            Assert.That(DaySummary.FromNumbers(read.LastDay).TicketsSold, Is.EqualTo(1));
        }

        [Test]
        public void DiskThatRefuses_IsSaid()
        {
            Directory.CreateDirectory(folder);
            // A file stands where the folder should be.
            File.WriteAllText(Path.Combine(folder, "Saves"), string.Empty);
            Assert.That(store.Write(Sample()), Is.False);
        }

        [Test]
        public void GoodSave_HasNoProblem() => Assert.That(LotSaveCheck.ProblemOf(Sample(), Lot, 5), Is.Null);

        static readonly TestCaseData[] BadValues =
        {
            Bad("older version", save => save.Version = 0),
            Bad("no day", save => save.Day = 0),
            Bad("money below zero", save => save.Money = -1),
            Bad("too much money", save => save.Money = int.MaxValue),
            Bad("numbers of the day", save => save.Today = new int[3]),
            Bad("last day below zero", save => save.LastDay[1] = -5),
            Bad("karts below zero", save => save.Karts = -1),
            Bad("more karts than places", save => save.Karts = 5),
            Bad("karts that run over", save => { save.Karts = int.MaxValue; save.KartsOrdered = int.MaxValue; }),
            Bad("unknown piece", save => save.Pieces[0].Type = "Loop"),
            Bad("number as a piece", save => save.Pieces[0].Type = "3"),
            Bad("piece without a name", save => save.Pieces[0].Type = null),
            Bad("unknown order", save => save.Ordered[0] = "Loop"),
            Bad("unknown load", save => save.OnTruck[0] = null),
            Bad("barriers below zero", save => save.BarriersOnTruck = -1),
            Bad("pieces on top of each other", save => save.Pieces[1].CellZ = 2),
            Bad("piece outside the lot", save => save.Pieces[0].CellX = 11),
            Bad("piece at the end of the world", save => save.Pieces[0].CellX = int.MinValue),
            Bad("odd turn", save => save.Pieces[0].Turns = 7),
            Bad("loose piece nowhere", save => save.Pieces[2].Place.X = float.NaN),
            Bad("loose piece far away", save => save.Pieces[2].Place.Z = float.PositiveInfinity),
            Bad("loose piece without direction", save => save.Pieces[2].Place.Yaw = float.NaN),
            Bad("barrier on a straight", save => save.Barriers[1] = 0),
            Bad("barrier on a loose corner", save => save.Barriers[1] = 2),
            Bad("barrier on nothing", save => save.Barriers[1] = 99),
            Bad("two barriers on a corner", save => save.Barriers[0] = 1),
            Bad("fuel that is no number", save => save.KartStates[0].Fuel = float.NaN),
            Bad("too much damage", save => save.KartStates[0].Damage = 1.5f),
            Bad("stranded nowhere", save => save.KartStates[1].Place.X = float.NaN),
            Bad("stranded and never bought", save => { save.Karts = 1; }),
            Bad("evening kart nowhere", save => save.EveningKart.Y = float.NegativeInfinity),
            Bad("nothing at all", save => save.Pieces = null),
            Bad("a hole in the list", save => save.Pieces[1] = null),
        };

        static TestCaseData Bad(string name, Action<LotSave> spoil) => new TestCaseData(spoil).SetName($"BadValue, {name}");

        [TestCaseSource(nameof(BadValues))]
        public void FileWithBadValues_IsNotTrusted(Action<LotSave> spoil)
        {
            LotSave save = Sample();
            spoil(save);
            Assert.That(LotSaveCheck.ProblemOf(save, Lot, 5), Is.Not.Null);
        }

        [Test]
        public void LoosePieceOnTheRoad_IsNotTrusted()
        {
            LotSave save = Sample();
            Assert.That(LotSaveCheck.ProblemOf(save, Lot, 5, (type, place) => new[] { new GridCell(5, 5) }), Is.Null);
            Assert.That(LotSaveCheck.ProblemOf(save, Lot, 5, (type, place) => new[] { new GridCell(0, 2) }), Is.Not.Null);
        }
    }
}
