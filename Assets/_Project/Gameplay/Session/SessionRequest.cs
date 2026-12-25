using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>
    /// How the next lot is to be started. Without a request the lot starts for one player, which is also what
    /// happens when its scene is played directly.
    /// </summary>
    public sealed class SessionRequest
    {
        SessionRequest(string listenAddress, ushort port)
        {
            ListenAddress = listenAddress;
            Port = port;
        }

        /// <summary>Set by whoever loads the lot scene; the lot takes it when it starts.</summary>
        public static SessionRequest Next { get; set; }

        /// <summary>Null when nobody can join.</summary>
        public string ListenAddress { get; }
        public ushort Port { get; }
        public bool IsRoom => ListenAddress != null;

        public static SessionRequest Alone() => new SessionRequest(null, 0);

        /// <summary>Opens the lot to others. Only ever made because the player chose to open a room.</summary>
        public static SessionRequest Room(string listenAddress, ushort port) => new SessionRequest(listenAddress, port);

        internal static SessionRequest Take()
        {
            SessionRequest request = Next ?? Alone();
            Next = null;
            return request;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Next = null;
    }
}
