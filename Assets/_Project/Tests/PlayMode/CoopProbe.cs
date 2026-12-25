#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Player;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>
    /// Two games that play together, each in a process of its own: one runs <see cref="Host"/>, the other
    /// <see cref="Guest"/>. They are started as a pair by coop-probe.ps1 and skipped everywhere else. Both work
    /// with mouse and keyboard, in real time, and compare their lots through files in a common folder.
    /// </summary>
    public class CoopProbe : LotTest
    {
        const string FolderVariable = "TRACKTYCOON_PROBE_FOLDER";
        const string ThisComputer = "127.0.0.1";
        const ushort Port = 47773;
        const float Patience = 180f;
        /// <summary>The two games do not start equally fast.</summary>
        const float StartPatience = 600f;
        /// <summary>A lot is only told of when it stayed the same this long, so that the other has a chance to see it too.</summary>
        const float Still = 0.3f;
        const string HostName = "host";
        const string GuestName = "guest";

        static string Folder => Environment.GetEnvironmentVariable(FolderVariable);

        string self;
        string other;
        int said;

        protected override float SecondsToOpen => 60f;
        protected override float FastForward => 0f;

        /// <summary>The host has to see the guest arrive before it believes the guest's hands.</summary>
        protected override IEnumerator Settle()
        {
            return self == GuestName ? Pause(0.6f) : base.Settle();
        }

        static IEnumerator Pause(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        static IEnumerator Until(Func<bool> done, string what, float patience = Patience)
        {
            float deadline = Time.realtimeSinceStartup + patience;
            while (!done() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, what);
        }

        void Play(string role)
        {
            if (string.IsNullOrEmpty(Folder))
            {
                Assert.Ignore("Needs a second process; started by coop-probe.ps1.");
            }

            self = role;
            other = role == HostName ? GuestName : HostName;
        }

        void Say(string name, string text = "")
        {
            // Moved into place in one go, so that the other never reads half of it.
            string draft = Path.Combine(Folder, $"{self}.draft");
            File.WriteAllText(draft, text);
            File.Move(draft, Path.Combine(Folder, $"{name}.{self}.{said++:0000}.txt"));
        }

        /// <summary>The last thing the other said about this; null when it has said nothing.</summary>
        string Heard(string name)
        {
            string file = Directory.GetFiles(Folder, $"{name}.{other}.*.txt").OrderBy(path => path, StringComparer.Ordinal).LastOrDefault();
            return file != null ? ReadWhenFree(file) : null;
        }

        /// <summary>Windows can refuse a file for a moment after the other has moved it into place.</summary>
        static string ReadWhenFree(string file)
        {
            for (int attempt = 0; attempt < 50; attempt++)
            {
                try
                {
                    return File.ReadAllText(file);
                }
                catch (IOException)
                {
                    System.Threading.Thread.Sleep(10);
                }
            }

            return File.ReadAllText(file);
        }

        IEnumerator Hear(string name, float patience = Patience) => Until(() => Heard(name) != null, $"The {other} never said '{name}'.", patience);

        /// <summary>
        /// Both wait here until their lots are the same. The host's lot goes on meanwhile, so it is enough that the
        /// other's was the same as this one at some moment since both arrived here.
        /// </summary>
        IEnumerator Agree(string name)
        {
            float deadline = Time.realtimeSinceStartup + Patience;
            var seen = new HashSet<string>();
            string mine = null;
            string theirs = null;
            string told = null;
            float since = 0f;
            while (Time.realtimeSinceStartup < deadline)
            {
                string now = LotDigest.Of(session);
                if (now != mine)
                {
                    mine = now;
                    since = Time.realtimeSinceStartup;
                    seen.Add(mine);
                }
                else if (told != mine && Time.realtimeSinceStartup - since > Still)
                {
                    told = mine;
                    Say(name, mine);
                }

                theirs = Heard(name);
                if (told != null && theirs != null && seen.Contains(theirs))
                {
                    Say(name + "-agreed");
                    Debug.Log($"PROBE {self} agrees: {name}");
                    yield return Hear(name + "-agreed");
                    yield break;
                }

                yield return Pause(0.05f);
            }

            Assert.That(mine, Is.EqualTo(theirs), name);
        }

        static string Write(Vector3 place) => string.Join(" ", new[] { place.x, place.y, place.z }.Select(value => value.ToString("R", CultureInfo.InvariantCulture)));

        static Vector3 Read(string text)
        {
            float[] parts = text.Split(' ').Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();
            return new Vector3(parts[0], parts[1], parts[2]);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Host()
        {
            Play(HostName);
            SessionRequest.Next = SessionRequest.Room(ThisComputer, Port);
            yield return LoadLot();
            Say("room");
            yield return Until(() => session.PlayerCount == 2, "The guest never came.", StartPatience);
            yield return Agree("joined");

            yield return BuildSmallestLap();
            yield return Agree("lap");
            // The guest takes a piece out of the road and puts it back.
            yield return Agree("rebuilt");

            RideableKart kart = session.PlayerKart;
            Vector3 parked = kart.transform.position;
            Say("kart-free");
            yield return Until(() => kart.Rider == 1, "The guest never sat down.");
            float fastest = 0f;
            Vector3 last = kart.transform.position;
            float lastTime = Time.realtimeSinceStartup;
            while (kart.Rider == 1)
            {
                yield return Pause(0.2f);
                float now = Time.realtimeSinceStartup;
                fastest = Mathf.Max(fastest, Vector3.Distance(kart.transform.position, last) / (now - lastTime));
                last = kart.transform.position;
                lastTime = now;
            }

            Assert.That(fastest, Is.GreaterThan(3f), "The host has to see the guest drive.");
            Assert.That(Vector3.Distance(kart.transform.position, parked), Is.GreaterThan(3f));
            yield return Until(() => Mathf.Abs(kart.Speed) < 0.02f, "The kart never comes to rest.");
            Say("kart-rests", Write(kart.transform.position));
            yield return Agree("driven");

            yield return UseSwitch();
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Open));
            Say("open");
            yield return Until(() => day.Fleet.IsOpen, "The guest's customer never drove.");
            yield return Agree("session");
            yield return Until(() => day.Phase == DayPhase.Evening, "The guest never closed the day, or the session never ended.");
            yield return Agree("evening");

            yield return Until(() => site.CarriedBy(1) != null, "The guest never took the last piece.");
            int number = site.NumberOf(site.CarriedBy(1));
            Say("seen-carrying");
            yield return Until(() => session.PlayerCount == 1, "The guest never left.");
            Assert.That(site.SomeoneCarries, Is.False);
            Assert.That(site.Describe().ElementAt(number).Place, Is.EqualTo(PiecePlace.Loose));
            Say("piece-safe");
            yield return Until(() => session.PlayerCount == 2, "The guest never came back.");
            yield return Agree("rejoined");
            session.Close();
            yield return Hear("told");
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Guest()
        {
            Play(GuestName);
            session.Close();
            yield return Hear("room", StartPatience);
            yield return Join();
            Assert.That(builder.PlayerNumber, Is.EqualTo(1));
            yield return Agree("joined");
            yield return Agree("lap");

            yield return LookAt(MiddleOf(TrackPieceType.Straight, new GridCell(3, 2), 2), 2f);
            yield return Click(mouse.leftButton);
            Assert.That(builder.Carried != null, Is.True, $"The guest got nothing: {session.Link.LastAnswer}");
            Assert.That(site.Validate().IsValid, Is.False);
            yield return FitAt(TrackPieceType.Straight, new GridCell(3, 2), 2);
            Assert.That(builder.Carried == null, Is.True, $"The guest could not fit it: {session.Link.LastAnswer}");
            yield return Agree("rebuilt");

            yield return Hear("kart-free");
            var rider = builder.GetComponent<KartRider>();
            RideableKart kart = session.PlayerKart;
            yield return Use(kart, kart.transform.position + Vector3.up * 0.3f);
            yield return Until(() => rider.IsRiding, "The guest does not sit in the kart.");
            input.Press(keyboard.wKey);
            yield return Pause(2.5f);
            float speed = kart.Speed;
            input.Release(keyboard.wKey);
            Assert.That(speed, Is.GreaterThan(3f));
            yield return Click(keyboard.eKey);
            yield return Until(() => !rider.IsRiding, "The guest cannot get out.");
            builder.GetComponent<FirstPersonController>().enabled = false;
            builder.GetComponent<CharacterController>().enabled = false;
            yield return Hear("kart-rests");
            yield return Pause(1f);
            Assert.That(Vector3.Distance(kart.transform.position, Read(Heard("kart-rests"))), Is.LessThan(0.3f), "Both see the kart in the same place.");
            yield return Agree("driven");

            yield return Hear("open");
            yield return ServeOneCustomer(kart: 0);
            KartFleet fleet = day.Fleet;
            yield return Until(() => fleet.Karts.Count == 1, "The guest sees no kart on the track.");
            Vector3 start = fleet.Karts[0].transform.position;
            yield return Until(() => fleet.Karts.Count == 1 && Vector3.Distance(fleet.Karts[0].transform.position, start) > 5f, "The kart does not drive.");
            yield return Agree("session");
            yield return UseSwitch();
            yield return Until(() => day.Phase == DayPhase.Evening, "The guest's evening never came.");
            yield return Agree("evening");

            yield return TakeFromPile(TrackPieceType.LongStraight);
            yield return Hear("seen-carrying");
            session.Close();
            yield return Hear("piece-safe");
            yield return Join();
            yield return Agree("rejoined");
            yield return Until(() => !session.IsRunning, "The guest was never told that the room closed.");
            Assert.That(session.End, Is.EqualTo(SessionEnd.Closed));
            Say("told");
        }

        IEnumerator Join()
        {
            SessionRequest.Next = SessionRequest.Join(ThisComputer, Port);
            yield return LoadLot();
            yield return Until(() => session.Link != null && session.Link.GetComponent<LotMirror>().HasCaughtUp, "The guest never saw the lot.");
        }
    }
}
#endif
