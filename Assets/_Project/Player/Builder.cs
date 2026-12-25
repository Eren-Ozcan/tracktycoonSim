using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Track;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrackTycoon.Player
{
    /// <summary>
    /// The player's hands: takes the piece the player looks at, shows where a carried piece would go and
    /// fits it on a click. It only sends requests through <see cref="LotLink"/>; <see cref="BuildSite"/> decides
    /// and moves the pieces, for a player who joined a moment later.
    /// Reads the "Build" action map.
    /// </summary>
    public sealed class Builder : MonoBehaviour
    {
        const string ActionMapName = "Build";
        const float PreviewLift = 0.02f;

        [SerializeField] InputActionAsset inputActions;
        [SerializeField] Transform eyes;
        [SerializeField] Material allowedPreview;
        [SerializeField] Material refusedPreview;

        BuildSite site;
        LotSession lot;
        PlayerBody owner;
        InputActionMap map;
        InputAction use;
        InputAction rotate;
        InputAction rotateWheel;
        InputAction putDown;
        TrackPiece previewed;
        GameObject preview;
        MeshRenderer[] previewParts;
        int turnsWhenTaken;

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

        public LotLink Link => lot.Link;

        internal void Enter(LotSession session, PlayerBody self)
        {
            lot = session;
            site = session.Site;
            owner = self;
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
            bool used = CanAsk && use.WasPressedThisFrame();
            if (LookedAtUsable != null)
            {
                if (used)
                {
                    Link.Use(LookedAtUsable);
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
            LookAtHands();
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

        /// <summary>A piece gets into the hands when the host says so, which may be some frames after the click.</summary>
        void LookAtHands()
        {
            bool wereEmpty = Carried == null;
            Carried = site.CarriedBy(PlayerNumber);
            if (wereEmpty && Carried != null)
            {
                TargetTurns = turnsWhenTaken;
            }
        }

        void Take(TrackPiece piece)
        {
            // A piece taken out of the road keeps its direction; a loose one starts out facing away.
            turnsWhenTaken = site.IsFitted(piece) ? piece.Placement.Turns : QuarterTurns.Normalize(ViewTurns);
            Link.Take(piece);
            LookAtHands();
            if (Carried == null)
            {
                return;
            }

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
            if (!CanAsk || TargetTurns != before)
            {
                return;
            }

            if (use.WasPressedThisFrame())
            {
                Link.Fit(TargetCell, TargetTurns);
            }
            else if (putDown.WasPressedThisFrame())
            {
                Link.PutDown(PutDownPosition(), transform.eulerAngles.y);
            }

            LookAtHands();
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

        /// <summary>The host answers one request before the next one is sent.</summary>
        bool CanAsk => HandsAreFree && Link != null && !Link.IsWaiting;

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
