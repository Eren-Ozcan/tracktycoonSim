using System;
using TrackTycoon.Core.Karts;

namespace TrackTycoon.Core.Business
{
    /// <summary>
    /// What customers feel of a track. Difficulty counts the corners of one lap and the changes of direction
    /// between them; speed is the average a good driver reaches. Both run from 0 to 1.
    /// </summary>
    public readonly struct TrackCharacter
    {
        const float SampleSpacing = 0.25f;
        const float QuarterTurn = MathF.PI * 0.5f;

        public readonly float Difficulty;
        public readonly float Speed;

        public TrackCharacter(float difficulty, float speed)
        {
            Difficulty = difficulty;
            Speed = speed;
        }

        /// <param name="tightestCurvature">1 / radius of the tightest corner piece there is.</param>
        public static TrackCharacter Of(RacingLine line, SpeedPlan plan, float tightestCurvature, TrackScale scale)
        {
            int samples = Math.Max(1, (int)MathF.Ceiling(line.Length / SampleSpacing));
            float spacing = line.Length / samples;
            float points = 0f;
            float seconds = 0f;
            int lastTurn = LastTurn(line);
            for (int i = 0; i < samples; i++)
            {
                float distance = (i + 0.5f) * spacing;
                float curvature = line.CurvatureAt(distance);
                seconds += spacing / plan.SpeedAt(distance);
                if (curvature == 0f)
                {
                    continue;
                }

                float tightness = MathF.Abs(curvature);
                points += scale.CornerPoints * (tightness / tightestCurvature) * (tightness * spacing / QuarterTurn);
                int turn = Math.Sign(curvature);
                points += turn == lastTurn ? 0f : scale.DirectionChangePoints;
                lastTurn = turn;
            }

            return new TrackCharacter(
                Score(points, scale.EasyPoints, scale.HardPoints),
                Score(line.Length / seconds, scale.SlowSpeed, scale.FastSpeed));
        }

        /// <summary>The corner before the start line, so that a lap counts the same wherever it begins.</summary>
        static int LastTurn(RacingLine line)
        {
            for (float back = SampleSpacing * 0.5f; back < line.Length; back += SampleSpacing)
            {
                float curvature = line.CurvatureAt(-back);
                if (curvature != 0f)
                {
                    return Math.Sign(curvature);
                }
            }

            return 0;
        }

        static float Score(float value, float zero, float one) => Math.Clamp((value - zero) / (one - zero), 0f, 1f);
    }
}
