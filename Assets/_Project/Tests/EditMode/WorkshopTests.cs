using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Workshop;

namespace TrackTycoon.Tests
{
    /// <summary>Rules of fuel, damage and tools, with fixed numbers so that balancing the game never breaks them.</summary>
    public class WorkshopTests
    {
        const int Me = 0;
        const int Friend = 1;
        const int Karts = 3;
        const float Tight = 1f;
        const float Wide = 0.6f;

        WorkshopTuning tuning;
        WorkshopService service;

        [SetUp]
        public void SetUp()
        {
            tuning = new WorkshopTuning
            {
                TankMetres = 100f, LowFuel = 0.25f, RefuelSeconds = 4f, RepairSeconds = 6f,
                CrashChance = 0.02f, SharpnessPower = 3f, CrashDamage = 0.35f, BarrierDamageShare = 0.4f, BarrierPrice = 60,
            };
            service = new WorkshopService(tuning, Karts, 1);
        }

        static bool AlwaysNear(int player, int kart) => true;
        static bool NeverNear(int player, int kart) => false;

        /// <summary>Drives a kart until it breaks down for want of fuel, and leaves it at the edge of the road.</summary>
        void RunDry(int kart)
        {
            service.SendOut(kart);
            Assert.That(service.Drive(kart, tuning.TankMetres), Is.True);
            service.Strand(kart);
        }

        /// <summary>Drives a kart into corners until it breaks down, and tows it home.</summary>
        void Wreck(int kart)
        {
            service.SendOut(kart);
            bool breaksDown = false;
            for (int i = 0; i < 100000 && !breaksDown; i++)
            {
                service.TakeCorner(kart, Tight, 1f, false, out breaksDown);
            }

            Assert.That(breaksDown, Is.True);
            service.Strand(kart);
            service.Take(Me, ToolKind.TowRope);
            service.Tow(Me, kart);
            Assert.That(service.Park(Me, kart), Is.EqualTo(BuildRefusal.None));
            service.HangBack(Me);
        }

        [Test]
        public void Crash_IsLikelierInSharperCorners_AndAtSpeed()
        {
            float wide = CrashRule.Chance(tuning, Wide, 0.5f);
            Assert.That(CrashRule.Chance(tuning, Tight, 0.5f), Is.GreaterThan(4f * wide));
            Assert.That(CrashRule.Chance(tuning, Tight, 1f), Is.EqualTo(2f * CrashRule.Chance(tuning, Tight, 0f)).Within(0.0001f));
            Assert.That(CrashRule.Chance(tuning, 0f, 1f), Is.Zero);
        }

        [Test]
        public void Crashes_HappenAsOftenAsTheRuleSays()
        {
            const int corners = 100000;
            tuning.CrashDamage = 0f;
            service.SendOut(0);
            int crashes = Enumerable.Range(0, corners).Count(corner => service.TakeCorner(0, Tight, 0.5f, false, out _));
            Assert.That(crashes / (float)corners, Is.EqualTo(CrashRule.Chance(tuning, Tight, 0.5f)).Within(0.002f));
        }

        [Test]
        public void Barrier_SoftensTheCrash_ButDoesNotPreventIt()
        {
            tuning.CrashChance = 1f;
            service.SendOut(0);
            service.SendOut(1);
            Assert.That(service.TakeCorner(0, Tight, 1f, false, out _), Is.True);
            Assert.That(service.TakeCorner(1, Tight, 1f, true, out _), Is.True);
            Assert.That(service.Karts[0].Damage, Is.EqualTo(0.35f).Within(0.001f));
            Assert.That(service.Karts[1].Damage, Is.EqualTo(0.14f).Within(0.001f));
        }

        [Test]
        public void SameSeed_SameCrashes()
        {
            string Row(int seed)
            {
                service.Reseed(seed);
                service.SendOut(0);
                tuning.CrashDamage = 0f;
                return string.Concat(Enumerable.Range(0, 1000).Select(i => service.TakeCorner(0, Tight, 1f, false, out _) ? 'x' : '.'));
            }

            Assert.That(Row(7), Is.EqualTo(Row(7)).And.Not.EqualTo(Row(8)));
        }

        [Test]
        public void EmptyTank_StopsTheKart_Once()
        {
            service.SendOut(0);
            Assert.That(service.Drive(0, 60f), Is.False);
            Assert.That(service.Karts[0].Fuel, Is.EqualTo(0.4f).Within(0.001f));
            Assert.That(service.Drive(0, 60f), Is.True);
            Assert.That((service.Karts[0].Place, service.Karts[0].Fuel), Is.EqualTo((KartPlace.Limping, 0f)));
            Assert.That(service.Drive(0, 60f), Is.False, "It has broken down already.");
            Assert.That(service.TakeCorner(0, Tight, 1f, false, out _), Is.False);
        }

