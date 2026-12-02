using System;
using System.Collections.Generic;

namespace ModularSyncedList.Tests
{
    // A fake network inside one process (concept.md section 7, "Transport"): one server, several clients.
    // Connecting, disconnecting and sending only join one queue. DeliverAll delivers them in order.
    //
    //   LoopbackTransport loopback = new LoopbackTransport();
    //   LoopbackClientTransport client = loopback.AddClient();
    //   client.Connect();
    //   loopback.DeliverAll();    // both sides get Connected
    //
    // A message sent on a connection that isn't open is lost.
    public class LoopbackTransport
    {
        private readonly List<LoopbackDelivery> queue = new List<LoopbackDelivery>();
        private readonly LoopbackServerTransport server;
        private int nextConnectionId = 1;
        private bool isDelivering;

        public IServerTransport Server
        {
            get { return server; }
        }

        // How many messages wait in the queue. Connects and disconnects aren't counted.
        public int QueuedMessageCount
        {
            get { return queuedMessages().Count; }
        }

        public LoopbackTransport()
        {
            server = new LoopbackServerTransport(this);
        }

        public LoopbackClientTransport AddClient()
        {
            return new LoopbackClientTransport(this);
        }

        // Delivers everything queued, including what is queued while delivering.
        public void DeliverAll()
        {
            if (isDelivering)
            {
                throw new InvalidOperationException("DeliverAll was called while already delivering.");
            }

            isDelivering = true;
            try
            {
                while (queue.Count > 0)
                {
                    LoopbackDelivery delivery = queue[0];
                    queue.RemoveAt(0);
                    delivery.Deliver();
                }
            }
            finally
            {
                isDelivering = false;
            }
        }

        // Loses one waiting message on purpose. Index 0 is the next message to arrive.
        public void DropMessage(int index)
        {
            List<LoopbackDelivery> messages = queuedMessages();
            if (index < 0 || index >= messages.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            queue.Remove(messages[index]);
        }

        internal LoopbackConnection QueueConnect(LoopbackClientTransport client)
        {
            LoopbackConnection connection = new LoopbackConnection(nextConnectionId, client);
            nextConnectionId++;
            queue.Add(new LoopbackDelivery(false, () =>
            {
                connection.IsOpen = true;
                server.Open(connection);
                client.RaiseConnected();
            }));
            return connection;
        }

        internal void QueueDisconnect(LoopbackConnection connection)
        {
            queue.Add(new LoopbackDelivery(false, () =>
            {
                connection.IsOpen = false;
                server.Close(connection);
                connection.Client.RaiseDisconnected();
            }));
        }

        internal void QueueToServer(LoopbackConnection connection, byte[] data)
        {
            byte[] copy = copyOf(data);
            if (connection == null || !connection.IsOpen)
            {
                return;
            }
            queue.Add(new LoopbackDelivery(true, () => server.RaiseDataReceived(connection.Id, copy)));
        }

        internal void QueueToClient(LoopbackConnection connection, byte[] data)
        {
            byte[] copy = copyOf(data);
            if (connection == null)
            {
                return;
            }
            queue.Add(new LoopbackDelivery(true, () =>
            {
                // The connection may have closed while the message was waiting.
                if (connection.IsOpen)
                {
                    connection.Client.RaiseDataReceived(copy);
                }
            }));
        }

        private List<LoopbackDelivery> queuedMessages()
        {
            return queue.FindAll(delivery => delivery.IsMessage);
        }

        // The receiver gets its own copy.
        private static byte[] copyOf(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            return (byte[])data.Clone();
        }
    }

    // One thing waiting in the queue: a message, a connect or a disconnect.
    internal class LoopbackDelivery
    {
        public readonly bool IsMessage;
        public readonly Action Deliver;

        public LoopbackDelivery(bool isMessage, Action deliver)
        {
            IsMessage = isMessage;
            Deliver = deliver;
        }
    }

    internal class LoopbackConnection
    {
        public readonly int Id;
        public readonly LoopbackClientTransport Client;
        public bool IsOpen;

        public LoopbackConnection(int id, LoopbackClientTransport client)
        {
            Id = id;
            Client = client;
        }
    }
}
