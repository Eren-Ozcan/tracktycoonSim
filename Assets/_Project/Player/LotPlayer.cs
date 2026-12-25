using TrackTycoon.Gameplay.Session;
using Unity.Netcode;
using UnityEngine;

namespace TrackTycoon.Player
{
    /// <summary>
    /// One person on the lot. Everything that reads keys and mouse, sees or hears is off in the prefab and is
    /// switched on only for the person at this computer: all bodies share one set of input actions, and a
    /// foreign body that switched them off would leave the local player deaf.
    /// </summary>
    [RequireComponent(typeof(Builder), typeof(KartRider), typeof(FirstPersonController))]
    public sealed class LotPlayer : NetworkBehaviour
    {
        [SerializeField] CharacterController body;
        [SerializeField] Camera eyes;
        [SerializeField] AudioListener ears;

        readonly NetworkVariable<int> number = new NetworkVariable<int>();

        /// <summary>The person at this computer; null while nobody is on the lot.</summary>
        public static LotPlayer Local { get; private set; }

        public int Number => number.Value;
        public Builder Builder { get; private set; }
        public KartRider Rider { get; private set; }

        void Awake()
        {
            Builder = GetComponent<Builder>();
            Rider = GetComponent<KartRider>();
        }

        public override void OnNetworkSpawn()
        {
            var session = FindFirstObjectByType<LotSession>();
            if (IsServer)
            {
                number.Value = session.SlotOf(OwnerClientId);
            }

            Builder.Enter(session.Site, this);
            Rider.Enter(session.PlayerKart);
            if (!IsOwner)
            {
                return;
            }

            Local = this;
            eyes.enabled = true;
            ears.enabled = true;
            body.enabled = true;
            GetComponent<FirstPersonController>().enabled = true;
            Builder.enabled = true;
            Rider.enabled = true;
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this)
            {
                Local = null;
            }
        }
    }
}
