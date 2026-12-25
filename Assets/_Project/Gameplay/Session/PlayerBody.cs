using TrackTycoon.Core.Session;
using TrackTycoon.Gameplay.Karts;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>
    /// What the lot and the other players know of a person: the number, where they stand, their hands and what
    /// they look like. Their own computer decides where they stand.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkTransform))]
    public sealed class PlayerBody : NetworkBehaviour
    {
        [SerializeField] Transform eyes;
        [SerializeField] Transform hands;
        [Tooltip("Shown to the others only. The eyes of the person at this computer are inside it.")]
        [SerializeField] GameObject visual;
        [Tooltip("Takes the colour of the player's number.")]
        [SerializeField] Renderer shirt;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        readonly NetworkVariable<int> number = new NetworkVariable<int>(PlayerSlots.None);
        float eyeHeight;

        /// <summary>The number the rules know this player by. Right from the moment the body appears.</summary>
        public int Number => number.Value;
        public Transform Hands => hands;
        /// <summary>Not where the camera is: that one moves into the kart while its owner drives.</summary>
        public Vector3 EyePosition => transform.position + Vector3.up * eyeHeight;
        /// <summary>The lot this body stands on; null when it has already been left.</summary>
        public LotSession Lot { get; private set; }

        void Awake() => eyeHeight = eyes.localPosition.y;

        public override void OnNetworkSpawn()
        {
            Lot = LotSession.Of(NetworkManager);
            if (IsServer)
            {
                number.Value = Lot.SlotOf(OwnerClientId);
            }

            visual.SetActive(!IsOwner);
            var paint = new MaterialPropertyBlock();
            paint.SetColor(BaseColor, KartFleet.ColorOf(Number));
            shirt.SetPropertyBlock(paint);
            if (Lot != null)
            {
                Lot.Enter(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Lot != null)
            {
                Lot.Leave(this);
            }
        }

        /// <summary>Puts the body somewhere else without the others seeing it slide there. Only on its owner's computer.</summary>
        public void StandAt(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            GetComponent<NetworkTransform>().Teleport(position, rotation, transform.localScale);
        }

        // After the kart has moved in this frame.
        void LateUpdate()
        {
            if (!IsSpawned || IsOwner || Lot == null)
            {
                return;
            }

            if (Lot.PlayerKart.Rider == Number)
            {
                // Sits where the rider's eyes are; what is below the kart is below the ground too.
                Transform seat = Lot.PlayerKart.Seat;
                visual.transform.SetPositionAndRotation(seat.position - Vector3.up * eyeHeight, Quaternion.Euler(0f, seat.eulerAngles.y, 0f));
            }
            else
            {
                visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
        }
    }
}
