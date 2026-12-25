using TrackTycoon.Core.Karts;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Session;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrackTycoon.Player
{
    /// <summary>
    /// Puts the player's eyes in the kart while they ride it, passes on the pedals and the wheel, and sets
    /// the player down beside it afterwards. Reads the "Kart" action map.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController), typeof(Builder), typeof(CharacterController))]
    public sealed class KartRider : MonoBehaviour
    {
        const string ActionMapName = "Kart";
        const float StepOutDistance = 1.4f;

        [SerializeField] InputActionAsset inputActions;
        [SerializeField] Transform eyes;

        LotSession lot;
        PlayerBody person;
        RideableKart kart;
        FirstPersonController walker;
        Builder builder;
        CharacterController body;
        InputActionMap map;
        InputAction drive;
        InputAction exit;
        Transform neck;
        Vector3 eyesPosition;

        public RideableKart Kart => kart;
        public bool IsRiding { get; private set; }

        void Awake()
        {
            walker = GetComponent<FirstPersonController>();
            builder = GetComponent<Builder>();
            body = GetComponent<CharacterController>();
            map = inputActions.FindActionMap(ActionMapName, throwIfNotFound: true);
            drive = map.FindAction("Drive", throwIfNotFound: true);
            exit = map.FindAction("Exit", throwIfNotFound: true);
        }

        internal void Enter(LotSession session, PlayerBody self)
        {
            lot = session;
            person = self;
            kart = session.PlayerKart;
        }

        /// <summary>The body is about to vanish; the eyes go with it instead of staying behind in the kart.</summary>
        internal void TakeEyesBack()
        {
            if (IsRiding && gameObject.scene.isLoaded)
            {
                eyes.SetParent(neck, false);
            }
        }

        void OnDisable() => map?.Disable();

        void Update()
        {
            bool shouldRide = kart.Rider == person.Number;
            if (shouldRide != IsRiding)
            {
                if (shouldRide)
                {
                    SitDown();
                }
                else
                {
                    StepOut();
                }
            }

            if (!IsRiding)
            {
                return;
            }

            Vector2 wanted = PlayerControl.IsOnScreen ? Vector2.zero : drive.ReadValue<Vector2>();
            kart.RequestDrive(person.Number, new KartInput { Throttle = wanted.y, Steer = wanted.x });
            if (!PlayerControl.IsOnScreen && exit.WasPressedThisFrame())
            {
                lot.Link.ExitKart();
            }
        }

        void SitDown()
        {
            IsRiding = true;
            builder.enabled = false;
            walker.enabled = false;
            body.enabled = false;
            // The walker lets go of the cursor when it stops; the rider still has no use for it.
            PlayerControl.LockCursor(true);
            neck = eyes.parent;
            eyesPosition = eyes.localPosition;
            eyes.SetParent(kart.Seat, false);
            eyes.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            map.Enable();
        }

        void StepOut()
        {
            IsRiding = false;
            map.Disable();
            person.StandAt(FreeSpotBeside(), Quaternion.Euler(0f, kart.transform.eulerAngles.y, 0f));
            eyes.SetParent(neck, false);
            eyes.SetLocalPositionAndRotation(eyesPosition, Quaternion.identity);
            body.enabled = true;
            walker.enabled = true;
            builder.enabled = true;
        }

        Vector3 FreeSpotBeside()
        {
            Vector3 beside = Vector3.ProjectOnPlane(kart.transform.right, Vector3.up).normalized * StepOutDistance;
            Vector3 ahead = Vector3.ProjectOnPlane(kart.transform.forward, Vector3.up).normalized * (StepOutDistance + 0.4f);
            foreach (Vector3 offset in new[] { -beside, beside, -ahead, ahead })
            {
                Vector3 spot = kart.transform.position + offset;
                spot.y = kart.transform.position.y + 0.2f;
                Vector3 bottom = spot + Vector3.up * (body.radius + 0.05f);
                if (!Physics.CheckCapsule(bottom, spot + Vector3.up * (body.height - body.radius), body.radius))
                {
                    return spot;
                }
            }

            // Boxed in on all sides: climb out over the kart.
            return kart.transform.position + Vector3.up;
        }
    }
}
