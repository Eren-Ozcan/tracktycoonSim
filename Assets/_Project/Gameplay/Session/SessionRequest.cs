using TrackTycoon.Gameplay.Saving;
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

        /// <summary>Where the lot is kept; null for one that is not kept, like a scene that is played directly.</summary>
        internal SaveStore Store { get; private set; }
        /// <summary>True for a new lot that takes the place of the saved one.</summary>
        internal bool IsNew { get; private set; }
        /// <summary>True when the player goes back to the menu afterwards.</summary>
        public bool ComesFromMenu { get; private set; }

        /// <summary>For the main menu: a lot of one's own is kept and goes on where it stopped.</summary>
        /// <param name="isNew">Leaves the saved lot aside. It is replaced when the new one is saved.</param>
        public SessionRequest FromMenu(bool isNew = false)
        {
            ComesFromMenu = true;
            IsNew = isNew;
            Store = IsJoin ? null : SaveStore.OfThisPlayer();
            return this;
        }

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
