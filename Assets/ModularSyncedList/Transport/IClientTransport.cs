using System;

namespace ModularSyncedList
{
    // The client's side of the network (concept.md section 7, "Transport").
    // A client talks only to the server, so nothing here takes a connection id.
    public interface IClientTransport
    {
        // Always to the server. After Send, the caller doesn't touch the array again.
        void Send(byte[] data);

        event Action Connected;
        event Action Disconnected;
        event Action<byte[]> DataReceived;
    }
}
