using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Track;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrackTycoon.Player
{
    /// <summary>
    /// The player's hands: takes the piece the player looks at, shows where a carried piece would go and
    /// fits it on a click. It only sends requests; <see cref="BuildSite"/> decides and moves the pieces.
    /// Reads the "Build" action map.
    /// </summary>
    public sealed class Builder : MonoBehaviour
    {
        const string ActionMapName = "Build";
        const float PreviewLift = 0.02f;

        [SerializeField] InputActionAsset inputActions;
        [SerializeField] Transform eyes;
        [SerializeField] Transform hands;
        [SerializeField] Material allowedPreview;
        [SerializeField] Material refusedPreview;

        BuildSite site;
        LotPlayer owner;
        InputActionMap map;
        InputAction use;
        InputAction rotate;
        InputAction rotateWheel;
        InputAction putDown;
        TrackPiece previewed;
        GameObject preview;
        MeshRenderer[] previewParts;

        /// <summary>The number the rules know this player by.</summary>
        public int PlayerNumber => owner.Number;

        /// <summary>Clicks count only while the cursor is locked: a free one is on its way to another window.</summary>
        public bool NeedsLockedCursor { get; set; } = true;

        public BuildSite Site => site;
        public TrackPiece Carried { get; private set; }

        /// <summary>The loose or fitted piece the player looks at with empty hands.</summary>
        public TrackPiece LookedAtPiece { get; private set; }

        /// <summary>The switch, button or kart the player looks at, with or without a piece in the hands.</summary>
        public Usable LookedAtUsable { get; private set; }

        /// <summary>Where the carried piece would go, and whether it may.</summary>
        public GridCell TargetCell { get; private set; }
        public int TargetTurns { get; private set; }
        public BuildRefusal TargetRefusal { get; private set; }

        /// <summary>Whether the carried piece may be laid down in front of the player.</summary>
        public BuildRefusal PutDownRefusal { get; private set; }

        internal void Enter(BuildSite lotSite, LotPlayer player)
        {
            site = lotSite;
            owner = player;
        }

        void OnEnable()
        {
            map = inputActions.FindActionMap(ActionMapName, throwIfNotFound: true);
            use = map.FindAction("Use", throwIfNotFound: true);
            rotate = map.FindAction("Rotate", throwIfNotFound: true);
            rotateWheel = map.FindAction("RotateWheel", throwIfNotFound: true);
            putDown = map.FindAction("PutDown", throwIfNotFound: true);
            map.Enable();
        }

        void OnDisable()
        {
            map?.Disable();
            LookedAtPiece = null;
            LookedAtUsable = null;
            Carried = null;
            ShowPreview();
        }

        // After the player has moved and looked around in this frame.
        void LateUpdate()
        {
            Look();
            bool used = HandsAreFree && use.WasPressedThisFrame();
            if (LookedAtUsable != null)
            {
                if (used)
                {
                    LookedAtUsable.Use(PlayerNumber);
                }
            }
            else if (Carried != null)
            {
                Carry();
            }
            else if (LookedAtPiece != null && used)
            {
                Take(LookedAtPiece);
            }

            ShowPreview();
        }

        void Look()
        {
            Carried = site.CarriedBy(PlayerNumber);
            LookedAtPiece = null;
            LookedAtUsable = null;
            if (!Physics.Raycast(eyes.position, eyes.forward, out RaycastHit hit, site.Settings.TakeReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            LookedAtUsable = hit.collider.GetComponentInParent<Usable>();
            if (Carried == null)
            {
                LookedAtPiece = hit.collider.GetComponentInParent<TrackPiece>();
            }
        }

        void Take(TrackPiece piece)
        {
            bool wasFitted = site.IsFitted(piece);
            int turns = piece.Placement.Turns;
            if (site.RequestTake(PlayerNumber, piece, hands) != BuildRefusal.None)
            {
                return;
            }

            // A piece taken out of the road keeps its direction; a loose one starts out facing away.
            TargetTurns = wasFitted ? turns : QuarterTurns.Normalize(ViewTurns);
            Carried = piece;
            LookedAtPiece = null;
            Aim();
            HoldInHands();
        }

        void Carry()
        {
            int before = TargetTurns;
            if (HandsAreFree && rotate.WasPressedThisFrame())
            {
                TargetTurns = QuarterTurns.Normalize(TargetTurns + 1);
            }

            float wheel = HandsAreFree && rotateWheel.WasPerformedThisFrame() ? rotateWheel.ReadValue<float>() : 0f;
            if (wheel != 0f)
            {
                TargetTurns = QuarterTurns.Normalize(TargetTurns + (wheel > 0f ? 1 : -1));
            }

            Aim();
            HoldInHands();
            PutDownRefusal = site.CanPutDown(PlayerNumber, PutDownPosition(), transform.eulerAngles.y);
            // A piece that turned in this very frame has not been seen in its new direction yet.
            if (!HandsAreFree || TargetTurns != before)
            {
                return;
            }

            bool done = use.WasPressedThisFrame()
                ? site.RequestFit(PlayerNumber, TargetCell, TargetTurns) == BuildRefusal.None
                : putDown.WasPressedThisFrame()
                    && site.RequestPutDown(PlayerNumber, PutDownPosition(), transform.eulerAngles.y) == BuildRefusal.None;
            if (done)
            {
                Carried = null;
            }
        }

        /// <summary>The spot on the ground the player looks at, no further away than the reach.</summary>
        void Aim()
        {
            float reach = site.Settings.FitReach;
            Vector3 feet = new Vector3(eyes.position.x, site.transform.position.y, eyes.position.z);
            Vector3 ahead = new Vector3(eyes.forward.x, 0f, eyes.forward.z);
            float height = eyes.position.y - feet.y;
            float distance = eyes.forward.y < 0f ? Mathf.Min(reach, height * ahead.magnitude / -eyes.forward.y) : reach;
            Vector3 spot = site.transform.InverseTransformPoint(feet + ahead.normalized * distance);
            TargetCell = TrackSite.CellAround(new TrackPoint(spot.x, spot.z), Carried.Type, TargetTurns);
            TargetRefusal = site.CanFit(PlayerNumber, TargetCell, TargetTurns);
        }

        /// <summary>The piece in the hands turns with the preview, as seen from where the player faces.</summary>
        void HoldInHands()
        {
            Quaternion rotation = Quaternion.Euler(0f, (TargetTurns - ViewTurns) * 90f, 0f);
            Carried.transform.localRotation = rotation;
            Carried.transform.localPosition = -(rotation * site.KitMiddle(Carried.Type));
        }

        bool HandsAreFree => !NeedsLockedCursor || Cursor.lockState == CursorLockMode.Locked;

        int ViewTurns => Mathf.RoundToInt(Mathf.DeltaAngle(site.transform.eulerAngles.y, eyes.eulerAngles.y) / 90f);

        Vector3 PutDownPosition()
        {
            Vector3 position = transform.position + transform.forward * site.Settings.PutDownDistance;
            position.y = site.transform.position.y;
            return position;
        }

        void ShowPreview()
        {
            if (previewed != Carried)
            {
                if (preview != null)
                {
                    Destroy(preview);
                }

                previewed = Carried;
                preview = Carried != null ? CreatePreview(Carried) : null;
            }

            if (preview == null)
            {
                return;
            }

            preview.SetActive(LookedAtUsable == null);
            preview.transform.localPosition = new Vector3(TargetCell.X * TrackGrid.CellSize, PreviewLift, TargetCell.Z * TrackGrid.CellSize);
            preview.transform.localRotation = Quaternion.Euler(0f, TargetTurns * 90f, 0f);
            Material material = TargetRefusal == BuildRefusal.None ? allowedPreview : refusedPreview;
            foreach (MeshRenderer part in previewParts)
            {
                part.sharedMaterial = material;
            }
        }

        GameObject CreatePreview(TrackPiece piece)
        {
            var root = new GameObject("Preview");
            root.transform.SetParent(site.transform, false);
            previewParts = piece.GetComponentsInChildren<MeshFilter>().Select(source =>
            {
                var part = new GameObject(source.name);
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                var shown = part.AddComponent<MeshRenderer>();
                shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return shown;
            }).ToArray();
            return root;
        }
    }
}
