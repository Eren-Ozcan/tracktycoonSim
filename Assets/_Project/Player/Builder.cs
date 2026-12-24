using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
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
        [SerializeField] BuildSite site;
        [SerializeField] Transform eyes;
        [SerializeField] Transform hands;
        [SerializeField] Material allowedPreview;
        [SerializeField] Material refusedPreview;

        InputActionMap map;
        InputAction use;
        InputAction rotate;
        InputAction rotateWheel;
        InputAction putDown;
        TrackPiece previewed;
        GameObject preview;
        MeshRenderer[] previewParts;

        // One local player until co-op; the site already keeps carriers apart by this number.
        public int PlayerNumber => 0;

        public BuildSite Site => site;
        public TrackPiece Carried { get; private set; }

        /// <summary>The loose or fitted piece the player looks at with empty hands.</summary>
        public TrackPiece LookedAtPiece { get; private set; }
        public KartSwitch LookedAtSwitch { get; private set; }

        /// <summary>Where the carried piece would go, and whether it may.</summary>
        public GridCell TargetCell { get; private set; }
        public int TargetTurns { get; private set; }
        public BuildRefusal TargetRefusal { get; private set; }

        void OnEnable()
        {
            map = inputActions.FindActionMap(ActionMapName, throwIfNotFound: true);
            use = map.FindAction("Use", throwIfNotFound: true);
            rotate = map.FindAction("Rotate", throwIfNotFound: true);
            rotateWheel = map.FindAction("RotateWheel", throwIfNotFound: true);
            putDown = map.FindAction("PutDown", throwIfNotFound: true);
            map.Enable();
        }

        void OnDisable() => map?.Disable();

        // After the player has moved and looked around in this frame.
        void LateUpdate()
        {
            Look();
            if (LookedAtSwitch != null)
            {
                if (use.WasPressedThisFrame())
                {
                    site.RequestToggleKarts();
                }
            }
            else if (Carried != null)
            {
                Carry();
            }
            else if (LookedAtPiece != null && use.WasPressedThisFrame())
            {
                Take(LookedAtPiece);
            }

            ShowPreview();
        }

        void Look()
        {
            Carried = site.CarriedBy(PlayerNumber);
            LookedAtPiece = null;
            LookedAtSwitch = null;
            if (!Physics.Raycast(eyes.position, eyes.forward, out RaycastHit hit, site.Settings.TakeReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            LookedAtSwitch = hit.collider.GetComponentInParent<KartSwitch>();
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
            if (rotate.WasPressedThisFrame())
            {
                TargetTurns = QuarterTurns.Normalize(TargetTurns + 1);
            }

            float wheel = rotateWheel.WasPerformedThisFrame() ? rotateWheel.ReadValue<float>() : 0f;
            if (wheel != 0f)
            {
                TargetTurns = QuarterTurns.Normalize(TargetTurns + (wheel > 0f ? 1 : -1));
            }

            Aim();
            HoldInHands();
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

            preview.SetActive(LookedAtSwitch == null);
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
