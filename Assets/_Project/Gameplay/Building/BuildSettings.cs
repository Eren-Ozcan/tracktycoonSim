using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    /// <summary>All tunable numbers of building by hand. Metres.</summary>
    [CreateAssetMenu(menuName = "Track Tycoon/Build Settings")]
    public sealed class BuildSettings : ScriptableObject
    {
        [Tooltip("Size of a piece while it is loose or carried, compared with the road it becomes.")]
        [SerializeField, Range(0.05f, 1f)] float kitScale;
        [Tooltip("How far away a player can take a piece or use the switch.")]
        [SerializeField] float takeReach;
        [Tooltip("How far away a player can fit a piece.")]
        [SerializeField] float fitReach;
        [Tooltip("How far in front of the player a piece is put down.")]
        [SerializeField] float putDownDistance;

        public float KitScale => kitScale;
        public float TakeReach => takeReach;
        public float FitReach => fitReach;
        public float PutDownDistance => putDownDistance;
    }
}
