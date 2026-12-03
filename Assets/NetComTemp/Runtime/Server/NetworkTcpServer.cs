using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace NetCom
{
    /// <summary>
    /// Represents a server that uses TCP services to send and receive data.
    /// </summary>
    public class NetworkTcpServer
    {

        public event Action<byte[], IPEndPoint> OnDataReceived;

        private TcpListener server;

        //The buffer was increased from 1024 to 2048 bytes, due to need to send larger messages (specifically TankDetectionObjectsReport).
        //If related problems arise in the future, you can try to change it back.
        private byte[] buffer = new byte[2048];
        public List<TcpClient> connectedClients = new List<TcpClient>();

      

        //callbacks for when a client connect or disconnects from the server
        public event Action<IPEndPoint> OnClientConnect;
        public event Action<IPEndPoint> OnClientDisconnectLocalEP;
        public event Action<IPEndPoint> OnClientDisconnectRemoteEP; 
        /// <summary>
        /// Creates a TcpListener instance that will listen to incoming connection attempts.
        /// </summary>
        /// <param name="port">The listening port of the server.</param>
        public NetworkTcpServer(int port)
        {
            // Creates the TCP listener socket.
            server = new TcpListener(GetLocalIPAddress(), port);

            // Starts listening to new connections.
            server.Start();

            // When a new connection is received, the given callback will be invoked.
            server.BeginAcceptTcpClient(new AsyncCallback(BeginAcceptTcpClientCallback), server);
        }

        /// <summary>
        /// Sends the given byte array to the specified end point.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void Send(byte[] data, IPEndPoint endPoint)
        {
            // Gets the TcpClient associated with the specified end point.
            TcpClient client = GetClient(endPoint);

            if (client != null)
                Send(data, client);
        }

        /// <summary>
        /// Sends the given byte array to all connected clients with the specified IP address.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void Send(byte[] data, IPAddress address)
        {
            // Gets all clients with the specified IP address.
            TcpClient[] clients = GetClients(address);

            for (int i = 0; i < clients.Length; i++)
            {
                Send(data, clients[i]);
            }
        }

        /// <summary>
        /// Sends the given byte array to the specified TcpClient.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="client">The TcpClient to send to.</param>
        public void Send(byte[] data, TcpClient client)
        {
            if (client.Connected)
            {
                NetworkStream stream = client.GetStream();

                // Writes the data to the client's stream.
                stream.BeginWrite(data, 0, data.Length, new AsyncCallback(BeginWriteCallback), stream);
            }
        }

        /// <summary>
        /// Sends the given byte array to all connected clients.
        /// </summary>
        /// <param name="data">The data to send.</param>
        public void SendToAllClients(byte[] data)
        {
            for (int i = 0; i < connectedClients.Count; i++)
            {
                Send(data, connectedClients[i]);
            }
        }

        /// <summary>
        /// Sends the given byte array to all connected clients.
        /// </summary>
        /// <param name="data">The data to send.</param>
        public void SendToAllClientsButClients(byte[] data,List<string> clientsToFilter)
        {
            IPEndPoint ep;
            for (int i = 0; i < connectedClients.Count; i++)
            {
                ep = connectedClients[i].Client.RemoteEndPoint as IPEndPoint;
                if (ep == null)
                    continue;
                if (!clientsToFilter.Contains(ep.Address.ToString()))
                    Send(data, connectedClients[i]);
            }
        }
        /// <summary>
        /// Closes the TCP connection.
        /// </summary>
        public void Close()
        {
            // Stops listening to connections.
            server.Stop();

            for (int i = 0; i < connectedClients.Count; i++)
            {
                // Closes the client's stream.
                if (connectedClients[i].Connected)
                    connectedClients[i].GetStream().Close();

                // Closes the client's socket.
                connectedClients[i].Close();
            }

            // Clears the connections list.
            connectedClients.Clear();
        }

        /// <summary>
        /// Closes the connection to the specified client.
        /// </summary>
        /// <param name="client">The TcpClient to close.</param>
        private void CloseClient(TcpClient client)
        {
            // Closes the stream.
            if (client.Connected)
                client.GetStream().Close();

            // Closes the socket.
            client.Close();

            // Removes the client from the connections list.
            if (connectedClients.Contains(client))
                connectedClients.Remove(client);
        }

        /// <summary>
        /// Returns the local IP address of this computer.
        /// </summary>
        public static IPAddress GetLocalIPAddress()
        {
            // Gets the host entry of the current host.
            IPHostEntry host = Dns.GetHostEntry(Dns.GetHostName());

            // Gets an array of addresses from the host entry.
            IPAddress[] addresses = host.AddressList;

            for (int i = 0; i < addresses.Length; i++)
            {
                // Returns the first InterNetwork address.
                if (addresses[i].AddressFamily == AddressFamily.InterNetwork)
                    return addresses[i];
            }

            return IPAddress.Loopback;
        }

        /// <summary>
        /// Returns a connected TcpClient with the specified end point.
        /// </summary>
        /// <param name="endPoint">The end point of the desired TcpClient.</param>
        private TcpClient GetClient(IPEndPoint endPoint)
        {
            TcpClient client = null;

            for (int i = 0; i < connectedClients.Count; i++)
            {
                client = connectedClients[i];

                if (client.Client.RemoteEndPoint.Equals(endPoint))
                    return client;
            }

            return null;
        }

        /// <summary>
        /// Returns all connected TcpClients with the specified IP address.
        /// </summary>
        /// <param name="endPoint">The IP address of the desired TcpClients.</param>
        private TcpClient[] GetClients(IPAddress address)
        {
            List<TcpClient> clients = new List<TcpClient>();

            for (int i = 0; i < connectedClients.Count; i++)
            {
                // Gets the client's remote end point.
                IPEndPoint clientEndPoint = connectedClients[i].Client.RemoteEndPoint as IPEndPoint;

                if (clientEndPoint != null && clientEndPoint.Address.Equals(address))
                    clients.Add(connectedClients[i]);
            }

            return clients.ToArray();
        }

        /// <summary>
        /// Handles the case of an accepted connection.
        /// </summary>
        /// <param name="client">The connected TcpClient.</param>
        private void ConnectionAccepted(TcpClient client)
        {
            if (client.Connected)
            {
                NetworkStream stream = client.GetStream();

                // Starts reading data from the stream. The data will be stored in the supplied buffer.
                stream.BeginRead(buffer, 0, buffer.Length, new AsyncCallback(BeginReadCallback), client);

                // Adds the client to the connections list.
                connectedClients.Add(client);

                //Invoke OnClientConnect callback
                if(null != OnClientConnect)
                {
                    NetworkDispatcher.Instance.Enqueue(() => OnClientConnect(client.Client.RemoteEndPoint as IPEndPoint));
                }
            }
        }

        /// <summary>
        /// Handles the case of a disconnected client.
        /// </summary>
        /// <param name="client">The disconnected TcpClient.</param>
        private void ClientDisconnected(TcpClient client)
        {
            IPEndPoint endpoint = client.Client.LocalEndPoint as IPEndPoint;
            IPEndPoint remoteEndpoint = client.Client.RemoteEndPoint as IPEndPoint;

            CloseClient(client);

            //Invokes OnClientDisconnects
            if (null != OnClientDisconnectLocalEP)
            {
                NetworkDispatcher.Instance.Enqueue(() => OnClientDisconnectLocalEP(endpoint));
            }
            if (null != OnClientDisconnectRemoteEP)
            {              
                NetworkDispatcher.Instance.Enqueue(() => OnClientDisconnectRemoteEP(remoteEndpoint));
            }
        }

       

        /// <summary>
        /// Asynchronous callback for the BeginAcceptTcpClient method. Gets a TcpClient instance
        /// that represents the connection.
        /// </summary>
        private void BeginAcceptTcpClientCallback(IAsyncResult result)
        {
            TcpListener server = (TcpListener)result.AsyncState;

            try
            {
                // Gets the accepted TcpClient.
                TcpClient client = server.EndAcceptTcpClient(result);

                // When a new connection is received, the given callback will be invoked.
                server.BeginAcceptTcpClient(new AsyncCallback(BeginAcceptTcpClientCallback), server);

                ConnectionAccepted(client);
            }
            catch (ObjectDisposedException)
            {
                // When this exception is caught, it means that the socket has been closed.
            }
        }

        /// <summary>
        /// Asynchronous callback for the BeginRead method. Publishes the received data.
        /// </summary>
        private void BeginReadCallback(IAsyncResult result)
        {
            TcpClient client = (TcpClient)result.AsyncState;

            if (client.Connected)
            {
                NetworkStream stream = client.GetStream();

                if (stream.CanRead)
                {
                    // Gets the amount of received bytes.
                    int bytesRead = stream.EndRead(result);

                    // If the amount of read bytes is greater than 0, then the data is read.
                    // However, if it is equal to 0, then it means that the client disconnected.
                    if (bytesRead > 0)
                    {
                        // Creates a byte array that will store the received data.
                        byte[] data = new byte[bytesRead];

                        // Copies the data from the buffer to the previously created byte array.
                        Array.Copy(buffer, 0, data, 0, bytesRead);

                        // Starts reading data from the stream. The data will be stored in the supplied buffer.
                        stream.BeginRead(buffer, 0, buffer.Length, new AsyncCallback(BeginReadCallback), client);

                        // Raises an event.
                        if (OnDataReceived != null)
                            OnDataReceived(data, (IPEndPoint)client.Client.RemoteEndPoint);
                    }
                    else
                    {
                        // Received zero bytes, which means that the client disconnected.
                        ClientDisconnected(client);
                    }
                }
            }
        }

        /// <summary>
        /// Asynchronous callback for the BeginWrite method. Finishes the write process.
        /// </summary>
        private void BeginWriteCallback(IAsyncResult result)
        {
            NetworkStream stream = (NetworkStream)result.AsyncState;

            // Ends the write process.
            if (stream.CanWrite)
                stream.EndWrite(result);
        }
    }
}