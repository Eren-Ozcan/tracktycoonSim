using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Netcode.Transports.UTP;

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
            if (!request.IsRoom)
            {
                manager.NetworkConfig.NetworkTransport = manager.GetComponent<SinglePlayerTransport>();
                return;
            }

            var transport = manager.GetComponent<UnityTransport>();
            transport.SetConnectionData(request.ListenAddress, request.Port, request.ListenAddress);
            manager.NetworkConfig.NetworkTransport = transport;
        }
    }
}
