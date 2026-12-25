#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Gameplay.Workshop;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TrackTycoon.Tests
{
    /// <summary>Refuelling, repairing, towing and barriers, all by looking and clicking.</summary>
    public class WorkshopPlayTests : LotTest
    {
        LotWorkshop Workshop => day.Workshop;

        IEnumerator Until(Func<bool> done, float seconds, string what)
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

        ParkedKart Parked(int kart) => Object.FindObjectsByType<ParkedKart>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(parked => parked.Number == kart);

        IEnumerator UseKart(int kart) => Use(Parked(kart), Parked(kart).transform.position + Vector3.up * 0.3f);

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator BrokenKart_IsRepairedAndFilled_ByHand()
        {
            SetKarts(new KartRecord { Fuel = 0.5f, Damage = 1f });
            yield return null;
            Assert.That(business.CanHandOut(0), Is.EqualTo(BuildRefusal.KartBroken));
            yield return Use(HookOf(ToolKind.Toolbox), HookOf(ToolKind.Toolbox).transform.position);
            Assert.That(builder.HeldTool, Is.EqualTo(ToolKind.Toolbox));
            yield return null;
            Assert.That(HookOf(ToolKind.Toolbox).Tool.IsChildOf(builder.transform), Is.True, "The tool is seen in the hands.");
            yield return UseKart(0);
            yield return Until(() => Workshop[0].Damage < 0.6f, 10f, "Nothing is being repaired.");

            // Walks away, and the work stands still.
            yield return LookAt(new Vector3(20f, 0f, -30f), 2f);
            yield return null;
            float left = Workshop[0].Damage;
            Time.captureDeltaTime = 0.1f;
            for (int i = 0; i < 20; i++)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(Workshop[0].Damage, Is.EqualTo(left).And.GreaterThan(0f));
            yield return UseKart(0);
            yield return Until(() => Workshop[0].Damage <= 0f, 10f, "The repair never ends.");

            yield return Use(HookOf(ToolKind.FuelCan), HookOf(ToolKind.FuelCan).transform.position);
            Assert.That(builder.HeldTool, Is.EqualTo(ToolKind.Toolbox), "One tool at a time.");
            yield return Use(HookOf(ToolKind.Toolbox), HookOf(ToolKind.Toolbox).transform.position);
            Assert.That(builder.HeldTool, Is.Null);
            yield return Use(HookOf(ToolKind.FuelCan), HookOf(ToolKind.FuelCan).transform.position);
            yield return UseKart(0);
            yield return Until(() => Workshop[0].Fuel >= 1f, 10f, "The tank is never full.");
            Assert.That(business.Money, Is.EqualTo(business.Tuning.StartMoney), "Time is the price, not money.");
            Assert.That(business.CanHandOut(0), Is.EqualTo(BuildRefusal.NobodyWaits), "Good as new, only the customer is missing.");
        }

        /// <summary>The whole way: a customer's kart runs dry, waits at the edge of the road, is towed home and filled.</summary>
        [UnityTest]
        [Timeout(600000)]
        public IEnumerator KartThatRunsDry_IsTowedHome_WhileTheDayGoesOn()
        {
            WorkshopTuning tuning = Workshop.Tuning;
            float usualChance = tuning.CrashChance;
            try
            {
                tuning.CrashChance = 0f;
                yield return BuildSmallestLap();
                SetKarts(new KartRecord { Fuel = 40f / tuning.TankMetres });
                yield return UseSwitch();
                yield return ServeOneCustomer(kart: 0);
                Customer rider = business.In(CustomerState.Seated).Single();
                yield return WaitForSession();
                ParticleSystem smoke = day.Fleet.Find(0).GetComponentInChildren<ParticleSystem>(true);
                Assert.That(smoke.isEmitting, Is.False, "Only a kart that waits for help smokes.");
                yield return Until(() => Workshop[0].Place == KartPlace.Stranded, 90f, "The kart never came to rest.");
                yield return Until(() => smoke.isEmitting, 1f, "Nobody sees from afar that it ran dry.");
                yield return Until(() => !day.Fleet.IsOpen, 10f, "The session never ended.");
                Assert.That(rider.Verdict.Value.Complaint, Is.EqualTo(Complaint.BrokeDown));
                Assert.That(day.Phase, Is.EqualTo(DayPhase.Open), "The day goes on.");
                yield return null;
                Assert.That(Parked(0).gameObject.activeInHierarchy, Is.False, "Its place in the garage is empty.");

                Kart kart = day.Fleet.Find(0);
                Vector3 local = site.transform.InverseTransformPoint(kart.transform.position);
                float lateral = day.Fleet.Line.Locate(new TrackPoint(local.x, local.z), 0f, day.Fleet.Line.Length * 0.5f).Lateral;
                Assert.That(lateral, Is.EqualTo(kart.Settings.Driver.EdgeOffset).Within(0.1f), "It stands at the right edge.");

                yield return LookAt(kart.transform.position + Vector3.up * 0.3f, 1.5f);
                Assert.That(builder.LookedAtBrokenKart, Is.Zero);
                yield return Click(mouse.leftButton);
                Assert.That(Workshop[0].Place, Is.EqualTo(KartPlace.Stranded), "Bare hands move nothing.");
                yield return Use(HookOf(ToolKind.TowRope), HookOf(ToolKind.TowRope).transform.position);
                yield return TowTo(kart, new Vector3(20f, 0f, -22f));
                Assert.That(Vector3.Distance(kart.transform.position, builder.transform.position), Is.EqualTo(tuning.RopeLength).Within(0.3f));
                Assert.That(smoke.isEmitting, Is.False, "Somebody looks after it now.");

                yield return Click(mouse.rightButton);
                Assert.That(Workshop[0].Place, Is.EqualTo(KartPlace.Stranded), "It can be left anywhere.");
                yield return null;
                Assert.That(smoke.isEmitting, Is.True, "It waits again.");
                yield return TowTo(kart, new Vector3(29f, 0f, -21f));
                Assert.That(Workshop.CanPark(0, 1), Is.EqualTo(BuildRefusal.NotItsPlace), "That is another kart's place.");
                yield return Use(PlaceOf(0), PlaceOf(0).transform.position);
                Assert.That(Workshop[0].Place, Is.EqualTo(KartPlace.Parked));
                yield return null;
                yield return null;
                Assert.That(day.Fleet.Broken, Is.Empty);
                Assert.That(Parked(0).gameObject.activeInHierarchy, Is.True);
                Assert.That(business.CanHandOut(0), Is.EqualTo(BuildRefusal.TankEmpty), "Towing does not fill it.");
            }
            finally
            {
                tuning.CrashChance = usualChance;
            }
        }

        ParkingPlace PlaceOf(int kart) => Object.FindObjectsByType<ParkingPlace>(FindObjectsSortMode.None).Single(place => place.Number == kart);

        IEnumerator TowTo(Kart kart, Vector3 end)
        {
            yield return LookAt(kart.transform.position + Vector3.up * 0.3f, 1.5f);
            yield return Click(mouse.leftButton);
            Assert.That(Workshop[day.Fleet.NumberOf(kart)].Place, Is.EqualTo(KartPlace.Towed), $"{session.Link.LastAnswer}");
            yield return Walk(end);
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator BrokenKart_LeftOnTheTrack_KeepsItsRoad_AndTheNextDayGoesOn()
        {
            yield return BuildSmallestLap();
            yield return Strand(0, 1f);
            TrackPiece under = site.CornerAt(new GridCell(0, 3));
            GridCell cell = TrackPiece.NearestCell(site.transform.InverseTransformPoint(day.Fleet.Find(0).transform.position));
            TrackPiece road = site.GetComponentsInChildren<TrackPiece>().First(piece => site.IsFitted(piece) && piece.Placement.OccupiedCells().Contains(cell));
            Assert.That(site.CanTake(0, road), Is.EqualTo(BuildRefusal.KartOnIt));
            Assert.That(under != null, Is.True);
            yield return UseSwitch();
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Open));
            Assert.That(business.CanHandOut(0), Is.EqualTo(BuildRefusal.KartNotHere));
            yield return ServeOneCustomer(kart: 1);
            yield return WaitForSession();
            yield return Until(() => !day.Fleet.IsOpen, 200f, "The other kart never got by.");
            Assert.That(day.Fleet.Broken, Is.EqualTo(new[] { 0 }));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Barrier_IsOrdered_Fitted_AndTakenOff_ByHand()
        {
            yield return BuildSmallestLap();
            var order = Object.FindFirstObjectByType<BarrierOrder>();
            yield return Use(order, order.transform.position);
            Assert.That((day.BarriersOrdered, business.Money), Is.EqualTo((1, business.Tuning.StartMoney - Workshop.Tuning.BarrierPrice)));
            yield return UseSwitch();
            yield return UseSwitch();
            yield return Until(() => day.Phase == DayPhase.Evening && !day.Truck.IsBusy, 90f, "The truck never came.");
            Assert.That(site.Barriers.Count, Is.EqualTo(1));

            var stack = Object.FindFirstObjectByType<BarrierStack>();
            yield return Use(stack, stack.transform.position + Vector3.left * 0.5f + Vector3.up * 0.1f);
            Assert.That(builder.CarriesBarrier, Is.True);
            var corner = new GridCell(0, 3);
            yield return LookAt(CentreOf(corner), 3f);
            Assert.That((builder.TargetCell, builder.TargetRefusal), Is.EqualTo((corner, BuildRefusal.None)));
            yield return Click(mouse.leftButton);
            Assert.That(builder.CarriesBarrier, Is.False);
            Assert.That(site.HasBarrier(site.CornerAt(corner).Placement), Is.True);
            Assert.That(site.CanTake(0, site.CornerAt(corner)), Is.EqualTo(BuildRefusal.BarrierOnIt));

            Barrier fitted = site.BarrierWithNumber(0);
            Vector3 rail = fitted.GetComponentInChildren<MeshCollider>().bounds.center;
            foreach (bool isOpen in new[] { true, false })
            {
                if (isOpen)
                {
                    yield return UseSwitch();
                }

                Assert.That(site.CanTakeOff(0, fitted), Is.EqualTo(isOpen ? BuildRefusal.TrackLocked : BuildRefusal.None));
                if (isOpen)
                {
                    yield return UseSwitch();
                    yield return Until(() => day.Phase == DayPhase.Evening, 90f, "The evening never came.");
                }
            }

            yield return LookAtBarrier(fitted, rail);
            yield return Click(mouse.leftButton);
            Assert.That(builder.CarriesBarrier, Is.True);
            yield return Use(stack, stack.transform.position + Vector3.left * 0.95f + Vector3.up * 0.04f);
            Assert.That(site.Barriers.Single().Place, Is.EqualTo(BarrierPlace.Stacked));
        }

        /// <summary>The left end of a corner to the right, seen from outside.</summary>
        IEnumerator LookAtBarrier(Barrier barrier, Vector3 near)
        {
            Mesh mesh = barrier.GetComponentInChildren<MeshCollider>().sharedMesh;
            Vector3 point = barrier.transform.TransformPoint(mesh.vertices[0]) + Vector3.up * 0.4f;
            yield return LookAt(point + Vector3.forward * 0.3f + Vector3.left * 0.05f, 1.6f);
            Assert.That(builder.LookedAtBarrier, Is.EqualTo(barrier), $"Barrier around {near}");
        }

        Vector3 CentreOf(GridCell cell)
        {
            TrackPoint centre = TrackPoint.CentreOf(cell);
            return site.transform.TransformPoint(new Vector3(centre.X, 0f, centre.Z));
        }
    }
}
#endif
