using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;

namespace TrackTycoon.Core.Workshop
{
    /// <summary>
    /// Fuel and damage of every kart of the lot, the three tools and the work done with them. Knows nothing of
    /// the scene. Nothing here repairs, fills or fetches a kart by itself; a player asks for every bit of it.
    /// </summary>
    public sealed class WorkshopService
    {
        const float Full = 1f;
        const float BrokenDown = 1f;

        readonly WorkshopTuning tuning;
        readonly KartRecord[] karts;
        readonly ToolRecord[] tools;
        Random random;

        public WorkshopService(WorkshopTuning tuning, int karts, int seed)
        {
            this.tuning = tuning;
            this.karts = Enumerable.Repeat(new KartRecord { Fuel = Full }, karts).ToArray();
            tools = Enumerable.Repeat(ToolRecord.OnItsHook, Enum.GetValues(typeof(ToolKind)).Length).ToArray();
            random = new Random(seed);
        }

        public IReadOnlyList<KartRecord> Karts => karts;
        /// <summary>In the order of <see cref="ToolKind"/>.</summary>
        public IReadOnlyList<ToolRecord> Tools => tools;

        public ToolRecord this[ToolKind tool] => tools[(int)tool];

        /// <summary>Starts the row of crashes over, so that the same day can be driven twice.</summary>
        public void Reseed(int seed) => random = new Random(seed);

        /// <summary>Whether a customer can be put into this kart.</summary>
        public BuildRefusal CanDrive(int kart)
        {
            if (karts[kart].Place != KartPlace.Parked)
            {
                return BuildRefusal.KartNotHere;
            }

            if (karts[kart].Damage >= BrokenDown)
            {
                return BuildRefusal.KartBroken;
            }

            return karts[kart].Fuel <= 0f ? BuildRefusal.TankEmpty : BuildRefusal.None;
        }

        public void SendOut(int kart) => karts[kart].Place = KartPlace.Driving;

        /// <summary>The session is over: every kart that still drives is back in its place.</summary>
        public void ComeBack()
        {
            for (int kart = 0; kart < karts.Length; kart++)
            {
                if (karts[kart].Place == KartPlace.Driving)
                {
                    karts[kart].Place = KartPlace.Parked;
                }
            }
        }

        /// <summary>Burns fuel. True when the tank has just run dry and the kart limps from now on.</summary>
        public bool Drive(int kart, float metres)
        {
            if (karts[kart].Place != KartPlace.Driving)
            {
                return false;
            }

            karts[kart].Fuel = Math.Max(0f, karts[kart].Fuel - metres / tuning.TankMetres);
            return LimpIf(kart, karts[kart].Fuel <= 0f);
        }

        /// <summary>A kart enters a corner, and may crash there.</summary>
        /// <param name="sharpness">1 for the tightest corner there is, less for wider ones.</param>
        /// <param name="speed">Share of the kart's top speed.</param>
        /// <param name="breaksDown">True when this crash was one too many and the kart limps from now on.</param>
        /// <returns>True for a crash.</returns>
        public bool TakeCorner(int kart, float sharpness, float speed, bool hasBarrier, out bool breaksDown)
        {
            breaksDown = false;
            if (karts[kart].Place != KartPlace.Driving || random.NextDouble() >= CrashRule.Chance(tuning, sharpness, speed))
            {
                return false;
            }

            karts[kart].Damage = Math.Min(BrokenDown, karts[kart].Damage + CrashRule.Damage(tuning, hasBarrier));
            breaksDown = LimpIf(kart, karts[kart].Damage >= BrokenDown);
            return true;
        }

        bool LimpIf(int kart, bool isBroken)
        {
            if (isBroken)
            {
                karts[kart].Place = KartPlace.Limping;
            }

            return isBroken;
        }

        /// <summary>A broken kart has come to rest at the edge of the road.</summary>
        public void Strand(int kart) => karts[kart].Place = KartPlace.Stranded;

        /// <summary>What this player holds; null for empty hands or something that is not a tool.</summary>
        public ToolKind? HeldBy(int player)
        {
            int tool = Array.FindIndex(tools, candidate => candidate.Holder == player);
            return tool >= 0 ? (ToolKind)tool : (ToolKind?)null;
        }

        public BuildRefusal CanTake(int player, ToolKind tool)
        {
            if (HeldBy(player).HasValue)
            {
                return BuildRefusal.HandsFull;
            }

            return this[tool].Holder == ToolRecord.Nobody ? BuildRefusal.None : BuildRefusal.ToolInUse;
        }

        public BuildRefusal Take(int player, ToolKind tool)
        {
            BuildRefusal refusal = CanTake(player, tool);
            if (refusal == BuildRefusal.None)
            {
                tools[(int)tool].Holder = player;
            }

            return refusal;
        }

        /// <summary>Hangs the tool back. A kart on the rope has to be let go of first.</summary>
        public BuildRefusal HangBack(int player)
        {
            ToolKind? held = HeldBy(player);
            if (held == null)
            {
                return BuildRefusal.HandsEmpty;
            }

            if (TowedBy(player) != ToolRecord.NoKart)
            {
                return BuildRefusal.KartOnRope;
            }

            tools[(int)held.Value] = ToolRecord.OnItsHook;
            return BuildRefusal.None;
        }

