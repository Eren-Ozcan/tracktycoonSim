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
        public static void Prepare(NetworkManager manager, SessionRequest request)
        {
            if (!request.IsShared)
            {
                manager.NetworkConfig.NetworkTransport = manager.GetComponent<SinglePlayerTransport>();
                return;
            }

            var transport = manager.GetComponent<UnityTransport>();
            transport.SetConnectionData(request.Address, request.Port, request.Address);
            manager.NetworkConfig.NetworkTransport = transport;
            UnityTransport.s_DriverConstructor = StayHere;
        }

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
                if (isGuest && NetworkEndpoint.TryParse(transport.ConnectionData.Address, transport.ConnectionData.Port, out NetworkEndpoint host) && host.IsLoopback)
                {
                    driver.Bind(NetworkEndpoint.LoopbackIpv4);
                }
            }
        }
    }
}
