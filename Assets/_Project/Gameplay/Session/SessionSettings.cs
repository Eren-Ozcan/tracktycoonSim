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
        [Tooltip("Name of the scene with the main menu. It has to be the first one in the build list.")]
        [SerializeField] string menuScene;
        [SerializeField, Range(1, 4)] int maxPlayers = 4;
        [SerializeField] ushort port = 7777;
        [Tooltip("Metres a request may come from further away than the player can reach, because the host sees everybody a moment late.")]
        [SerializeField] float reachTolerance = 1.5f;

        [Header("Prefabs")]
        [Tooltip("Holds the network manager and its transports.")]
        [SerializeField] NetworkManager networkPrefab;
        [Tooltip("Carries requests to the host and the state of the lot back.")]
        [SerializeField] LotLink linkPrefab;
        [Tooltip("Carries the place of one kart or of the truck.")]
        [SerializeField] Mover moverPrefab;
        [Tooltip("Pause, settings and the order screen; put over every lot.")]
        [SerializeField] GameObject screensPrefab;

        public string LotScene => lotScene;
        public string MenuScene => menuScene;
        public int MaxPlayers => maxPlayers;
        public ushort Port => port;
        public float ReachTolerance => reachTolerance;
        public NetworkManager NetworkPrefab => networkPrefab;
        public LotLink LinkPrefab => linkPrefab;
        public Mover MoverPrefab => moverPrefab;
        public GameObject ScreensPrefab => screensPrefab;
    }
}
