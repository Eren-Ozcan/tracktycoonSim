using System;

namespace TrackTycoon.Core.Saving
{
    /// <summary>
    /// A lot as it is written to a file: always an evening, because a day that is left starts over from its
    /// morning. Plain fields only. When one is added, renamed or means something else, raise
    /// <see cref="CurrentVersion"/> and lift older files in <see cref="Upgrade"/>.
    /// </summary>
    [Serializable]
    public sealed class LotSave
    {
        public const int CurrentVersion = 1;

        public int Version;
        /// <summary>The day that comes next.</summary>
        public int Day;
        /// <summary>A day has been opened before, so nobody has to be shown how.</summary>
        public bool HasOpened;
        public int Money;
        /// <summary>What was spent since the last day ended, as DaySummary writes it.</summary>
        public int[] Today = Array.Empty<int>();
        /// <summary>Empty before the first day is over.</summary>
        public int[] LastDay = Array.Empty<int>();
        public int Karts;
        public int KartsOrdered;
        /// <summary>For the truck of the next evening. Types are stored by name, so that a new one never moves the others.</summary>
        public string[] Ordered = Array.Empty<string>();
        public int BarriersOrdered;
        /// <summary>Not unloaded yet; the truck comes again with it.</summary>
        public string[] OnTruck = Array.Empty<string>();
        public int BarriersOnTruck;
        /// <summary>In the order of their numbers.</summary>
        public PieceSave[] Pieces = Array.Empty<PieceSave>();
        /// <summary>For every barrier the number of its corner, or <see cref="OnStack"/>.</summary>
        public int[] Barriers = Array.Empty<int>();
        /// <summary>Every kart the lot has room for, bought or not.</summary>
        public KartSave[] KartStates = Array.Empty<KartSave>();
        public PlaceSave EveningKart = new PlaceSave();

        public const int OnStack = -1;

        /// <summary>Lifts a file of an older version to this one, one version at a time. There is no older one yet.</summary>
        public void Upgrade()
        {
        }
    }

    [Serializable]
    public sealed class PieceSave
    {
        public string Type;
        public bool IsFitted;
        /// <summary>Only meaningful while it is fitted.</summary>
        public int CellX;
        public int CellZ;
        public int Turns;
        /// <summary>Only meaningful while it is loose.</summary>
        public PlaceSave Place = new PlaceSave();
    }

    [Serializable]
    public sealed class KartSave
    {
        public float Fuel;
        public float Damage;
        /// <summary>Broken down and not yet towed; then it stands at <see cref="Place"/>.</summary>
        public bool IsStranded;
        public PlaceSave Place = new PlaceSave();
    }

    /// <summary>A place on the lot in world space. Whatever stands on the lot stands upright.</summary>
    [Serializable]
    public sealed class PlaceSave
    {
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
    }
}
