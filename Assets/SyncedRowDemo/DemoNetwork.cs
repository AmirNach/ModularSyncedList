using System;
using System.Collections.Generic;

namespace ModularSyncedList.Demo
{
    // Demo only: a fake network, because NetCom isn't connected yet and the loopback transport
    // is in the Edit Mode test assembly, which a scene can't use.
    internal class DemoNetwork : IServerTransport
    {
        private readonly Dictionary<int, DemoClientTransport> clients = new Dictionary<int, DemoClientTransport>();
        private readonly Queue<Action> waiting = new Queue<Action>();
        private int nextConnectionId = 1;

        public event Action<int> Connected;
        public event Action<int> Disconnected { add { } remove { } }
        public event Action<int, byte[]> DataReceived;

        public void Connect(DemoClientTransport client)
        {
            int connectionId = nextConnectionId;
            nextConnectionId++;
            waiting.Enqueue(() =>
            {
                clients.Add(connectionId, client);
                client.Open(data => waiting.Enqueue(() => DataReceived?.Invoke(connectionId, data)));
                Connected?.Invoke(connectionId);
            });
        }

        public void Send(int connectionId, byte[] data)
        {
            byte[] copy = (byte[])data.Clone();
            waiting.Enqueue(() => clients[connectionId].Receive(copy));
        }

        public void DeliverAll()
        {
            while (waiting.Count > 0)
            {
                waiting.Dequeue()();
            }
        }
    }

    internal class DemoClientTransport : IClientTransport
    {
        private Action<byte[]> sendToServer;

        public event Action Connected;
        public event Action Disconnected { add { } remove { } }
        public event Action<byte[]> DataReceived;

        public void Send(byte[] data)
        {
            sendToServer((byte[])data.Clone());
        }

        internal void Open(Action<byte[]> send)
        {
            sendToServer = send;
            Connected?.Invoke();
        }

        internal void Receive(byte[] data)
        {
            DataReceived?.Invoke(data);
        }
    }
}
