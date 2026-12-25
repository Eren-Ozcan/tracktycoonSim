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
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Player.Settings;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>
    /// The same lot in two games, one after the other: <see cref="Leave"/> plays and saves in one process, and
    /// <see cref="ComeBack"/> finds the lot in the next. Started by restart-probe.ps1 and skipped everywhere else.
    /// </summary>
    public class RestartProbe : LotTest
    {
        const string FolderVariable = "TRACKTYCOON_RESTART_FOLDER";

        static string Folder => Environment.GetEnvironmentVariable(FolderVariable);
        static string DigestFile => Path.Combine(Folder, "digest.txt");
        static string ProcessFile => Path.Combine(Folder, "process.txt");

        protected override float SecondsToOpen => 60f;

        IEnumerator LoadKept()
        {
            if (string.IsNullOrEmpty(Folder))
            {
                Assert.Ignore("Needs two processes; started by restart-probe.ps1.");
            }

            TestFolder.Use(Path.Combine(Folder, "player"));
            SessionRequest.Next = SessionRequest.Alone().FromMenu();
            yield return LoadLot();
            Assert.That(session.IsKept, Is.True);
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Leave()
        {
            yield return LoadKept();
            SettingsKeeper.Change(settings => settings.LookSpeed = 1.5f);
            yield return BuildSmallestLap();
            session.Link.Order(Goods.Barrier);
            session.Link.Order(Goods.Barrier);
            session.Link.Order(Goods.Piece, TrackPieceType.WideCorner);
            yield return UseSwitch();
            yield return ServeOneCustomer(kart: 0);
            yield return WaitForSession();
            yield return UseSwitch();
            Time.captureDeltaTime = FastForward;
            float deadline = Time.time + 300f;
            while ((day.Phase != DayPhase.Evening || day.Truck.IsBusy || business.Customers.Any()) && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(day.Phase == DayPhase.Evening && !day.Truck.IsBusy, Is.True, "The day never ended.");
            Assert.That(site.RequestTakeFromStack(0), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.RequestFitBarrier(0, new GridCell(0, 3)), Is.EqualTo(BuildRefusal.None));
            session.Link.Order(Goods.Piece, TrackPieceType.Straight);
            SetKarts(new KartRecord { Fuel = 0.4f, Damage = 0.25f }, new KartRecord { Fuel = 0f, Damage = 1f });
            yield return Strand(2, 1f);
            Assert.That(session.SaveBeforeLeaving(), Is.True);
            File.WriteAllText(DigestFile, LotDigest.Of(session));
            File.WriteAllText(ProcessFile, System.Diagnostics.Process.GetCurrentProcess().Id.ToString());
            Debug.Log("PROBE saved");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator ComeBack()
        {
            yield return LoadKept();
            Assert.That(File.ReadAllText(ProcessFile), Is.Not.EqualTo(System.Diagnostics.Process.GetCurrentProcess().Id.ToString()), "This has to be another process.");
            Assert.That(LotDigest.Of(session), Is.EqualTo(File.ReadAllText(DigestFile)));
            Assert.That(SettingsKeeper.Current.LookSpeed, Is.EqualTo(1.5f));
            Debug.Log("PROBE found the same lot");
        }
    }
}
#endif
