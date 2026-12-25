using TrackTycoon.Core.Building;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Session;
using UnityEngine;

namespace TrackTycoon.Gameplay.Workshop
{
    /// <summary>The place of one tool on the rack. Using it takes the tool, or hangs the one in the hands back.</summary>
    public sealed class ToolHook : Usable
    {
        [SerializeField] LotWorkshop workshop;
        [SerializeField] ToolKind kind;
        [Tooltip("What is seen of the tool. It moves into the hands of whoever takes it.")]
        [SerializeField] Transform tool;

        Vector3 restPosition;
        Quaternion restRotation;
        Transform hands;

        public LotWorkshop Workshop => workshop;
        public ToolKind Kind => kind;
        /// <summary>Where the tool is now.</summary>
        public Transform Tool => tool;
        // Whoever clicked on a free tool does not want to hang something back.
        public override int Look => workshop[kind].Holder;

        void Awake()
        {
            restPosition = tool.localPosition;
            restRotation = tool.localRotation;
        }

        public override BuildRefusal Use(int player) => workshop.HeldBy(player) == kind
            ? workshop.RequestHangBack(player)
            : workshop.RequestTake(player, kind);

        void LateUpdate()
        {
            PlayerBody holder = workshop[kind].Holder != ToolRecord.Nobody ? workshop.BodyOf(workshop[kind].Holder) : null;
            Transform wanted = holder != null ? holder.Hands : null;
            if (wanted != hands)
            {
                Give(wanted);
            }
        }

        /// <summary>Takes the tool out of hands that are about to vanish.</summary>
        internal void TakeFrom(Transform vanishing)
        {
            if (hands == vanishing)
            {
                Give(null);
            }
        }

        void Give(Transform newHands)
        {
            hands = newHands;
            tool.SetParent(hands != null ? hands : transform, false);
            tool.SetLocalPositionAndRotation(hands != null ? Vector3.zero : restPosition, hands != null ? Quaternion.identity : restRotation);
        }
    }
}
