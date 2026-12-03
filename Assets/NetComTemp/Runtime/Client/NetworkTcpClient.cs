using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace NetCom
{
    /// <summary>
    /// Represents a client that uses TCP services to send and receive data.
    /// </summary>
    public class NetworkTcpClient
    {
        public bool AttemptingConnection { get; private set; }

        public event Action<byte[]> OnDataReceived;

        private TcpClient client;
        private IPEndPoint server;

        private byte[] buffer = new byte[100000];
        /// <summary>
        /// Whether to log messages to the Debug console.
        /// </summary>
        public bool Log;
        private bool closed;

        /// <summary>
        /// Creates a TcpClient instance that will communicate with the server.
        /// </summary>
        /// <param name="serverAddress">The address of the server.</param>
        /// <param name="serverPort">The port the server uses to communicate.</param>
        public NetworkTcpClient(IPAddress serverAddress, int serverPort, bool Log)
        {
            this.Log = Log;
            // Creates the TCP socket.
            client = new TcpClient();

            // Creates the server's end point.
            server = new IPEndPoint(serverAddress, serverPort);

        }

        /// <summary>
        /// Sends the given byte array to the server.
        /// </summary>
        /// <param name="data">The data to send.</param>
        public void Send(byte[] data)
        {
            // Checks whether the socket is connected to the server.
            if (client.Connected)
            {
                NetworkStream stream = client.GetStream();

                if (Log) Debug.Log("TCP: Sending data. ");
                // Writes the data into the stream.
                stream.BeginWrite(data, 0, data.Length, new AsyncCallback(BeginWriteCallback), stream);

            }
            else if (Log) Debug.Log("TCP: Cannot send Message. Client not connected. ");
        }

        /// <summary>
        /// Closes the TCP connection.
        /// </summary>
        public void Close()
        {
            // Closes the stream.
            if (client.Connected)
                client.GetStream().Close();

            // Closes the connection.
            client.Close();
            //closed = true;
            if (Log) Debug.Log("TCP: Client closed. ");
        }

        public void TryConnectToServer()
        {
            if (!client.Connected && !AttemptingConnection)
            {
                AttemptConnectionToServer();
                if (Log) Debug.Log("TCP: Connection crashed and restarted. ");
            }
        }
        public IPEndPoint GetLocalEndPoint()
        {
            return client.Client.LocalEndPoint as IPEndPoint;
        }

        /// <summary>
        /// Attempts connecting to the server.
        /// </summary>
        public void AttemptConnectionToServer()
        {
            if (closed)
                return;
            if (Log) Debug.Log("TCP: Attempting connection to " + server.ToString());
            AttemptingConnection = true;
            client.BeginConnect(server.Address, server.Port, new AsyncCallback(BeginConnectCallback), client);
        }

        /// <summary>
        /// Handles the case of a failed connection.
        /// </summary>
        private void ConnectionFailed()
        {
            AttemptingConnection = false;
            if (Log) Debug.Log("TCP: Connection failed. ");
            AttemptConnectionToServer();
        }

        /// <summary>
        /// Handles the case of a successful connection.
        /// </summary>
        private void ConnectionSucceeded()
        {
            if (Log) Debug.Log("TCP: Connected");
            // Checks whether the socket is connected to the server.
            if (client.Connected)
            {
                if (Log) Debug.Log("TCP: Connection successful. ");
                NetworkStream stream = client.GetStream();
                AttemptingConnection = false;

                // Starts reading data from the stream. The data will be stored in the supplied buffer.
                stream.BeginRead(buffer, 0, buffer.Length, new AsyncCallback(BeginReadCallback), stream);

                if (null != OnConnect)
                    Dispatch(OnConnect);
            }
        }

        /// <summary>
        /// Handles the case of server disconnection.
        /// </summary>
        private void ServerDisconnected()
        {
            if (Log) Debug.Log("TCP: Server has disconnected. ");
            // Closes the current connection.
            Close();

            // Creates a new TCP socket.
            client = new TcpClient();

            if (null != OnDisconnect)
                Dispatch(OnDisconnect);

            // Tries to connect to a server.
            AttemptConnectionToServer();
        }

        /// <summary>
        /// Asynchronous callback for the BeginConnect method. Determines whether the connection was successful.
        /// </summary>
        private void BeginConnectCallback(IAsyncResult result)
        {
            if (closed)
                return;
            if (Log) Debug.Log("TCP: Connection attempt concluded. ");
            TcpClient client = (TcpClient)result.AsyncState;

            // Checks whether the socket is connected to the server.
            if (client.Connected)
            {
                // Ends the connection process.
                client.EndConnect(result);

                ConnectionSucceeded();
            }
            else
            {
                ConnectionFailed();
            }
        }

        /// <summary>
        /// Asynchronous callback for the BeginRead method. Publishes the received data.
        /// </summary>
        private void BeginReadCallback(IAsyncResult result)
        {
            NetworkStream stream = (NetworkStream)result.AsyncState;

            if (stream.CanRead)
            {

                // Gets the amount of received bytes.
                int bytesRead = 0;
                try
                {
                   bytesRead = stream.EndRead(result);
                }
                catch(System.IO.IOException exception)
                {
                    ServerDisconnected();
                    return;
                }
                // If the amount of read bytes is greater than 0, then the data is read.
                // However, if it is equal to 0, then it means that the server disconnected.
                if (bytesRead > 0)
                {
                    // Creates a byte array that will store the received data.
                    byte[] data = new byte[bytesRead];

                    // Copies the data from the buffer to the previously created byte array.
                    Array.Copy(buffer, 0, data, 0, bytesRead);

                    // Starts reading data from the stream. The data will be stored in the supplied buffer.
                    stream.BeginRead(buffer, 0, buffer.Length, new AsyncCallback(BeginReadCallback), stream);

                    // Raises an event.
                    if (OnDataReceived != null)
                        OnDataReceived(data);

                    if (Log) Debug.Log("TCP: Data received. ");
                }
                else
                {
                    // Received zero bytes, which means that the server disconnected.
                    ServerDisconnected();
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

            if (Log) Debug.Log("TCP: Data sent. ");
        }
        public bool TcpClientConnected { get { return client.Connected; } }

        #region Connection Events
        /// <summary>
        /// Called when the client connects to a server. 
        /// </summary>
        public event Action OnConnect;
        /// <summary>
        /// Called when the client disconnects from a server. 
        /// </summary>
        public event Action OnDisconnect;

        private void Dispatch(Action @event)
        {
            NetworkDispatcher.Instance.Enqueue(() => { new Timer(0.01f, @event); });
        }
        
        #endregion
    }
}