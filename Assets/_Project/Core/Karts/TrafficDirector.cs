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
    /// A broken kart stands at the right edge of the road; everybody goes by on its left, one after another.
    /// </summary>
    public sealed class TrafficDirector
    {
        const float LookAhead = 20f;
        const float SideMargin = 0.2f;
        const float SettleDistance = 4f;
        const float MaxPassSeconds = 8f;
        const float SettlePace = 0.5f;
        /// <summary>From here on a kart drives on the left of a standing one.</summary>
        const float AvoidFrom = 12f;
        /// <summary>Slowest approach to a standing kart. Faster than a stuck driver, so nobody waits behind it for ever.</summary>
        const float CreepSpeed = 2f;
        const float RestStep = 0.25f;
        const float RestGap = 0.2f;
        const int NotStanding = -1;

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
        readonly IReadOnlyList<LinePosition> standing;

        /// <param name="standing">Broken karts at the edge of the road, or on their way there. Read again at every update.</param>
        public TrafficDirector(RacingLine line, KartSpecs specs, DriverTuning tuning, IReadOnlyList<LinePosition> standing = null)
        {
            this.standing = standing ?? Array.Empty<LinePosition>();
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
                orders[i] = new TrafficOrder
                {
                    Lane = LaneAt(karts[i].Position.Distance),
                    PaceFactor = 1f,
                    SpeedLimit = MathF.Min(QueueSpeed(karts, karts[i].Position, i), StandingSpeed(karts[i].Position)),
                };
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

        /// <summary>A kart has left the race for good; the ones after it move up by one.</summary>
        public void Leave(int kart)
        {
            Forget(kart);
            for (int i = 0; i < passes.Count; i++)
            {
                Pass pass = passes[i];
                pass.Passer -= pass.Passer > kart ? 1 : 0;
                pass.Yielder -= pass.Yielder > kart ? 1 : 0;
                passes[i] = pass;
            }
        }

        /// <summary>Forgets a kart's pass, for example when it has been put back on the road elsewhere.</summary>
        public void Forget(int kart)
        {
            passes.RemoveAll(pass => pass.Passer == kart || pass.Yielder == kart);
        }

        /// <summary>The lane of a kart that is alone at this place: the middle, or the left beside a broken kart.</summary>
        /// <param name="self">For a broken kart its own place in the list, because it need not avoid itself.</param>
        public float LaneAt(float distance, int self = NotStanding)
        {
            for (int i = 0; i < standing.Count; i++)
            {
                float ahead = i == self ? float.MaxValue : line.Delta(distance, standing[i].Distance);
                if (ahead > -specs.Length - tuning.FollowGap && ahead < AvoidFrom)
                {
                    return -tuning.LaneOffset;
                }
            }

            return 0f;
        }

        /// <summary>
        /// Where a kart that breaks down here comes to rest: the next place on a straight that no other broken
        /// kart has taken. When there is none within reach, any free place at the edge will do.
        /// </summary>
        /// <param name="reach">How far it can still roll to find a straight.</param>
        public float RestingPlace(float from, float reach = float.MaxValue, int self = NotStanding)
        {
            foreach (bool onStraight in new[] { true, false })
            {
                for (float ahead = 0f; ahead < line.Length && (!onStraight || ahead <= reach); ahead += RestStep)
                {
                    float distance = line.Wrap(from + ahead);
                    if ((!onStraight || line.StraightAhead(distance - specs.Length * 0.5f) >= specs.Length) && IsFree(distance, self))
                    {
                        return distance;
                    }
                }
            }

            return line.Wrap(from);
        }

        bool IsFree(float distance, int self)
        {
            for (int i = 0; i < standing.Count; i++)
            {
                if (i != self && MathF.Abs(line.Delta(distance, standing[i].Distance)) < specs.Length + RestGap)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>How fast a broken kart may roll to its resting place without running into anybody.</summary>
        public float LimpSpeed(TrafficState[] karts, LinePosition self, float wanted, float left)
        {
            float limit = MathF.Min(wanted, MathF.Sqrt(tuning.PlannedBraking * MathF.Max(0f, left)));
            return MathF.Min(limit, QueueSpeed(karts, self, NotStanding));
        }

        /// <summary>Slows down for a broken kart until there is room to go by.</summary>
        float StandingSpeed(LinePosition self)
        {
            float limit = float.MaxValue;
            foreach (LinePosition broken in standing)
            {
                float ahead = line.Delta(self.Distance, broken.Distance);
                if (ahead > 0f && ahead < AvoidFrom && MathF.Abs(self.Lateral - broken.Lateral) <= specs.Width + SideMargin)
                {
                    float room = MathF.Max(0f, ahead - specs.Length - tuning.FollowGap);
                    limit = MathF.Min(limit, MathF.Max(CreepSpeed, MathF.Sqrt(2f * tuning.PlannedBraking * room)));
                }
            }

            return limit;
        }

        /// <summary>Road ahead on which two karts fit side by side.</summary>
        float WideRoadAhead(float distance)
        {
            float free = line.StraightAhead(distance);
            foreach (LinePosition broken in standing)
            {
                float ahead = line.Delta(distance, broken.Distance);
                if (ahead > -specs.Length - tuning.FollowGap)
                {
                    free = MathF.Min(free, MathF.Max(0f, ahead - AvoidFrom));
                }
            }

            return free;
        }

        /// <summary>The highest speed from which the kart can still stop behind whatever is in its lane.</summary>
        float QueueSpeed(TrafficState[] karts, LinePosition place, int self)
        {
            float limit = float.MaxValue;
            for (int other = 0; other < karts.Length; other++)
            {
                if (other == self)
                {
                    continue;
                }

                float ahead = line.Ahead(place.Distance, karts[other].Position.Distance);
                float beside = MathF.Abs(place.Lateral - karts[other].Position.Lateral);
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

            float straight = WideRoadAhead(karts[pass.Passer].Position.Distance);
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
                || WideRoadAhead(karts[passer].Position.Distance) <= 0f
                || WideRoadAhead(karts[leader].Position.Distance) < tuning.PassMinStraight)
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
