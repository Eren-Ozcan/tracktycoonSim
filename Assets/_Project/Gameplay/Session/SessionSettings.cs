using Unity.Netcode;
using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>What a room needs to start, whether one player is in it or four.</summary>
    [CreateAssetMenu(menuName = "Track Tycoon/Session Settings")]
    public sealed class SessionSettings : ScriptableObject
    {
        [Tooltip("Name of the scene that is played. It has to be in the build list.")]
        [SerializeField] string lotScene;
        [SerializeField, Range(1, 4)] int maxPlayers = 4;
        [SerializeField] ushort port = 7777;
        [Tooltip("Holds the network manager and its transports.")]
        [SerializeField] NetworkManager networkPrefab;

        public string LotScene => lotScene;
        public int MaxPlayers => maxPlayers;
        public ushort Port => port;
        public NetworkManager NetworkPrefab => networkPrefab;
    }
}
