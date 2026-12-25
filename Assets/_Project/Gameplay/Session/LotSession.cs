using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Session;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Saving;
using TrackTycoon.Gameplay.Workshop;
using Unity.Netcode;
using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>Why there is no room any more, or why there never was one.</summary>
    public enum SessionEnd
    {
        /// <summary>Still running, or closed from here.</summary>
        None,
        /// <summary>The host's own room could not be opened.</summary>
        NotOpened,
        NotFound,
        Full,
        /// <summary>The host plays another version of the game or another lot.</summary>
        OtherVersion,
        Closed,
        /// <summary>The saved lot cannot be read, and neither can the one before it.</summary>
        SaveDamaged,
        /// <summary>The saved lot comes from a newer version of the game.</summary>
        SaveNewer,
    }

    /// <summary>
    /// Opens the lot as a room and lets players in and out, or joins the room of somebody else. A single player
    /// is the host of a room nobody can join, so everything else in the game knows only rooms.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LotSession : MonoBehaviour
    {
        const float SpaceBetweenPlayers = 1.2f;
        const string FullReason = "full";
        const string VersionReason = "version";

        static readonly List<LotSession> Open = new List<LotSession>();
        /// <summary>The network of a lot that has just been left; it still holds its port until the frame ends.</summary>
        static NetworkManager closing;

        [SerializeField] SessionSettings settings;
        [Tooltip("Becomes the body of everyone who comes in.")]
        [SerializeField] NetworkObject playerPrefab;
        [Tooltip("Where the first player starts; the others stand to its right.")]
        [SerializeField] Transform entrance;
        [SerializeField] BuildSite site;
        [SerializeField] RideableKart playerKart;

        readonly List<PlayerBody> players = new List<PlayerBody>();
        readonly Dictionary<ulong, NetworkManager.ConnectionApprovalResponse> judged = new Dictionary<ulong, NetworkManager.ConnectionApprovalResponse>();
        PlayerSlots slots;
        NetworkManager manager;
        Usable[] usables;
        LotKeeper keeper;
        bool ranInBackground;
        bool wasIn;

        /// <summary>Raised on every computer in the room, as soon as the body is there and its number is known.</summary>
        public event Action<PlayerBody> PlayerEntered;
        /// <summary>Raised after the lot has been saved, or could not be.</summary>
        public event Action<bool> Saved;

        public SessionSettings Settings => settings;
        public BuildSite Site => site;
        public DayManager Day { get; private set; }
        public RideableKart PlayerKart => playerKart;
        /// <summary>The way to the host; null while no room is open.</summary>
        public LotLink Link { get; private set; }
        public bool IsRunning => manager != null && manager.IsListening;
        public SessionEnd End { get; private set; }
        /// <summary>How this lot was started; null until it is.</summary>
        public SessionRequest Request { get; private set; }
        /// <summary>True for a lot that goes on where it stopped when it is opened the next time.</summary>
        public bool IsKept => keeper != null;
        public IReadOnlyList<PlayerBody> Players => players;
        public int PlayerCount => players.Count;

        /// <summary>
        /// Everything on the lot that can be used, in the order of the scene. Every player loads the same scene,
        /// so the place in this list is its number for all of them.
        /// </summary>
        public IReadOnlyList<Usable> Usables => usables ?? (usables = gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Usable>(true))
            .ToArray());

        /// <summary>The lot that this network belongs to; null when the lot has already been left.</summary>
        public static LotSession Of(NetworkManager network) => Open.Find(session => session.manager == network);

        /// <summary>The number the rules know this client by. Only the host can tell.</summary>
        public int SlotOf(ulong client) => slots.Of(client);

        /// <summary>Guests who may come in but have not arrived yet.</summary>
        internal int Expected => judged.Values.Count(response => response.Approved);

        public PlayerBody PlayerOf(ulong client) => players.Find(player => player.OwnerClientId == client);

        internal PlayerBody PlayerWithNumber(int number) => players.Find(player => player.Number == number);

        /// <summary>Where a player holds things; null while the body has not arrived here.</summary>
        internal Transform HandsOf(int number)
        {
            PlayerBody body = PlayerWithNumber(number);
            return body != null ? body.Hands : null;
        }

        void Awake()
        {
            Day = site.GetComponent<DayManager>();
            site.HandsOf = HandsOf;
            var workshop = site.GetComponent<LotWorkshop>();
            workshop.BodyOf = PlayerWithNumber;
            workshop.Tolerance = settings.ReachTolerance;
            if (settings.ScreensPrefab != null)
            {
                Instantiate(settings.ScreensPrefab, transform);
            }
        }

        IEnumerator Start()
        {
            while (closing != null)
            {
                yield return null;
            }

            Begin(SessionRequest.Take());
        }

        void OnDestroy() => Close();

        // Also when the window is closed. What happened by day is lost; the morning of that day was saved.
        void OnApplicationQuit() => SaveBeforeLeaving();

        /// <summary>
        /// Saves an evening that is about to be left. True when nothing of it gets lost, also by day, when there is
        /// nothing to save.
        /// </summary>
        public bool SaveBeforeLeaving() => !IsKept || Day.Phase != DayPhase.Evening || keeper.Save();

        /// <summary>Where a player stands; the entrance for somebody whose body is not there any more.</summary>
        internal Vector3 FeetOf(int number)
        {
            PlayerBody body = PlayerWithNumber(number);
            return body != null ? body.transform.position : entrance.position;
        }

        /// <summary>
        /// Ends the room, or leaves the one that was joined. The lot itself stays as it is. A player who has
        /// joined calls this before loading another scene.
        /// </summary>
        public void Close()
        {
            if (manager == null)
            {
                return;
            }

            keeper?.End();
            keeper = null;
            Open.Remove(this);
            manager.OnClientConnectedCallback -= Welcome;
            manager.OnClientDisconnectCallback -= Forget;
            manager.OnClientDisconnectCallback -= Lose;
            manager.Shutdown();
            closing = manager;
            Destroy(manager.gameObject);
            manager = null;
            Link = null;
            players.Clear();
            judged.Clear();
            Application.runInBackground = ranInBackground;
        }

        void Begin(SessionRequest request)
        {
            ranInBackground = Application.runInBackground;
            End = SessionEnd.None;
            wasIn = false;
            Request = request;
            if (request.Store != null && !Keep(request))
            {
                return;
            }

            manager = Instantiate(settings.NetworkPrefab);
            Open.Add(this);
            // Alone, the game may stop while another window is in front. A room has to go on for the others.
            manager.RunInBackground = request.IsShared;
            Application.runInBackground = request.IsShared || ranInBackground;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(Ticket());
            if (!SessionTransport.Prepare(manager, request) || (request.IsJoin ? !Join() : !Host()))
            {
                Debug.LogError($"The lot could not be opened or joined at {request.Address}:{request.Port}.", this);
                End = request.IsJoin ? SessionEnd.NotFound : SessionEnd.NotOpened;
                Close();
            }
        }

        /// <summary>Puts the saved lot in place, and keeps whatever it becomes from now on. False when it cannot be used.</summary>
        bool Keep(SessionRequest request)
        {
            var found = new LotKeeper(this, request.Store);
            if (!request.IsNew && !found.TryRestore(out SaveState state) && state != SaveState.None)
            {
                End = state == SaveState.Newer ? SessionEnd.SaveNewer : SessionEnd.SaveDamaged;
                return false;
            }

            keeper = found;
            keeper.Saved += isWritten => Saved?.Invoke(isWritten);
            keeper.Begin();
            return true;
        }

        /// <summary>What a guest shows at the door. Both sides have to have the same rules and the same things on the lot.</summary>
        internal string Ticket() => $"{Application.version}/{gameObject.scene.name}";

        bool Host()
        {
            slots = new PlayerSlots(settings.MaxPlayers);
            manager.ConnectionApprovalCallback = Judge;
            manager.OnClientConnectedCallback += Welcome;
            manager.OnClientDisconnectCallback += Forget;
            return manager.StartHost();
        }

        bool Join()
        {
            // The host's clock and customers are the only ones; from here on everything here follows them.
            Day.enabled = false;
            manager.OnClientDisconnectCallback += Lose;
            return manager.StartClient();
        }

        /// <summary>Runs on the host for everyone who knocks, the host included.</summary>
        void Judge(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool isSame = Encoding.UTF8.GetString(request.Payload ?? Array.Empty<byte>()) == Ticket();
            response.Approved = isSame && slots.Join(request.ClientNetworkId) != PlayerSlots.None;
            response.Reason = response.Approved ? string.Empty : isSame ? FullReason : VersionReason;
            // Bodies are handed out in Welcome, when the lot's own objects are ready for them.
            response.CreatePlayerObject = false;
            judged[request.ClientNetworkId] = response;
        }

        void Welcome(ulong client)
        {
            judged.Remove(client);
            if (Link == null)
            {
                LotLink link = Instantiate(settings.LinkPrefab);
                link.NetworkObject.Spawn(destroyWithScene: true);
            }

            Vector3 place = entrance.position + entrance.right * (slots.Of(client) * SpaceBetweenPlayers);
            Instantiate(playerPrefab, place, entrance.rotation).SpawnAsPlayerObject(client, destroyWithScene: true);
        }

        /// <summary>Runs on the host for everyone whose connection ends, also for those who were never let in.</summary>
        void Forget(ulong client)
        {
            if (judged.TryGetValue(client, out NetworkManager.ConnectionApprovalResponse response))
            {
                // Gone between knocking and coming in. The network would still let the empty connection in.
                response.Approved = false;
                response.Reason = null;
                judged.Remove(client);
            }

            slots.Leave(client);
        }

        /// <summary>Runs for a player who joined, when the connection ends or never came about.</summary>
        void Lose(ulong client)
        {
            switch (manager.DisconnectReason)
            {
                case FullReason:
                    End = SessionEnd.Full;
                    break;
                case VersionReason:
                    End = SessionEnd.OtherVersion;
                    break;
                default:
                    End = wasIn ? SessionEnd.Closed : SessionEnd.NotFound;
                    break;
            }

            Close();
        }

        internal void Enter(LotLink link) => Link = link;

        internal void Enter(PlayerBody body)
        {
            wasIn = true;
            players.Add(body);
            PlayerEntered?.Invoke(body);
        }

        internal void Leave(PlayerBody body)
        {
            bool isHere = players.Remove(body);
            if (site == null || !gameObject.scene.isLoaded)
            {
                // The whole lot is being unloaded, in any order: the pieces may be gone while the site is still there.
                return;
            }

            // Whatever is in the hands would be destroyed together with the body.
            site.LetGo(body.Hands);
            foreach (ToolHook hook in Usables.OfType<ToolHook>().Where(hook => hook != null))
            {
                hook.TakeFrom(body.Hands);
            }

            if (isHere && manager.IsServer)
            {
                site.LayDownNear(body.Number, body.transform.position);
                Day.Workshop.PutAway(body.Number);
                playerKart.RequestExit(body.Number);
            }
        }
    }
}
