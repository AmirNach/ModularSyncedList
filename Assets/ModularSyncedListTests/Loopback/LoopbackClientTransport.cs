using System;

namespace ModularSyncedList.Tests
{
    // One client's side of the fake network. Connect and Disconnect are for the test to call.
    public class LoopbackClientTransport : IClientTransport
    {
        private readonly LoopbackTransport loopback;
        private LoopbackConnection connection;    // null when not connected or connecting

        public event Action Connected;
        public event Action Disconnected;
        public event Action<byte[]> DataReceived;

        internal LoopbackClientTransport(LoopbackTransport loopback)
        {
            this.loopback = loopback;
        }

        // Every call makes a new connection, with a new connection id.
        public void Connect()
        {
            if (connection != null)
            {
                throw new InvalidOperationException("The client is already connected or connecting.");
            }
            connection = loopback.QueueConnect(this);
        }

        // Messages already sent still arrive; later ones are lost.
        public void Disconnect()
        {
            if (connection == null)
            {
                throw new InvalidOperationException("The client isn't connected.");
            }
            loopback.QueueDisconnect(connection);
            connection = null;
        }

        public void Send(byte[] data)
        {
            loopback.QueueToServer(connection, data);
        }

        internal void RaiseConnected()
        {
            Connected?.Invoke();
        }

        internal void RaiseDisconnected()
        {
            Disconnected?.Invoke();
        }

        internal void RaiseDataReceived(byte[] data)
        {
            DataReceived?.Invoke(data);
        }
    }
}
