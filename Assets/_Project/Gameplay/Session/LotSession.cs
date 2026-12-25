using System.Collections;
using System.Collections.Generic;
using System.Text;
using TrackTycoon.Core.Session;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Day;
using Unity.Netcode;
using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>
    /// Opens the lot as a room and lets players in and out. A single player is the host of a room nobody can
    /// join, so everything else in the game knows only rooms.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LotSession : MonoBehaviour
    {
        const float SpaceBetweenPlayers = 1.2f;

        [SerializeField] SessionSettings settings;
        [Tooltip("Becomes the body of everyone who comes in.")]
        [SerializeField] NetworkObject playerPrefab;
        [Tooltip("Where the first player starts; the others stand to its right.")]
        [SerializeField] Transform entrance;
        [SerializeField] BuildSite site;
        [SerializeField] RideableKart playerKart;

        readonly Dictionary<ulong, NetworkObject> players = new Dictionary<ulong, NetworkObject>();
        PlayerSlots slots;
        NetworkManager manager;
        bool ranInBackground;

        public BuildSite Site => site;
        public RideableKart PlayerKart => playerKart;
        public bool IsRunning => manager != null && manager.IsListening;
        public int PlayerCount => players.Count;

        /// <summary>The number the rules know this client by. Only the host can tell.</summary>
        public int SlotOf(ulong client) => slots.Of(client);

        IEnumerator Start()
        {
            // The room of a lot that has just been left closes at the end of that frame.
            while (NetworkManager.Singleton != null)
            {
                yield return null;
            }

            Open(SessionRequest.Take());
        }

        void OnDestroy() => Close();

        /// <summary>Sends everyone away and takes the network down. The lot itself stays as it is.</summary>
        public void Close()
        {
            if (manager == null)
            {
                return;
            }

            manager.OnClientConnectedCallback -= Welcome;
            manager.OnClientDisconnectCallback -= Forget;
            Destroy(manager.gameObject);
            manager = null;
            players.Clear();
            Application.runInBackground = ranInBackground;
        }

        void Open(SessionRequest request)
        {
            ranInBackground = Application.runInBackground;
            slots = new PlayerSlots(settings.MaxPlayers);
            manager = Instantiate(settings.NetworkPrefab);
            // Alone, the game may stop while another window is in front. A room has to go on for the others.
            manager.RunInBackground = request.IsRoom;
            Application.runInBackground = request.IsRoom || ranInBackground;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(Application.version);
            manager.ConnectionApprovalCallback = Judge;
            manager.OnClientConnectedCallback += Welcome;
            manager.OnClientDisconnectCallback += Forget;
            SessionTransport.Prepare(manager, request);
            if (!manager.StartHost())
            {
                Debug.LogError($"The lot could not be opened on port {request.Port}.", this);
                Close();
            }
        }

        /// <summary>Runs on the host for everyone who knocks, the host included.</summary>
        void Judge(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool sameVersion = Encoding.UTF8.GetString(request.Payload) == Application.version;
            response.Approved = sameVersion && slots.Join(request.ClientNetworkId) != PlayerSlots.None;
            response.Reason = response.Approved ? string.Empty : sameVersion ? "full" : "version";
            // Bodies are handed out in Welcome, when the lot's own objects are ready for them.
            response.CreatePlayerObject = false;
        }

        void Welcome(ulong client)
        {
            if (!manager.IsServer)
            {
                return;
            }

            Vector3 place = entrance.position + entrance.right * (slots.Of(client) * SpaceBetweenPlayers);
            NetworkObject player = Instantiate(playerPrefab, place, entrance.rotation);
            players.Add(client, player);
            player.SpawnAsPlayerObject(client, destroyWithScene: true);
        }

        void Forget(ulong client)
        {
            players.Remove(client);
            slots.Leave(client);
        }
    }
}
