using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Karts;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Day
{
    /// <summary>
    /// The kart a player may drive in the evening. Decides who sits in it; the rider only sends pedal and
    /// steering input. It goes back to its parking spot before the day opens.
    /// </summary>
    [RequireComponent(typeof(Kart))]
    public sealed class RideableKart : Usable
    {
        const int Nobody = -1;
        const float TippedOver = 0.4f;
        const float SecondsOnItsSide = 1.5f;
        const float FallenBelow = -2f;

        [SerializeField] DayManager day;
        [Tooltip("Where the rider's eyes are.")]
        [SerializeField] Transform seat;
        [SerializeField] Color paint = new Color(0.94f, 0.5f, 0.18f);

        Kart kart;
        KartInput input;
        Vector3 parkedPosition;
        Quaternion parkedRotation;
        float tippedSeconds;

        public int Rider { get; private set; } = Nobody;
        public bool HasRider => Rider != Nobody;
        public Transform Seat => seat;
        public float Speed => kart.ForwardSpeed;

        void Awake()
        {
            kart = GetComponent<Kart>();
            kart.SetPaint(paint);
            parkedPosition = transform.position;
            parkedRotation = transform.rotation;
        }

        public BuildRefusal CanEnter(int player)
        {
            if (day.Phase != DayPhase.Evening)
            {
                return BuildRefusal.DayIsOpen;
            }

            if (HasRider)
            {
                return BuildRefusal.KartInUse;
            }

            return day.Site.HandsAreFree(player) ? BuildRefusal.None : BuildRefusal.HandsFull;
        }

        public override BuildRefusal Use(int player)
        {
            BuildRefusal refusal = CanEnter(player);
            if (refusal == BuildRefusal.None)
            {
                Rider = player;
            }

            return refusal;
        }

        /// <summary>Pedals and wheel stay on the rider's own computer, which is the one that moves the kart.</summary>
        public void RequestDrive(int player, KartInput wanted)
        {
            if (player == Rider)
            {
                input = wanted;
            }
        }

        public void RequestExit(int player)
        {
            if (player == Rider)
            {
                Rider = Nobody;
                input = default;
            }
        }

        /// <summary>Takes over who sits in the host's kart. Only for a copy that follows the host.</summary>
        internal void Mirror(int rider)
        {
            if (Rider != rider)
            {
                Rider = rider;
                input = default;
            }
        }

        /// <summary>Stands where it was left on a saved lot.</summary>
        internal void Restore(Vector3 position, Quaternion rotation) => kart.Teleport(position, rotation);

        public void ReturnToParking() => kart.Teleport(parkedPosition, parkedRotation);

        void FixedUpdate()
        {
            if (kart.IsFollowing)
            {
                return;
            }

            kart.Drive(input);
            if (kart.Position.y < FallenBelow)
            {
                ReturnToParking();
            }

            tippedSeconds = transform.up.y < TippedOver ? tippedSeconds + Time.fixedDeltaTime : 0f;
            if (tippedSeconds > SecondsOnItsSide)
            {
                Vector3 heading = Vector3.ProjectOnPlane(kart.Forward, Vector3.up);
                heading = heading.sqrMagnitude > 0.01f ? heading : Vector3.forward;
                kart.Teleport(kart.Position + Vector3.up * 0.3f, Quaternion.LookRotation(heading));
                tippedSeconds = 0f;
            }
        }
    }
}
