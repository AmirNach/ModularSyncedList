using System;
using System.Net;

namespace NetCom
{
    /// <summary>
    /// Represents a client that is used to send and receive data.
    /// </summary>
    public class NetworkClient
    {
        private NetworkUdpClient udpClient;
        private NetworkTcpClient tcpClient;

        /// <summary>
        /// Initializes a new instance of the client and connects it to a server.
        /// </summary>
        /// <param name="serverAddress">The address of the server.</param>
        /// <param name="serverPort">The port the server uses to communicate.</param>
        public NetworkClient(IPAddress serverAddress, int serverPort,int localUDPPort, bool Log)
        {
            udpClient = new NetworkUdpClient(serverAddress, serverPort, localUDPPort, Log);
            tcpClient = new NetworkTcpClient(serverAddress, serverPort, Log);
        }
        public IPEndPoint GetLocalTCPEndPoint()
        {
            return tcpClient.GetLocalEndPoint();
        }
        public void SetLog(bool log)
        {
            tcpClient.Log = log;
            udpClient.Log = log;
        }

        /// <summary>
        /// Sends the given byte array to the server using TCP services.
        /// </summary>
        /// <param name="data">The data to send.</param>
        public void SendReliable(byte[] data)
        {
            tcpClient.Send(data);
        }

        /// <summary>
        /// Sends the given byte array to the server using UDP services.
        /// </summary>
        /// <param name="data">The data to send.</param>
        public void SendUnreliable(byte[] data)
        {
            udpClient.Send(data);
        }

        /// <summary>
        /// Sends the given byte array to the specified end point using UDP services.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void SendUnreliable(byte[] data, IPEndPoint endPoint)
        {
            udpClient.Send(data, endPoint);
        }

        /// <summary>
        /// Registers a callback that will be invoked when new data is received.
        /// </summary>
        /// <param name="callback">The callback to register.</param>
        public void Subscribe(Action<byte[]> callback)
        {
            udpClient.OnDatagramReceived += callback;
            tcpClient.OnDataReceived += callback;
        }

        /// <summary>
        /// Removes a callback that was registered.
        /// </summary>
        /// <param name="callback">The callback to remove.</param>
        public void Unsubscribe(Action<byte[]> callback)
        {
            udpClient.OnDatagramReceived -= callback;
            tcpClient.OnDataReceived -= callback;
        }

        /// <summary>
        /// Try reconnecting to server. If connected or already attempting to connect, this will do nothing. 
        /// </summary>
        public void EnsureTcpConnection()
        {
            tcpClient.TryConnectToServer();
        }

        public bool TcpClientConnected { get { return tcpClient.TcpClientConnected; } }

        /// <summary>
        /// Closes the client.
        /// </summary>
        public void Close()
        {
            udpClient.Close();
            tcpClient.Close();
        }

        #region Conneciton Events
        public event Action OnTcpConnected
        {
            add { tcpClient.OnConnect += value;  }
            remove { tcpClient.OnConnect -= value; }
        }
        public event Action OnTcpDisconnected
        {
            add { tcpClient.OnDisconnect += value; }
            remove { tcpClient.OnDisconnect -= value; }
        }
        #endregion
    }
}