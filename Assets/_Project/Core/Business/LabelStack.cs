using System;
using System.Collections.Generic;
using System.Linq;

namespace TrackTycoon.Core.Business
{
    /// <summary>A label above somebody's head, in metres, as the camera has it: to its right, above it, ahead of it.</summary>
    public struct Label
    {
        public float Right;
        public float Up;
        public float Ahead;
        public float HalfWidth;
        public float HalfHeight;
    }

    /// <summary>Keeps labels readable that would cover each other: the nearest stays, those behind it rise above it.</summary>
    public static class LabelStack
    {
        const float NearestAhead = 0.1f;

        struct Box
        {
            public float Left;
            public float Right;
            public float Bottom;
            public float Top;
        }

        /// <summary>How far each label has to rise, in metres.</summary>
        /// <param name="gap">Free room between two labels, in metres at the distance of the one that rises.</param>
        /// <param name="most">No label rises further, even if it stays covered: it has to be seen whose it is.</param>
        public static float[] Lifts(IReadOnlyList<Label> labels, float gap, float most)
        {
            var lifts = new float[labels.Count];
            var taken = new List<Box>();
            foreach (int index in Enumerable.Range(0, labels.Count).Where(i => labels[i].Ahead > NearestAhead).OrderBy(i => labels[i].Ahead))
            {
                Label label = labels[index];
                float lift = 0f;
                Box box = BoxOf(label, lift);
                // Every rise clears at least one label for good, so this ends.
                while (lift < most && taken.Any(other => Overlap(box, other)))
                {
                    float top = taken.Where(other => Overlap(box, other)).Max(other => other.Top);
                    lift = Math.Min(most, lift + (top - box.Bottom) * label.Ahead + gap);
                    box = BoxOf(label, lift);
                }

                lifts[index] = lift;
                taken.Add(box);
            }

            return lifts;
        }

        /// <summary>What it covers on the screen, which shrinks with the distance.</summary>
        static Box BoxOf(Label label, float lift) => new Box
        {
            Left = (label.Right - label.HalfWidth) / label.Ahead,
            Right = (label.Right + label.HalfWidth) / label.Ahead,
            Bottom = (label.Up + lift - label.HalfHeight) / label.Ahead,
            Top = (label.Up + lift + label.HalfHeight) / label.Ahead,
        };

        static bool Overlap(Box a, Box b) => a.Left < b.Right && b.Left < a.Right && a.Bottom < b.Top && b.Bottom < a.Top;
    }
}
