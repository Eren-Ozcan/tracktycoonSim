using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>
    /// The only place that knows how messages travel. A Steam transport is added to the network prefab and
    /// chosen here; nothing else changes.
    /// </summary>
    static class SessionTransport
    {
        /// <summary>Set by tests: a room that would be heard outside this computer is refused.</summary>
        internal static bool OnlyThisComputer { get; set; }

        /// <summary>False when the request must not be carried out; then nothing listens.</summary>
        public static bool Prepare(NetworkManager manager, SessionRequest request)
        {
            if (!request.IsShared)
            {
                manager.NetworkConfig.NetworkTransport = manager.GetComponent<SinglePlayerTransport>();
                return true;
            }

            if (OnlyThisComputer && !IsThisComputer(request.Address, request.Port))
            {
                return false;
            }

            var transport = manager.GetComponent<UnityTransport>();
            transport.SetConnectionData(request.Address, request.Port, request.Address);
            manager.NetworkConfig.NetworkTransport = transport;
            UnityTransport.s_DriverConstructor = StayHere;
            return true;
        }

        static bool IsThisComputer(string address, ushort port) => NetworkEndpoint.TryParse(address, port, out NetworkEndpoint end) && end.IsLoopback;

        static readonly INetworkStreamDriverConstructor StayHere = new LocalDriver();

        /// <summary>
        /// A guest whose host is on the same computer listens on that computer only. Left alone, the transport
        /// would open the guest's socket to the whole network, and Windows would ask about the firewall.
        /// </summary>
        sealed class LocalDriver : INetworkStreamDriverConstructor
        {
            public void CreateDriver(UnityTransport transport, out NetworkDriver driver, out NetworkPipeline unreliableFragmentedPipeline,
                out NetworkPipeline unreliableSequencedFragmentedPipeline, out NetworkPipeline reliableSequencedPipeline)
            {
                transport.CreateDriver(transport, out driver, out unreliableFragmentedPipeline, out unreliableSequencedFragmentedPipeline, out reliableSequencedPipeline);
                bool isGuest = !transport.GetComponent<NetworkManager>().IsServer;
                if (isGuest && IsThisComputer(transport.ConnectionData.Address, transport.ConnectionData.Port))
                {
                    driver.Bind(NetworkEndpoint.LoopbackIpv4);
                }
            }
        }
    }
}
