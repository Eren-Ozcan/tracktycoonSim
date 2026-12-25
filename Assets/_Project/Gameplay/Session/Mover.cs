using TrackTycoon.Gameplay.Karts;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    public enum MoverKind
    {
        Truck,
        PlayerKart,
        RaceKart,
    }

    /// <summary>
    /// Carries the place of one kart or of the truck to the other computers. It is not seen itself. On the
    /// owner's computer it goes where the real thing is; everywhere else the real thing goes where it is. So
    /// each player's own scene and prefabs decide what the thing looks like.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkTransform))]
    public sealed class Mover : NetworkBehaviour
    {
        /// <summary>Nothing on the lot drives this far within one frame, so it was put there.</summary>
        const float Jump = 3f;

        readonly NetworkVariable<MoverKind> kind = new NetworkVariable<MoverKind>();
        readonly NetworkVariable<int> number = new NetworkVariable<int>();

        NetworkTransform network;
        MoverKind assignedKind;
        int assignedNumber;
        LotSession lot;
        Kart kart;
        Transform thing;

        /// <summary>False when what it stands for has been taken off the lot.</summary>
        internal bool HasThing => thing != null;
        internal MoverKind Kind => kind.Value;
        internal Kart Kart => kart;

        void Awake() => network = GetComponent<NetworkTransform>();

        /// <summary>Called by the host before it is spawned.</summary>
        internal void StandFor(MoverKind newKind, Transform newThing, int newNumber = 0)
        {
            assignedKind = newKind;
            assignedNumber = newNumber;
            thing = newThing;
            transform.SetPositionAndRotation(thing.position, thing.rotation);
        }

        public override void OnNetworkSpawn()
        {
            lot = LotSession.Of(NetworkManager);
            if (IsServer)
            {
                kind.Value = assignedKind;
                number.Value = assignedNumber;
            }
            else if (lot != null)
            {
                thing = FindThing();
            }

            kart = thing != null ? thing.GetComponent<Kart>() : null;
            if (kart != null && !IsOwner)
            {
                // Before the physics gets to move it.
                kart.Follow(transform.position, transform.rotation);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer && Kind == MoverKind.RaceKart && kart != null)
            {
                lot.Day.Fleet.Remove(kart);
            }
        }

        Transform FindThing()
        {
            switch (Kind)
            {
                case MoverKind.Truck: return lot.Day.Truck.transform;
                case MoverKind.PlayerKart: return lot.PlayerKart.transform;
                default: return lot.Day.Fleet.Add(number.Value).transform;
            }
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner || thing == null)
            {
                return;
            }

            if (kart != null)
            {
                kart.StopFollowing();
            }

            bool jumped = Vector3.Distance(transform.position, thing.position) > Jump;
            transform.SetPositionAndRotation(thing.position, thing.rotation);
            if (jumped)
            {
                network.Teleport(thing.position, thing.rotation, transform.localScale);
            }
        }

        // The network has moved this object just before.
        void LateUpdate()
        {
            if (!IsSpawned || IsOwner || thing == null)
            {
                return;
            }

            if (kart != null)
            {
                kart.Follow(transform.position, transform.rotation);
            }
            else
            {
                thing.SetPositionAndRotation(transform.position, transform.rotation);
            }
        }
    }
}
