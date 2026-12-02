using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ModularSyncedList.Tests
{
    // Tests for the transport topic (concept.md section 7, "Transport"), on the loopback transport.
    public class LoopbackTransportTests
    {
        // A fake network that writes down everything that arrives, e.g. "server: 7 from 1".
        private class Network
        {
            public readonly LoopbackTransport Loopback = new LoopbackTransport();
            public readonly List<string> Log = new List<string>();

            public Network()
            {
                Loopback.Server.Connected += id => Log.Add("server: connected " + id);
                Loopback.Server.Disconnected += id => Log.Add("server: disconnected " + id);
                Loopback.Server.DataReceived += (id, data) => Log.Add("server: " + data[0] + " from " + id);
            }

            public LoopbackClientTransport AddClient(string name)
            {
                LoopbackClientTransport client = Loopback.AddClient();
                client.Connected += () => Log.Add(name + ": connected");
                client.Disconnected += () => Log.Add(name + ": disconnected");
                client.DataReceived += data => Log.Add(name + ": " + data[0]);
                return client;
            }

            // A connected client, with the log empty again.
            public LoopbackClientTransport AddConnectedClient(string name)
            {
                LoopbackClientTransport client = AddClient(name);
                client.Connect();
                Loopback.DeliverAll();
                Log.Clear();
                return client;
            }

            public void AssertDelivers(params string[] expected)
            {
                Log.Clear();
                Loopback.DeliverAll();
                CollectionAssert.AreEqual(expected, Log);
            }
        }

        private static byte[] message(byte value)
        {
            return new[] { value };
        }

        [Test]
        public void Connect_BothSidesAreTold()
        {
            Network network = new Network();
            network.AddClient("A").Connect();

            network.AssertDelivers("server: connected 1", "A: connected");
        }

        [Test]
        public void Send_NothingArrivesBeforeDeliverAll()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddConnectedClient("A");

            client.Send(message(1));

            CollectionAssert.IsEmpty(network.Log);
            Assert.AreEqual(1, network.Loopback.QueuedMessageCount);
        }

        [Test]
        public void Messages_ArriveInOrder_BothWays()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddConnectedClient("A");

            client.Send(message(1));
            network.Loopback.Server.Send(1, message(2));
            client.Send(message(3));

            network.AssertDelivers("server: 1 from 1", "A: 2", "server: 3 from 1");
        }

        [Test]
        public void ServerSend_ReachesOnlyThatClient()
        {
            Network network = new Network();
            network.AddConnectedClient("A");
            network.AddConnectedClient("B");

            network.Loopback.Server.Send(2, message(5));

            network.AssertDelivers("B: 5");
        }

        [Test]
        public void Reply_SentWhileDelivering_ArrivesInTheSameDeliverAll()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddConnectedClient("A");
            network.Loopback.Server.DataReceived += (id, data) => network.Loopback.Server.Send(id, message(9));

            client.Send(message(1));

            network.AssertDelivers("server: 1 from 1", "A: 9");
        }

        [Test]
        public void Send_ReceiverGetsItsOwnCopy()
        {
            Network network = new Network();
            LoopbackClientTransport clientA = network.AddConnectedClient("A");
            LoopbackClientTransport clientB = network.AddConnectedClient("B");
            byte[] receivedByA = null;
            byte[] receivedByB = null;
            clientA.DataReceived += data => receivedByA = data;
            clientB.DataReceived += data => receivedByB = data;
            byte[] sent = message(1);

            network.Loopback.Server.Send(1, sent);
            network.Loopback.Server.Send(2, sent);
            sent[0] = 99;
            network.Loopback.DeliverAll();

            Assert.AreEqual(1, receivedByA[0]);
            Assert.AreEqual(1, receivedByB[0]);
            Assert.AreNotSame(receivedByA, receivedByB);
        }

        [Test]
        public void Disconnect_EarlierMessagesArrive_LaterOnesAreLost()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddConnectedClient("A");

            client.Send(message(1));
            client.Disconnect();
            client.Send(message(2));
            network.Loopback.Server.Send(1, message(3));

            network.AssertDelivers("server: 1 from 1", "server: disconnected 1", "A: disconnected");
            network.Loopback.Server.Send(1, message(4));
            network.AssertDelivers();
        }

        [Test]
        public void Reconnect_GetsANewConnectionId_AndTheOldOneIsDead()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddConnectedClient("A");

            client.Disconnect();
            client.Connect();
            network.AssertDelivers(
                "server: disconnected 1", "A: disconnected", "server: connected 2", "A: connected");

            network.Loopback.Server.Send(1, message(1));
            network.Loopback.Server.Send(2, message(2));
            client.Send(message(3));
            network.AssertDelivers("A: 2", "server: 3 from 2");
        }

        [Test]
        public void Reconnect_MessageForTheOldConnection_DoesNotReachTheNewOne()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddConnectedClient("A");

            client.Disconnect();
            client.Connect();
            network.Loopback.Server.Send(1, message(1));

            network.AssertDelivers(
                "server: disconnected 1", "A: disconnected", "server: connected 2", "A: connected");
        }

        [Test]
        public void Send_BeforeConnected_IsLost()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddClient("A");

            client.Send(message(1));
            client.Connect();
            client.Send(message(2));
            network.Loopback.Server.Send(1, message(3));

            network.AssertDelivers("server: connected 1", "A: connected");
        }

        [Test]
        public void DropMessage_LosesOnlyTheChosenOne()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddConnectedClient("A");

            client.Send(message(1));
            client.Send(message(2));
            client.Send(message(3));
            network.Loopback.DropMessage(1);

            network.AssertDelivers("server: 1 from 1", "server: 3 from 1");
        }

        [Test]
        public void WrongUse_Throws()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddClient("A");

            Assert.Throws<InvalidOperationException>(() => client.Disconnect());
            client.Connect();
            Assert.Throws<InvalidOperationException>(() => client.Connect());
            Assert.Throws<ArgumentNullException>(() => client.Send(null));
            Assert.Throws<ArgumentNullException>(() => network.Loopback.Server.Send(1, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => network.Loopback.DropMessage(0));
        }

        [Test]
        public void DeliverAll_InsideADelivery_Throws()
        {
            Network network = new Network();
            LoopbackClientTransport client = network.AddClient("A");
            client.Connected += () => network.Loopback.DeliverAll();
            client.Connect();

            Assert.Throws<InvalidOperationException>(() => network.Loopback.DeliverAll());
        }
    }
}
