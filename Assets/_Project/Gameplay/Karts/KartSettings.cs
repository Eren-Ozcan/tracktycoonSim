using System;
using TrackTycoon.Core.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Karts
{
    /// <summary>How the kart's body reacts. Only the physics uses these; drivers do not plan with them.</summary>
    [Serializable]
    public sealed class KartHandling
    {
        /// <summary>How far the springs are pressed in when the kart stands still.</summary>
        public float SuspensionTravel;
        public float SuspensionDamping;
        /// <summary>Full steering lock is reached in 1 / SteerRate seconds.</summary>
        public float SteerRate;
        /// <summary>How quickly the turning speed may change, in radians per second squared.</summary>
        public float TurnResponse;
        /// <summary>Slowing down without pedals.</summary>
        public float RollingResistance;
    }

    /// <summary>All tunable numbers of a kart and of the AI that drives it.</summary>
    [CreateAssetMenu(menuName = "Track Tycoon/Kart Settings")]
    public sealed class KartSettings : ScriptableObject
    {
        [SerializeField] KartSpecs specs = new KartSpecs();
        [SerializeField] KartHandling handling = new KartHandling();
        [SerializeField] DriverTuning driver = new DriverTuning();

        public KartSpecs Specs => specs;
        public KartHandling Handling => handling;
        public DriverTuning Driver => driver;
    }
}
