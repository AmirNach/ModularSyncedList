using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace NetCom
{
    /// <summary>
    /// Represents a server that is used to send and receive data.
    /// </summary>
    public class NetworkServer
    {
        private NetworkUdpServer udpServer;
        private NetworkTcpServer tcpServer;

    

        /// <summary>
        /// Initializes a new instance of the server and sets the listening port.
        /// </summary>
        /// <param name="port">The listening port of the server.</param>
        public NetworkServer(int port)
        {
            udpServer = new NetworkUdpServer(port);
            tcpServer = new NetworkTcpServer(port);
        }

        /// <summary>
        /// Sends the given byte array to the specified end point using TCP services.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void SendReliable(byte[] data, IPEndPoint endPoint)
        {
            tcpServer.Send(data, endPoint);
        }

        /// <summary>
        /// Sends the given byte array to all connected clients from given IPAddress using TCP services.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="address">The remote host to send to.</param>
        public void SendReliable(byte[] data, IPAddress address)
        {
            tcpServer.Send(data, address);
        }

        /// <summary>
        /// Sends the given byte array to all connected clients using TCP services.
        /// </summary>
        /// <param name="data">The data to send.</param>
        public void SendReliableToAll(byte[] data)
        {
            tcpServer.SendToAllClients(data);
        }
        /// <summary>
        /// Sends the given byte array to all connected clients using TCP services.
        /// </summary>
        /// <param name="data">The data to send.</param>
        public void SendReliableToAllButClients(byte[] data, List<string> clientsNotToSendTo)
        {
            tcpServer.SendToAllClientsButClients(data, clientsNotToSendTo);
        }
        /// <summary>
        /// Sends the given byte array to the specified end point using UDP services.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void SendUnreliable(byte[] data, IPEndPoint endPoint)
        {
            udpServer.Send(data, endPoint);
        } 

        /// <summary>
        /// Registers a callback that will be invoked when new data is received.
        /// </summary>
        /// <param name="callback">The callback to register.</param>
        public void Subscribe(Action<byte[], IPEndPoint> callback)
        {
            udpServer.OnDatagramReceived += callback;
            tcpServer.OnDataReceived += callback;
        }

        /// <summary>
        /// Removes a callback that was registered.
        /// </summary>
        /// <param name="callback">The callback to remove.</param>
        public void Unsubscribe(Action<byte[], IPEndPoint> callback)
        {
            udpServer.OnDatagramReceived -= callback;
            tcpServer.OnDataReceived -= callback;
        }

        /// <summary>
        /// Closes the server.
        /// </summary>
        public void Close()
        {
            udpServer.Close();
            tcpServer.Close();
        }

        public List<TcpClient> ConnectedTcpClients
        {
            get
            {
                return tcpServer.connectedClients;
            }
        }
        public event Action<IPEndPoint> OnClientConnect
        {
            add { tcpServer.OnClientConnect += value; }
            remove { tcpServer.OnClientConnect -= value; }
        }

        public event Action<IPEndPoint> OnClientDisconnect
        {
            add { tcpServer.OnClientDisconnectLocalEP += value; }
            remove { tcpServer.OnClientDisconnectLocalEP -= value; }
        }
        public event Action<IPEndPoint> OnClientDisconnectNew
        {
            add { tcpServer.OnClientDisconnectRemoteEP += value; }
            remove { tcpServer.OnClientDisconnectRemoteEP -= value; }
        }
    }
}