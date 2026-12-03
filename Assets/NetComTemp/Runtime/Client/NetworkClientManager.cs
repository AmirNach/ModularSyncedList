using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using UnityEngine;

using Core.Common.Utils.Extensions;
using Core.Common.Utils;
using Sirenix.OdinInspector;

namespace NetCom
{
    /// <summary>
    /// Represents a high-level client that is used to send and receive NetMessages.
    /// </summary>
    public class NetworkClientManager : ConfigurationScript<NetworkClientManager.Configuration>
    {
        //public static NetworkClientManager Instance { get; private set; }

        private static Dictionary<string, NetworkClientManager> clients = new Dictionary<string, NetworkClientManager>();
        public IPAddress LocalIPAddress { get { return ipAddress; } }
        public bool useMyIP = false;
        public static NetworkClientManager GetClient(string Name)
        {
            return clients[Name];
        }

        [HideIf("useMyIP")] public string ServerAddress;
        public bool isConfigured { get; set; } = false;
        public int ServerPort;
        public int localUDPPort;
        public bool Log;

        private NetworkClient client;
        private NetworkSubscriptionManager subscriptionManager = new NetworkSubscriptionManager();
        private NetworkExchangeManager exchangeManager = new NetworkExchangeManager();
        private IPAddress ipAddress;
        private List<Action> waitingForConnectionActions = new List<Action>();

        /// <summary>
        /// This method is invoked once when the script initializes.
        /// </summary>
        protected override void Awake()
        {
            base.Awake();
            //if (null != Instance)
            //{
            //    if (Log) Debug.Log("Multiple NetworkClientManagers found. ");
            //}
            //Instance = this;

            if (!clients.ContainsKey(name))
            {
                clients.Add(name, this);
            }
            else
            {
                if (Log) Debug.Log("It is recommended to place different clients on different GameObjects, so they can be accesses by GameObject name using NetworkClientManager.GetClient(string Name);", gameObject);
            }
            // Get the IPAddress of the computer and put it in "LocalIpAddress" .
            IPHostEntry host = Dns.GetHostEntry(Dns.GetHostName());
            ipAddress = IPAddress.Any;
            foreach (IPAddress ip in host.AddressList)
            {
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    ipAddress = ip;
            }
            // Parses the server's IP address.
            IPAddress address;
            if ((Application.isEditor))
            {
                if (useMyIP)
                    address = ipAddress;
                else
                    IPAddress.TryParse(ServerAddress, out address);
            }
            else
                IPAddress.TryParse(ServerAddress, out address);
            if (null == client && address != null)
            {
                // Creates a client instance.
                client = new NetworkClient(address, ServerPort, localUDPPort, Log);

                // Subscribes to data events.
                client.Subscribe(DataReceived);
            }

            else if (Log) Debug.Log("Did not create client on Awake - either client exists or invalid IP address. ");
            for (int i = 0; i < waitingForConnectionActions.Count; i++)
            {
                client.OnTcpConnected += waitingForConnectionActions[i];
            }
            waitingForConnectionActions.Clear();
            InvokeRepeating("EnsureConnection", 1, 0.5f);
        }

        private void EnsureConnection()
        {
            if (null != client)
                client.EnsureTcpConnection();
        }
        void OnValidate()
        {
            if (null != client)
                client.SetLog(Log);
        }

        /// <summary>
        /// This method is invoked when the script is destroyed.
        /// </summary>
        private void OnDestroy()
        {
            // Closes the client's connections.
            if (null != client)
                client.Close();
        }

        /// <summary>
        /// This callback is invoked when new data is received.
        /// </summary>
        /// <param name="data">The received data.</param>
        private void DataReceived(byte[] data)
        {
            int bytesToRead = data.Length;
            int index = 0;
            bool success = true;

            // The data byte array may contain multiple
            //
            // s.
            while (index < bytesToRead && success)
                success = ParseMessageFromByteArray(data, ref index);
        }
        /// <summary>
        /// Reads a NetMessage from a byte array. Returns true on success.
        /// </summary>
        /// <param name="data">The byte array containing the message data.</param>
        /// <param name="startIndex">The byte array is read from this index.</param>
        private bool ParseMessageFromByteArray(byte[] data, ref int startIndex)
        {

            try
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

                    // Notifies the exchange manager about the received message.
                    exchangeManager.MessageReceived(msg);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return false;
                }


                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Connects the client to a different server.
        /// </summary>
        /// <param name="serverAddress">The address of the server.</param>
        /// <param name="serverPort">The port the server uses to communicate.</param>
        public void Connect(IPAddress serverAddress, int serverPort)
        {
            if (null != client)
            {
                // Unsubscribes from the data events.
                client.Unsubscribe(DataReceived);

                // Closes the current connections.
                client.Close();
            }
            enabled = true;
            ServerAddress = serverAddress.ToString();
            // Creates a new client instance.
            client = new NetworkClient(serverAddress, serverPort, localUDPPort, Log);

            // Subscribes to data events.
            client.Subscribe(DataReceived);
        }

        /// <summary>
        /// Sends the given message to the server using TCP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        public void SendReliable(NetMessage message)
        {
            client.SendReliable(message.ToBytes());
        }

        /// <summary>
        /// Sends the given message to the server using UDP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        public void SendUnreliable(NetMessage message)
        {
            client.SendUnreliable(message.ToBytes());
        }

        /// <summary>
        /// Sends the given message to the specified end point using UDP services.
        /// </summary>
        /// <param name="message">The message to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void SendUnreliable(NetMessage message, IPEndPoint endPoint)
        {
            client.SendUnreliable(message.ToBytes(), endPoint);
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

            exchangeManager.StartExchange(requestMsg, sendMethod, responseCallback);
        }


        public IPEndPoint LocalTCPEndPoint()
        {
            return client.GetLocalTCPEndPoint();
        }
        public bool TcpClientConnected { get { return client.TcpClientConnected; } }

        #region Conneciton Events
        /// <summary>
        /// Called when the TcpClient connects to a server. 
        /// </summary>
        public event Action OnTcpConnected
        {
            add
            {
                if (client == null)
                {
                    waitingForConnectionActions.Add(value);
                    return;
                }
                client.OnTcpConnected += value;
            }
            remove { client.OnTcpConnected -= value; }
        }
        /// <summary>
        /// Called when the TcpClient disconnects from the server. 
        /// </summary>
        public event Action OnTcpDisconnected
        {
            add { client.OnTcpDisconnected += value; }
            remove { client.OnTcpDisconnected -= value; }
        }
        /// <summary>
        /// Adds a callback to be invoked when the TCP client connects to the server. 
        /// </summary>
        /// <param name="callback">The callback to be added. </param>
        #endregion

        #region config
        [System.Serializable]
        public class Configuration : IConfiguration
        {
            public string ServerAddress = NetComUtils.LocalIPAddress.ToString();
            public HashSet<string> RelatedToScenes => new HashSet<string> { "Scene Name" };
        }
        protected override void ApplyConfiguration(bool GotConfiguration)
        {
            if (GotConfiguration)
            {
                if (!isConfigured)
                {
                    this.ServerAddress = Config.ServerAddress;
                }
            }
        }
        #endregion
    }
}