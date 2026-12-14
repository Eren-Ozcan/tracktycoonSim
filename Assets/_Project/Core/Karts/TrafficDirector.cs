using System;
using System.Collections.Generic;

namespace TrackTycoon.Core.Karts
{
    /// <summary>Where a kart is on the lap, as the traffic rules see it.</summary>
    public struct TrafficState
    {
        public LinePosition Position;
        public float Speed;
        /// <summary>The driver's share of the planned speed. A higher pace may pass a lower one.</summary>
        public float Pace;
    }

    /// <summary>What the traffic rules allow a kart to do right now.</summary>
    public struct TrafficOrder
    {
        /// <summary>Metres to the right of the racing line to drive at.</summary>
        public float Lane;
        public float SpeedLimit;
        /// <summary>Share of the planned speed to use while letting another kart by.</summary>
        public float PaceFactor;
    }

    /// <summary>
    /// Traffic rules for all karts on one track. Karts queue behind each other; on a straight a faster kart
    /// may go by on the left while the slower one moves right and eases off. A pass that is not finished
    /// when the straight ends is settled in favour of the kart that is ahead, so corners are taken in line.
    /// </summary>
    public sealed class TrafficDirector
    {
        const float LookAhead = 20f;
        const float SideMargin = 0.2f;
        const float SettleDistance = 4f;
        const float MaxPassSeconds = 8f;
        const float SettlePace = 0.5f;

        struct Pass
        {
            public int Passer;
            public int Yielder;
            public float Seconds;
            public bool Settling;
        }

        readonly RacingLine line;
        readonly KartSpecs specs;
        readonly DriverTuning tuning;
        readonly List<Pass> passes = new List<Pass>();

        public TrafficDirector(RacingLine line, KartSpecs specs, DriverTuning tuning)
        {
            this.line = line;
            this.specs = specs;
            this.tuning = tuning;
        }

        /// <summary>Passes finished so far.</summary>
        public int CompletedPasses { get; private set; }

        public void Update(TrafficState[] karts, TrafficOrder[] orders, float deltaTime)
        {
            for (int i = 0; i < karts.Length; i++)
            {
                orders[i] = new TrafficOrder { Lane = 0f, PaceFactor = 1f, SpeedLimit = QueueSpeed(karts, i) };
            }

            for (int i = passes.Count - 1; i >= 0; i--)
            {
                Pass pass = passes[i];
                if (ContinuePass(karts, orders, ref pass, deltaTime))
                {
                    passes[i] = pass;
                }
                else
                {
                    passes.RemoveAt(i);
                }
            }

            for (int i = 0; i < karts.Length; i++)
            {
                TryStartPass(karts, i);
            }
        }

        /// <summary>Forgets a kart's pass, for example when it has been put back on the road elsewhere.</summary>
        public void Forget(int kart)
        {
            passes.RemoveAll(pass => pass.Passer == kart || pass.Yielder == kart);
        }

        /// <summary>The highest speed from which the kart can still stop behind whatever is in its lane.</summary>
        float QueueSpeed(TrafficState[] karts, int self)
        {
            float limit = float.MaxValue;
            for (int other = 0; other < karts.Length; other++)
            {
                if (other == self)
                {
                    continue;
                }

                float ahead = line.Ahead(karts[self].Position.Distance, karts[other].Position.Distance);
                float beside = MathF.Abs(karts[self].Position.Lateral - karts[other].Position.Lateral);
                if (ahead > MathF.Min(LookAhead, line.Length * 0.5f) || beside > specs.Width + SideMargin)
                {
                    continue;
                }

                float room = ahead - specs.Length - tuning.FollowGap;
                float otherSpeed = MathF.Max(0f, karts[other].Speed);
                // Too close already: drop to below the other kart's speed until the gap opens again.
                float speed = room > 0f
                    ? MathF.Sqrt(otherSpeed * otherSpeed + 2f * tuning.PlannedBraking * 0.5f * room)
                    : otherSpeed * MathF.Max(0f, 1f + room / tuning.FollowGap);
                limit = MathF.Min(limit, speed);
            }

            return limit;
        }

        bool ContinuePass(TrafficState[] karts, TrafficOrder[] orders, ref Pass pass, float deltaTime)
        {
            pass.Seconds += deltaTime;
            float lead = line.Delta(karts[pass.Yielder].Position.Distance, karts[pass.Passer].Position.Distance);
            float clear = specs.Length + tuning.FollowGap;
            if (lead >= clear)
            {
                CompletedPasses++;
                return false;
            }

            float straight = line.StraightAhead(karts[pass.Passer].Position.Distance);
            pass.Settling |= straight < SettleDistance || pass.Seconds > MaxPassSeconds;
            if (pass.Settling && lead <= -clear)
            {
                return false;
            }

            orders[pass.Passer].Lane = -tuning.LaneOffset;
            orders[pass.Yielder].Lane = tuning.LaneOffset;
            bool passerGivesWay = pass.Settling && lead < 0f;
            int slower = passerGivesWay ? pass.Passer : pass.Yielder;
            int faster = passerGivesWay ? pass.Yielder : pass.Passer;
            if (pass.Settling)
            {
                orders[slower].SpeedLimit = MathF.Min(orders[slower].SpeedLimit, karts[faster].Speed * SettlePace);
            }
            else
            {
                orders[slower].PaceFactor = tuning.YieldPace;
            }

            return true;
        }

        void TryStartPass(TrafficState[] karts, int passer)
        {
            if (IsPassing(passer))
            {
                return;
            }

            int leader = NextAhead(karts, passer, out float ahead);
            if (leader < 0
                || IsPassing(leader)
                || karts[passer].Pace <= karts[leader].Pace
                || ahead - specs.Length > tuning.PassStartGap
                || line.StraightAhead(karts[passer].Position.Distance) <= 0f
                || line.StraightAhead(karts[leader].Position.Distance) < tuning.PassMinStraight)
            {
                return;
            }

            // The passer needs a free place to come back to in front of the slower kart.
            int third = NextAhead(karts, leader, out float roomAhead);
            if (third >= 0 && third != passer && roomAhead < 2f * (specs.Length + tuning.FollowGap) + tuning.FollowGap)
            {
                return;
            }

            passes.Add(new Pass { Passer = passer, Yielder = leader });
        }

        int NextAhead(TrafficState[] karts, int self, out float distance)
        {
            int next = -1;
            distance = float.MaxValue;
            for (int other = 0; other < karts.Length; other++)
            {
                float ahead = line.Ahead(karts[self].Position.Distance, karts[other].Position.Distance);
                if (other != self && ahead < distance)
                {
                    distance = ahead;
                    next = other;
                }
            }

            return next;
        }

        bool IsPassing(int kart)
        {
            foreach (Pass pass in passes)
            {
                if (pass.Passer == kart || pass.Yielder == kart)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
