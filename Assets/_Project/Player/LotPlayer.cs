using TrackTycoon.Gameplay.Session;
using TrackTycoon.Player.Settings;
using Unity.Netcode;
using UnityEngine;

namespace TrackTycoon.Player
{
    /// <summary>
    /// One person on the lot. Everything that reads keys and mouse, sees or hears is off in the prefab and is
    /// switched on only for the person at this computer: all bodies share one set of input actions, and a
    /// foreign body that switched them off would leave the local player deaf.
    /// </summary>
    [RequireComponent(typeof(PlayerBody), typeof(Builder), typeof(KartRider))]
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class LotPlayer : NetworkBehaviour
    {
        [SerializeField] CharacterController body;
        [SerializeField] Camera eyes;
        [SerializeField] AudioListener ears;

        /// <summary>The person at this computer; null while nobody is on the lot.</summary>
        public static LotPlayer Local { get; private set; }

        public PlayerBody Body { get; private set; }
        public Builder Builder { get; private set; }
        public KartRider Rider { get; private set; }

        void Awake()
        {
            Body = GetComponent<PlayerBody>();
            Builder = GetComponent<Builder>();
            Rider = GetComponent<KartRider>();
        }

        public override void OnNetworkSpawn()
        {
            LotSession session = LotSession.Of(NetworkManager);
            // One computer has one pair of eyes, also when a second lot runs in the same game.
            if (!IsOwner || session == null || Local != null)
            {
                return;
            }

            Builder.Enter(session, Body);
            Rider.Enter(session, Body);

            Local = this;
            SettingsKeeper.Changed += UseSettings;
            UseSettings();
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
                Rider.TakeEyesBack();
                Local = null;
                SettingsKeeper.Changed -= UseSettings;
            }
        }

        void UseSettings() => eyes.fieldOfView = SettingsKeeper.Current.FieldOfView;
    }
}
