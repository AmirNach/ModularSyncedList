using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace NetCom
{
    /// <summary>
    /// Represents a high-level server that is used to send and receive NetMessages.
    /// </summary>
    public class NetworkServerManager : MonoBehaviour
    {
        public int Port;
        private NetworkServer server;
        private NetworkSubscriptionManager subscriptionManager;
        private NetworkExchangeManager exchangeManager;

        /// <summary>
        /// This method is invoked once when the script initializes.
        /// </summary>
        private void Awake()
        {
            subscriptionManager = new NetworkSubscriptionManager();
            exchangeManager = new NetworkExchangeManager();

            // Creates a server instance.
            server = new NetworkServer(Port);

            // Subscribes to data events.
            server.Subscribe(DataReceived);
        }

        /// <summary>
        /// This method is invoked when the script is destroyed.
        /// </summary>
        private void OnDestroy()
        {
            // Closes the server's connections.
            server.Close();
        }

        /// <summary>
        /// This callback is invoked when new data is received.
        /// </summary>
        /// <param name="data">The received data.</param>
        private void DataReceived(byte[] data, IPEndPoint SenderEndPoint)
        {
            int bytesToRead = data.Length;
            int index = 0;
            bool success = true;

            // The data byte array may contain multiple NetMessages.
            while (index < bytesToRead && success)
                success = ParseMessageFromByteArray(data, ref index, SenderEndPoint);
        }

        /// <summary>
        /// Reads a NetMessage from a byte array. Returns true on success.
        /// </summary>
        /// <param name="data">The byte array containing the message data.</param>
        /// <param name="startIndex">The byte array is read from this index.</param>
        private bool ParseMessageFromByteArray(byte[] data, ref int startIndex, IPEndPoint SenderEndPoint)
        {
            try
            {
                // Reads the message ID from the byte array.
                uint msgID = BitConverter.ToUInt32(data, startIndex);

                // Creates an instance of the NetMessage based on the message ID.
                NetMessage msg = NetMessage.CreateInstance(msgID);
                
                // Reads the message's data from the byte array and stores it in the NetMessage instance.
                msg.ToMessage(data, ref startIndex);

                // Publishes the message to its subscribers.
                subscriptionManager.Invoke(msg);
                subscriptionManager.Invoke(msg, SenderEndPoint);

                // Notifies the exchange manager about the received message.
                exchangeManager.MessageReceived(msg);

                return true;
            }
            catch 
            {
                return false;
            }
        }

        /// <summary>
        /// Sends the given message to the specified end point using TCP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void SendReliable(NetMessage message, IPEndPoint endPoint)
        {
            server.SendReliable(message.ToBytes(), endPoint);
        }
       
        /// <summary>
        /// Sends the given message to the specified IP address using TCP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        /// <param name="address">The remote address to send to.</param>
        public void SendReliable(NetMessage message, IPAddress address)
        {
            server.SendReliable(message.ToBytes(), address);
        }
        /// <summary>
        /// Sends the given message to the specified IP address using TCP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        /// <param name="address">The remote address to send to.</param>
        public void SendReliable(NetMessage message, string address)
        {
            server.SendReliable(message.ToBytes(), IPAddress.Parse(address));
        }
        /// <summary>
        /// Sends the given message to all connected clients using TCP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        public void SendReliableToAll(NetMessage message)
        {
            server.SendReliableToAll(message.ToBytes());
        } 
        /// <summary>
        /// Sends the given message to all connected clients using TCP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        public void SendReliableToAllButClients(NetMessage message,List<string> clientsNotToSendTo)
        {
            server.SendReliableToAllButClients(message.ToBytes(),clientsNotToSendTo);
        }

        /// <summary>
        /// Sends the given message to the specified end point using UDP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void SendUnreliable(NetMessage message, IPEndPoint endPoint)
        {
            server.SendUnreliable(message.ToBytes(), endPoint);
        }

        /// <summary>
        /// Adds a callback that will be invoked when a message of type T is received.
        /// </summary>
        /// <typeparam name="T">The type of NetMessage to subscribe to.</typeparam>
        /// <param name="callback">The callback to add.</param>
        public void Subscribe<T>(Action<T> callback) where T : NetMessage
        {
            subscriptionManager.Subscribe<T>(callback);
        }

        /// <summary>
        /// Removes a callback that was added.
        /// </summary>
        /// <typeparam name="T">The type of NetMessage to unsubscribe to.</typeparam>
        /// <param name="callback">The callback to remove.</param>
        public void Unsubscribe<T>(Action<T> callback) where T : NetMessage
        {
            subscriptionManager.Unsubscribe<T>(callback);
        }

        /// <summary>
        /// Adds a callback that will be invoked when a message of type T is received.
        /// </summary>
        /// <typeparam name="T">The type of NetMessage to subscribe to.</typeparam>
        /// <param name="callback">The callback to add.</param>
        public void Subscribe<T>(Action<T, IPEndPoint> callback) where T : NetMessage
        {
            subscriptionManager.Subscribe<T>(callback);
        }

        /// <summary>
        /// Removes a callback that was added.
        /// </summary>
        /// <typeparam name="T">The type of NetMessage to unsubscribe to.</typeparam>
        /// <param name="callback">The callback to remove.</param>
        public void Unsubscribe<T>(Action<T, IPEndPoint> callback) where T : NetMessage
        {
            subscriptionManager.Unsubscribe<T>(callback);
        }

        /// <summary>
        /// Starts a request/response exchange of messages. Returns an IEnumerator representing
        /// the request, which will contain the response once it is received.
        /// <para>
        /// This exchange will block the yielding coroutine until a response is received.
        /// </para>
        /// </summary>
        /// <typeparam name="TResponse">The type of the expected response message.</typeparam>
        /// <param name="requestMsg">The message to send.</param>
        /// <param name="sendMethod">The method to use in order to send the message.</param>
        public NetworkExchange<TResponse> StartExchange<TResponse>(ExchangedNetMessage requestMsg, Action<NetMessage> sendMethod) where TResponse : ExchangedNetMessage
        {
            return StartExchange<TResponse>(requestMsg, sendMethod, 0f);
        }

        /// <summary>
        /// Starts a request/response exchange of messages. Returns an IEnumerator representing
        /// the request, which will contain the response once it is received.
        /// <para>
        /// If no response is received, the exchange will return after timeout seconds.
        /// </para>
        /// </summary>
        /// <typeparam name="TResponse">The type of the expected response message.</typeparam>
        /// <param name="requestMsg">The message to send.</param>
        /// <param name="sendMethod">The method to use in order to send the message.</param>
        /// <param name="timeout">
        /// If no response is received, the exchange will return after this amount of seconds.
        /// Passing 0 or less will disable timeout for the request.
        /// </param>
        public NetworkExchange<TResponse> StartExchange<TResponse>(ExchangedNetMessage requestMsg, Action<NetMessage> sendMethod, float timeout) where TResponse : ExchangedNetMessage
        {
            // Generates a random exchange ID.
            int id = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            requestMsg.ExchangeID = id;

            return exchangeManager.StartExchange<TResponse>(requestMsg, sendMethod, timeout);
        }

        /// <summary>
        /// Starts a request/response exchange of messages. Invokes the provided callback when
        /// a response is received.
        /// </summary>
        /// <typeparam name="TResponse"></typeparam>
        /// <param name="requestMsg">The message to send.</param>
        /// <param name="sendMethod">The method to use in order to send the message.</param>
        /// <param name="responseCallback">The method that will be invoked when a response is received.</param>
        public void StartExchange<TResponse>(ExchangedNetMessage requestMsg, Action<NetMessage> sendMethod, Action<TResponse> responseCallback) where TResponse : ExchangedNetMessage
        {
            // Generates a random exchange ID.
            int id = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            requestMsg.ExchangeID = id;

            exchangeManager.StartExchange<TResponse>(requestMsg, sendMethod, responseCallback);
        }
        public List<TcpClient> ConnectedTcpClients
        {
            get
            {
                return server.ConnectedTcpClients;
            }
        }
        public event Action<IPEndPoint> OnClientConnect
        {
            add { server.OnClientConnect += value; }
            remove { server.OnClientConnect -= value; }
        }

        public event Action<IPEndPoint> OnClientDisconnect
        {
            add { server.OnClientDisconnect += value; }
            remove { server.OnClientDisconnect -= value; }
        }

        public event Action<IPEndPoint> OnClientDisconnectNew
        {
            add { server.OnClientDisconnectNew += value; }
            remove { server.OnClientDisconnectNew -= value; }
        }
    }
}