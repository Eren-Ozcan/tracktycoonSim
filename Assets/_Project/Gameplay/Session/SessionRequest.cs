using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>
    /// How the next lot is to be started. Without a request the lot starts for one player, which is also what
    /// happens when its scene is played directly.
    /// </summary>
    public sealed class SessionRequest
    {
        enum Kind
        {
            Alone,
            Room,
            Join,
        }

        readonly Kind kind;

        SessionRequest(Kind kind, string address, ushort port)
        {
            this.kind = kind;
            Address = address;
            Port = port;
        }

        /// <summary>Set by whoever loads the lot scene; the lot takes it when it starts.</summary>
        public static SessionRequest Next { get; set; }

        /// <summary>Where a room listens, or where the room to join is. Null when alone.</summary>
        public string Address { get; }
        public ushort Port { get; }
        /// <summary>True when other computers take part.</summary>
        public bool IsShared => kind != Kind.Alone;
        /// <summary>True for a lot that only follows somebody else's.</summary>
        public bool IsJoin => kind == Kind.Join;

        public static SessionRequest Alone() => new SessionRequest(Kind.Alone, null, 0);

        /// <summary>Opens the lot to others. Only ever made because the player chose to open a room.</summary>
        public static SessionRequest Room(string listenAddress, ushort port) => new SessionRequest(Kind.Room, listenAddress, port);

        /// <summary>Goes to the room of somebody else.</summary>
        public static SessionRequest Join(string address, ushort port) => new SessionRequest(Kind.Join, address, port);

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
