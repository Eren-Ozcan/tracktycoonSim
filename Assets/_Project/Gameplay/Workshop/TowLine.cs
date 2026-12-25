using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Workshop
{
    /// <summary>The stretched rope between the hands and the kart that is pulled.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class TowLine : MonoBehaviour
    {
        const float HookHeight = 0.3f;
        const float HookAhead = 0.9f;

        [SerializeField] LotWorkshop workshop;
        [Tooltip("The end in the hands.")]
        [SerializeField] Transform coil;

        LineRenderer line;

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.positionCount = 2;
            line.enabled = false;
        }

        // After the tool has moved into the hands and the kart to where the rope pulls it.
        void LateUpdate()
        {
            int number = workshop[ToolKind.TowRope].Kart;
            Kart kart = number != ToolRecord.NoKart ? workshop.Fleet.Find(number) : null;
            line.enabled = kart != null;
            if (kart != null)
            {
                line.SetPosition(0, coil.position);
                line.SetPosition(1, kart.transform.TransformPoint(new Vector3(0f, HookHeight, HookAhead)));
            }
        }
    }
}
