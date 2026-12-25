using System;

namespace TrackTycoon.Core.Session
{
    /// <summary>
    /// Who sits on which of the room's few places. The rules know players only by these small numbers, so a
    /// number that somebody left is given out again.
    /// </summary>
    public sealed class PlayerSlots
    {
        public const int None = -1;

        readonly ulong?[] clients;

        public PlayerSlots(int count)
        {
            clients = new ulong?[count];
        }

        public bool IsFull => Array.TrueForAll(clients, client => client.HasValue);

        /// <summary>The client's number, or <see cref="None"/>.</summary>
        public int Of(ulong client) => Array.IndexOf(clients, client);

        /// <summary>Gives the lowest free number; a client who already has one keeps it. None when the room is full.</summary>
        public int Join(ulong client)
        {
            int slot = Of(client);
            if (slot != None)
            {
                return slot;
            }

            slot = Array.IndexOf(clients, null);
            if (slot != None)
            {
                clients[slot] = client;
            }

            return slot;
        }

        /// <summary>Frees the client's number and returns which one it was.</summary>
        public int Leave(ulong client)
        {
            int slot = Of(client);
            if (slot != None)
            {
                clients[slot] = null;
            }

            return slot;
        }
    }
}
