using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace NetCom
{
    /// <summary>
    /// Represents a client that uses UDP services to send and receive data.
    /// </summary>
    public class NetworkUdpClient
    {
        public event Action<byte[]> OnDatagramReceived;

        private UdpClient client;
        private IPEndPoint serverEndPoint;

        /// <summary>
        /// Whether to log messages to the Debug console. 
        /// </summary>
        public bool Log;

        /// <summary>
        /// Creates a UdpClient instance that will communicate with the server.
        /// </summary>
        /// <param name="serverAddress">The address of the server.</param>
        /// <param name="serverPort">The port the server uses to communicate.</param>
        public NetworkUdpClient(IPAddress serverAddress, int serverPort,int localPort, bool Log)
        {
            this.Log = Log;

            // Creates the server's end point.
            serverEndPoint = new IPEndPoint(serverAddress, serverPort);
            // Creates the UDP socket.
            client = new UdpClient(localPort);

            // When data is received, the given callback will be invoked.
            client.BeginReceive(new AsyncCallback(BeginReceiveCallback), client);
        }

        /// <summary>
        /// Sends the given byte array to the server.
        /// </summary>
        /// <param name="data">The data to send.</param>
        public void Send(byte[] data)
        {
            client.BeginSend(data, data.Length, serverEndPoint, new AsyncCallback(BeginSendCallback), client);
        }

        /// <summary>
        /// Sends the given byte array to the specified end point.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void Send(byte[] data, IPEndPoint endPoint)
        {
            client.BeginSend(data, data.Length, endPoint, new AsyncCallback(BeginSendCallback), client);
        }

        /// <summary>
        /// Closes the UDP connection.
        /// </summary>
        public void Close()
        {
            client.Close();
            if (Log) Debug.Log("UDP: Client closed. ");
        }

        /// <summary>
        /// Asynchronous callback for the BeginSend method. Finishes the send process.
        /// </summary>
        private void BeginSendCallback(IAsyncResult result)
        {
            UdpClient client = (UdpClient)result.AsyncState;
            client.EndSend(result);
            if (Log) Debug.Log("UDP: Data sent. ");
        }

        /// <summary>
        /// Asynchronous callback for the BeginReceive method. Publishes the received data.
        /// </summary>
        private void BeginReceiveCallback(IAsyncResult result)
        {
            // problem is that the client is already closed when simulator is stopped
            // udp close erases the memory so the asynchronous callback just sees a null
            // client
            // maybe save some temporary one for the result?
            UdpClient client = (UdpClient)result.AsyncState;

            IPEndPoint remoteEP = null;

            // Gets the received data as a byte array.
            //var data = client.EndReceive(result, ref remoteEP);
            try
            {
                byte[] data = client.EndReceive(result, ref remoteEP);

                // When data is received, the given callback will be invoked.
                client.BeginReceive(new AsyncCallback(BeginReceiveCallback), client);

                // Raises an event.
                if (OnDatagramReceived != null)
                    OnDatagramReceived(data);

                if (Log) Debug.Log("UDP: Data received. ");
            }
            catch (System.ObjectDisposedException)
            {
                Debug.Log("Object Disposed Exception occurred in NetworkUdpClient");
            }
            
        }
    }
}