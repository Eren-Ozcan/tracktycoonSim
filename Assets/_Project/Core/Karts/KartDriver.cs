using System;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Core.Karts
{
    /// <summary>A kart as its driver feels it, in the track's own space.</summary>
    public struct KartMotion
    {
        public TrackPoint Position;
        /// <summary>Unit vector out of the kart's nose.</summary>
        public TrackPoint Forward;
        /// <summary>Speed along Forward; negative when rolling backwards.</summary>
        public float Speed;
    }

    /// <summary>Pedals and steering wheel. The same input a player will give.</summary>
    public struct KartInput
    {
        /// <summary>1 is full throttle, -1 is full brake and then reverse.</summary>
        public float Throttle;
        /// <summary>1 is full right, -1 is full left.</summary>
        public float Steer;
    }

    public enum DriverState
    {
        Driving,
        Reversing,
        /// <summary>The driver has given up: the kart has to be put back on the road.</summary>
        NeedsRescue,
    }

    /// <summary>
    /// Drives one kart around a racing line and notices when it is stuck or off the road. First it tries to
    /// get free by itself; when that fails it asks for a rescue. It only decides, it never moves the kart.
    /// </summary>
    public sealed class KartDriver
    {
        const float StillSpeed = 0.4f;
        const float WantsToMoveSpeed = 1f;
        const float ProgressStep = 1f;
        const float RecoveredAfter = 6f;
        const float ManoeuvreSpeed = 3f;
        const float SpeedResponse = 1.5f;

        readonly RacingLine line;
        readonly SpeedPlan plan;
        readonly KartSpecs specs;
        readonly DriverTuning tuning;

        float lane;
        float stuckTime;
        float offRoadTime;
        float idleTime;
        float reverseTime;
        int reverseAttempts;
        float idleMark;
        float recoveryMark;

        public KartDriver(RacingLine line, SpeedPlan plan, KartSpecs specs, DriverTuning tuning, float pace, float startDistance, float startLane = 0f)
        {
            this.line = line;
            this.plan = plan;
            this.specs = specs;
            this.tuning = tuning;
            Pace = pace;
            lane = startLane;
            Position = new LinePosition(line.Wrap(startDistance), startLane);
        }

        public float Pace { get; }
        public DriverState State { get; private set; }
        public LinePosition Position { get; private set; }

        /// <summary>Metres driven along the lap since the start; driving backwards takes away from it.</summary>
        public float Travelled { get; private set; }

        public int Laps => Math.Max(0, (int)(Travelled / line.Length));

        /// <summary>Updates <see cref="Position"/>. Call for every kart before the traffic rules are applied.</summary>
        public void Observe(in KartMotion motion)
        {
            LinePosition now = line.Locate(motion.Position, Position.Distance);
            Travelled += line.Delta(Position.Distance, now.Distance);
            Position = now;
        }

        public KartInput Drive(in KartMotion motion, in TrafficOrder order, bool clearBehind, float deltaTime)
        {
            float laneStep = tuning.LaneChangeSpeed * deltaTime;
            lane += Math.Clamp(order.Lane - lane, -laneStep, laneStep);

            float steer = SteerTowardsLine(motion, out bool facingAway);
            float wanted = MathF.Min(plan.SpeedAt(Position.Distance) * Pace * order.PaceFactor, order.SpeedLimit);
            if (facingAway)
            {
                wanted = MathF.Min(wanted, ManoeuvreSpeed);
            }

            UpdateState(motion, wanted, clearBehind, deltaTime);
            switch (State)
            {
                case DriverState.Reversing:
                    // Rolling backwards swings the nose the other way, so steer away from the line.
                    return new KartInput { Throttle = -1f, Steer = -steer };
                case DriverState.NeedsRescue:
                    return default;
            }

            float throttle = Math.Clamp((wanted - motion.Speed) * SpeedResponse, -1f, 1f);
            if (throttle < 0f && motion.Speed < StillSpeed)
            {
                // Holding the brake at a standstill would start reversing.
                throttle = 0f;
            }

            return new KartInput { Throttle = throttle, Steer = steer };
        }

        /// <summary>The kart has been put back on the line. Distance lost or gained that way does not count.</summary>
        public void OnRescued(float distance, float newLane = 0f)
        {
            Position = new LinePosition(line.Wrap(distance), newLane);
            State = DriverState.Driving;
            lane = newLane;
            stuckTime = offRoadTime = idleTime = reverseTime = 0f;
            reverseAttempts = 0;
            idleMark = recoveryMark = Travelled;
        }

        /// <summary>Pure pursuit: the steering arc that leads through a point further along the line.</summary>
        float SteerTowardsLine(in KartMotion motion, out bool facingAway)
        {
            float reach = tuning.LookAhead + tuning.LookAheadPerSpeed * MathF.Max(0f, motion.Speed);
            TrackPoint target = line.PointAt(Position.Distance + reach, lane);
            float dx = target.X - motion.Position.X;
            float dz = target.Z - motion.Position.Z;
            TrackPoint right = motion.Forward.Rotated(1);
            float ahead = dx * motion.Forward.X + dz * motion.Forward.Z;
            float aside = dx * right.X + dz * right.Z;
            float distance = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz));

            facingAway = ahead < distance * 0.7f;
            if (ahead < 0f)
            {
                return aside >= 0f ? 1f : -1f;
            }

            return Math.Clamp(2f * aside / (distance * distance) / specs.MaxCurvature, -1f, 1f);
        }

        void UpdateState(in KartMotion motion, float wantedSpeed, bool clearBehind, float deltaTime)
        {
            if (State == DriverState.NeedsRescue)
            {
                return;
            }

            if (MathF.Abs(Travelled - idleMark) >= ProgressStep)
            {
                idleMark = Travelled;
                idleTime = 0f;
            }

            if (Travelled - recoveryMark >= RecoveredAfter)
            {
                recoveryMark = Travelled;
                reverseAttempts = 0;
            }

            idleTime += deltaTime;
            bool offRoad = MathF.Abs(Position.Lateral) > TrackGrid.RoadWidth * 0.5f;
            offRoadTime = offRoad ? offRoadTime + deltaTime : 0f;
            if (idleTime > tuning.IdleSeconds || offRoadTime > tuning.OffRoadSeconds)
            {
                State = DriverState.NeedsRescue;
                return;
            }

            if (State == DriverState.Reversing)
            {
                reverseTime += deltaTime;
                if (reverseTime >= tuning.ReverseSeconds || !clearBehind)
                {
                    State = DriverState.Driving;
                    stuckTime = 0f;
                }

                return;
            }

            bool still = MathF.Abs(motion.Speed) < StillSpeed && wantedSpeed > WantsToMoveSpeed;
            stuckTime = still ? stuckTime + deltaTime : 0f;
            if (stuckTime < tuning.StuckSeconds)
            {
                return;
            }

            if (reverseAttempts < tuning.ReverseAttempts && clearBehind)
            {
                State = DriverState.Reversing;
                reverseTime = 0f;
                reverseAttempts++;
                recoveryMark = Travelled;
            }
            else
            {
                State = DriverState.NeedsRescue;
            }
        }
    }
}
