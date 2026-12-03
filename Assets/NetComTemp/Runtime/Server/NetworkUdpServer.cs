using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace NetCom
{
    /// <summary>
    /// Represents a server that uses UDP services to send and receive data.
    /// </summary>
    public class NetworkUdpServer
    {
        public event Action<byte[], IPEndPoint> OnDatagramReceived;

        private UdpClient server;

        /// <summary>
        /// Creates a UdpClient instance that will communicate with clients.
        /// </summary>
        /// <param name="port">The listening port of the server.</param>
        public NetworkUdpServer(int port)
        {
            // Creates the UDP socket.
            server = new UdpClient(port);

            // When data is received, the given callback will be invoked.
            server.BeginReceive(new AsyncCallback(BeginReceiveCallBack), server);
        }

        /// <summary>
        /// Sends the given byte array to the specified end point.
        /// </summary>
        /// <param name="data">The data to send.</param>
        /// <param name="endPoint">The remote host to send to.</param>
        public void Send(byte[] data, IPEndPoint endPoint)
        {
            server.BeginSend(data, data.Length, endPoint, new AsyncCallback(BeginSendCallback), server);
        }

        /// <summary>
        /// Closes the UDP connection.
        /// </summary>
        public void Close()
        {
            server.Close();
        }

        /// <summary>
        /// Asynchronous callback for the BeginSend method. Finishes the send process.
        /// </summary>
        private void BeginSendCallback(IAsyncResult result)
        {
            UdpClient server = (UdpClient)result.AsyncState;
            server.EndSend(result);
        }

        /// <summary>
        /// Asynchronous callback for the BeginReceive method. Publishes the received data.
        /// </summary>
        private void BeginReceiveCallBack(IAsyncResult result)
        {

            UdpClient server = (UdpClient)result.AsyncState;
            byte[] data;
            IPEndPoint remoteEP = null;
            try
            {
                // Gets the received data as a byte array.
                data = server.EndReceive(result, ref remoteEP);
            }
            catch
            {
                //Relisten to messages after client disconnects
                server.BeginReceive(new AsyncCallback(BeginReceiveCallBack), server);
                return;
               
            }

            // When data is received, the given callback will be invoked.
            server.BeginReceive(new AsyncCallback(BeginReceiveCallBack), server);

            // Raises an event.
            if (OnDatagramReceived != null)
                OnDatagramReceived(data, remoteEP);
           
           
        }
    }
}