        /// <summary>Whether the tool in the player's hands has anything to do on this kart.</summary>
        public BuildRefusal CanWork(int player, int kart)
        {
            ToolKind? held = HeldBy(player);
            if (held == null || held == ToolKind.TowRope)
            {
                return BuildRefusal.WrongTool;
            }

            if (karts[kart].Place != KartPlace.Parked)
            {
                return BuildRefusal.KartNotHere;
            }

            if (held == ToolKind.FuelCan ? karts[kart].Fuel >= Full : karts[kart].Damage <= 0f)
            {
                return BuildRefusal.NothingToDo;
            }

            return this[held.Value].Kart == kart ? BuildRefusal.AlreadyWorking : BuildRefusal.None;
        }

        /// <summary>Starts filling or repairing. It goes on in <see cref="Tick"/> for as long as the player stays.</summary>
        public BuildRefusal Work(int player, int kart)
        {
            BuildRefusal refusal = CanWork(player, kart);
            if (refusal == BuildRefusal.None)
            {
                tools[(int)HeldBy(player).Value].Kart = kart;
            }

            return refusal;
        }

        /// <param name="isNear">Whether a player still stands at a kart.</param>
        public void Tick(float deltaTime, Func<int, int, bool> isNear)
        {
            foreach (ToolKind tool in new[] { ToolKind.FuelCan, ToolKind.Toolbox })
            {
                int kart = this[tool].Kart;
                if (kart == ToolRecord.NoKart)
                {
                    continue;
                }

                bool goesOn = karts[kart].Place == KartPlace.Parked && isNear(this[tool].Holder, kart);
                if (goesOn && tool == ToolKind.FuelCan)
                {
                    karts[kart].Fuel = Math.Min(Full, karts[kart].Fuel + deltaTime / tuning.RefuelSeconds);
                    goesOn = karts[kart].Fuel < Full;
                }
                else if (goesOn)
                {
                    karts[kart].Damage = Math.Max(0f, karts[kart].Damage - deltaTime / tuning.RepairSeconds);
                    goesOn = karts[kart].Damage > 0f;
                }

                if (!goesOn)
                {
                    tools[(int)tool].Kart = ToolRecord.NoKart;
                }
            }
        }

        /// <summary>The kart on this player's rope, or <see cref="ToolRecord.NoKart"/>.</summary>
        public int TowedBy(int player)
        {
            ToolRecord rope = this[ToolKind.TowRope];
            return rope.Holder == player ? rope.Kart : ToolRecord.NoKart;
        }

        public BuildRefusal CanTow(int player, int kart)
        {
            if (HeldBy(player) != ToolKind.TowRope)
            {
                return BuildRefusal.WrongTool;
            }

            if (TowedBy(player) != ToolRecord.NoKart)
            {
                return BuildRefusal.KartOnRope;
            }

            return karts[kart].Place == KartPlace.Stranded ? BuildRefusal.None : BuildRefusal.Outdated;
        }

        public BuildRefusal Tow(int player, int kart)
        {
            BuildRefusal refusal = CanTow(player, kart);
            if (refusal == BuildRefusal.None)
            {
                tools[(int)ToolKind.TowRope].Kart = kart;
                karts[kart].Place = KartPlace.Towed;
            }

            return refusal;
        }

        /// <summary>Takes the rope off and leaves the kart where it is. Returns that kart, if there was one.</summary>
        public int LetGo(int player)
        {
            int kart = TowedBy(player);
            if (kart != ToolRecord.NoKart)
            {
                tools[(int)ToolKind.TowRope].Kart = ToolRecord.NoKart;
                karts[kart].Place = KartPlace.Stranded;
            }

            return kart;
        }

        /// <param name="place">The number of the parking place, which is also that of its kart.</param>
        public BuildRefusal CanPark(int player, int place)
        {
            int kart = TowedBy(player);
            if (kart == ToolRecord.NoKart)
            {
                return BuildRefusal.NothingToDo;
            }

            return kart == place ? BuildRefusal.None : BuildRefusal.NotItsPlace;
        }

        public BuildRefusal Park(int player, int place)
        {
            BuildRefusal refusal = CanPark(player, place);
            if (refusal == BuildRefusal.None)
            {
                tools[(int)ToolKind.TowRope].Kart = ToolRecord.NoKart;
                karts[place].Place = KartPlace.Parked;
            }

            return refusal;
        }

        /// <summary>Takes over what the host's workshop says, without asking any rule. Only for a copy that follows the host.</summary>
        public void Mirror(IReadOnlyList<KartRecord> hostKarts, IReadOnlyList<ToolRecord> hostTools)
        {
            for (int i = 0; i < karts.Length && i < hostKarts.Count; i++)
            {
                karts[i] = hostKarts[i];
            }

            for (int i = 0; i < tools.Length && i < hostTools.Count; i++)
            {
                tools[i] = hostTools[i];
            }
        }
    }
}