        [Test]
        public void KartsThatDrove_ComeBack_BrokenOnesStayOut()
        {
            RunDry(0);
            service.SendOut(1);
            service.Drive(1, 10f);
            service.ComeBack();
            Assert.That(service.Karts.Select(kart => kart.Place), Is.EqualTo(new[] { KartPlace.Stranded, KartPlace.Parked, KartPlace.Parked }));
            Assert.That(service.CanDrive(0), Is.EqualTo(BuildRefusal.KartNotHere));
            Assert.That(service.CanDrive(1), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void BrokenKart_StaysBroken_UntilSomebodyRepairsIt()
        {
            Wreck(0);
            service.Tick(1000f, AlwaysNear);
            Assert.That(service.CanDrive(0), Is.EqualTo(BuildRefusal.KartBroken));
            service.Take(Me, ToolKind.Toolbox);
            Assert.That(service.Work(Me, 0), Is.EqualTo(BuildRefusal.None));
            service.Tick(5.9f, AlwaysNear);
            Assert.That(service.Karts[0].Damage, Is.GreaterThan(0f));
            service.Tick(0.2f, AlwaysNear);
            Assert.That((service.Karts[0].Damage, service.CanDrive(0)), Is.EqualTo((0f, BuildRefusal.None)));
            Assert.That(service.CanWork(Me, 0), Is.EqualTo(BuildRefusal.NothingToDo));
        }

        [Test]
        public void Work_StopsWhenThePlayerWalksAway_AndKeepsWhatIsDone()
        {
            service.SendOut(0);
            service.Drive(0, 80f);
            service.ComeBack();
            service.Take(Me, ToolKind.FuelCan);
            Assert.That(service.Work(Me, 0), Is.EqualTo(BuildRefusal.None));
            Assert.That(service.Work(Me, 0), Is.EqualTo(BuildRefusal.AlreadyWorking));
            service.Tick(1f, AlwaysNear);
            service.Tick(1f, NeverNear);
            service.Tick(1f, AlwaysNear);
            Assert.That(service.Karts[0].Fuel, Is.EqualTo(0.45f).Within(0.001f), "It does not go on by itself.");
            Assert.That(service.CanWork(Me, 0), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void EveryTool_DoesOnlyItsOwnWork()
        {
            RunDry(0);
            Assert.That(service.CanWork(Me, 0), Is.EqualTo(BuildRefusal.WrongTool), "Bare hands.");
            service.Take(Me, ToolKind.FuelCan);
            Assert.That(service.CanWork(Me, 0), Is.EqualTo(BuildRefusal.KartNotHere), "Only in the garage.");
            Assert.That(service.CanWork(Me, 1), Is.EqualTo(BuildRefusal.NothingToDo), "The tank is full.");
            Assert.That(service.CanTow(Me, 0), Is.EqualTo(BuildRefusal.WrongTool));
        }

        [Test]
        public void OneTool_HasOneHolder()
        {
            Assert.That(service.Take(Me, ToolKind.FuelCan), Is.EqualTo(BuildRefusal.None));
            Assert.That(service.Take(Friend, ToolKind.FuelCan), Is.EqualTo(BuildRefusal.ToolInUse));
            Assert.That(service.Take(Me, ToolKind.Toolbox), Is.EqualTo(BuildRefusal.HandsFull));
            Assert.That(service.HangBack(Friend), Is.EqualTo(BuildRefusal.HandsEmpty));
            Assert.That(service.HangBack(Me), Is.EqualTo(BuildRefusal.None));
            Assert.That(service.Take(Friend, ToolKind.FuelCan), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void TwoPlayers_WorkOnTheSameKart_WithDifferentTools()
        {
            service.Mirror(new[] { new KartRecord { Fuel = 0.5f, Damage = 0.5f } }, new ToolRecord[0]);
            service.Take(Me, ToolKind.FuelCan);
            service.Take(Friend, ToolKind.Toolbox);
            service.Work(Me, 0);
            service.Work(Friend, 0);
            service.Tick(4f, AlwaysNear);
            Assert.That((service.Karts[0].Fuel, service.Karts[0].Damage), Is.EqualTo((1f, 0f)));
        }

        [Test]
        public void TowedKart_IsParkedInItsOwnPlace_Only()
        {
            RunDry(1);
            service.Take(Me, ToolKind.TowRope);
            Assert.That(service.CanTow(Me, 0), Is.EqualTo(BuildRefusal.Outdated), "That one is in the garage.");
            Assert.That(service.CanPark(Me, 1), Is.EqualTo(BuildRefusal.NothingToDo));
            Assert.That(service.Tow(Me, 1), Is.EqualTo(BuildRefusal.None));
            Assert.That(service.HangBack(Me), Is.EqualTo(BuildRefusal.KartOnRope));
            Assert.That(service.Park(Me, 0), Is.EqualTo(BuildRefusal.NotItsPlace));
            Assert.That(service.Park(Me, 1), Is.EqualTo(BuildRefusal.None));
            Assert.That((service.Karts[1].Place, service.TowedBy(Me)), Is.EqualTo((KartPlace.Parked, ToolRecord.NoKart)));
            Assert.That(service.CanDrive(1), Is.EqualTo(BuildRefusal.TankEmpty), "Towing does not fill it.");
        }

        [Test]
        public void KartLetGoOf_WaitsForTheNextTow()
        {
            RunDry(1);
            service.Take(Me, ToolKind.TowRope);
            service.Tow(Me, 1);
            Assert.That(service.LetGo(Me), Is.EqualTo(1));
            Assert.That(service.LetGo(Me), Is.EqualTo(ToolRecord.NoKart));
            Assert.That(service.Karts[1].Place, Is.EqualTo(KartPlace.Stranded));
            Assert.That(service.HangBack(Me), Is.EqualTo(BuildRefusal.None));
        }
    }
}
