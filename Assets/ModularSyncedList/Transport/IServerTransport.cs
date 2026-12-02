using System;

namespace ModularSyncedList
{
    // The server's side of the network (concept.md section 7, "Transport").
    // It only carries bytes and never reads them.
    // Every connection gets a new id, never reused. Messages of one connection arrive in order.
    // Events are raised on Unity's main thread.
    public interface IServerTransport
    {
        // After Send, the caller doesn't touch the array again.
        void Send(int connectionId, byte[] data);

        event Action<int> Connected;              // connection id
        event Action<int> Disconnected;           // connection id
        event Action<int, byte[]> DataReceived;   // connection id, data
    }
}
