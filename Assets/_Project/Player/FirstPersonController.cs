using TrackTycoon.Core.Settings;
using TrackTycoon.Player.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrackTycoon.Player
{
    /// <summary>
    /// First-person walking and looking. Yaw turns the body, pitch turns only the camera pivot.
    /// Reads the "Move" and "Look" actions of the "Player" action map.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        const string ActionMapName = "Player";
        const string MoveActionName = "Move";
        const string LookActionName = "Look";

        [SerializeField] InputActionAsset inputActions;
        [SerializeField] Transform cameraPivot;

        [Header("Movement")]
        [SerializeField] float walkSpeed = 4.5f;
        [SerializeField] float gravity = -20f;

        [Header("Look")]
        [Tooltip("Degrees of rotation per unit of look input (mouse: per pixel).")]
        [SerializeField] float lookSensitivity = 0.12f;
        [SerializeField] float maxPitch = 85f;

        CharacterController controller;
        InputActionMap playerMap;
        InputAction moveAction;
        InputAction lookAction;
        float pitch;
        float verticalVelocity;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            // The default threshold (0.001) swallows whole frames at very high frame rates:
            // the per-frame step falls below it, the controller does not move and reports not grounded.
            controller.minMoveDistance = 0f;
        }

        void OnEnable()
        {
            playerMap = inputActions.FindActionMap(ActionMapName, throwIfNotFound: true);
            moveAction = playerMap.FindAction(MoveActionName, throwIfNotFound: true);
            lookAction = playerMap.FindAction(LookActionName, throwIfNotFound: true);
            playerMap.Enable();
            PlayerControl.LockCursor(true);
        }

        void OnDisable()
        {
            playerMap?.Disable();
            PlayerControl.LockCursor(false);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && isActiveAndEnabled)
            {
                PlayerControl.LockCursor(true);
            }
        }

        void Update()
        {
            Look();
            Move();
        }

        void Look()
        {
            // A free cursor means the player is not steering the view (editor Escape, lost focus).
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            GameSettings settings = SettingsKeeper.Current;
            Vector2 look = lookAction.ReadValue<Vector2>() * (lookSensitivity * settings.LookSpeed);
            look.y = settings.InvertLook ? -look.y : look.y;
            transform.Rotate(0f, look.x, 0f, Space.Self);
            pitch = Mathf.Clamp(pitch - look.y, -maxPitch, maxPitch);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Move()
        {
            Vector2 input = PlayerControl.IsOnScreen ? Vector2.zero : Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            Vector3 horizontal = (transform.right * input.x + transform.forward * input.y) * walkSpeed;

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                // Small downward push keeps the controller in contact with the ground.
                verticalVelocity = -2f;
            }

            verticalVelocity += gravity * Time.deltaTime;
            controller.Move((horizontal + Vector3.up * verticalVelocity) * Time.deltaTime);
        }
    }
}
