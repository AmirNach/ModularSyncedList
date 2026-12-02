using System;
using System.Collections.Generic;

namespace ModularSyncedList.Tests
{
    // The server's side of the fake network.
    internal class LoopbackServerTransport : IServerTransport
    {
        private readonly LoopbackTransport loopback;

        // Connection id → its open connection.
        private readonly Dictionary<int, LoopbackConnection> openConnections = new Dictionary<int, LoopbackConnection>();

        public event Action<int> Connected;
        public event Action<int> Disconnected;
        public event Action<int, byte[]> DataReceived;

        public LoopbackServerTransport(LoopbackTransport loopback)
        {
            this.loopback = loopback;
        }

        public void Send(int connectionId, byte[] data)
        {
            LoopbackConnection connection;
            openConnections.TryGetValue(connectionId, out connection);
            loopback.QueueToClient(connection, data);
        }

        internal void Open(LoopbackConnection connection)
        {
            openConnections.Add(connection.Id, connection);
            Connected?.Invoke(connection.Id);
        }

        internal void Close(LoopbackConnection connection)
        {
            openConnections.Remove(connection.Id);
            Disconnected?.Invoke(connection.Id);
        }

        internal void RaiseDataReceived(int connectionId, byte[] data)
        {
            DataReceived?.Invoke(connectionId, data);
        }
    }
}
