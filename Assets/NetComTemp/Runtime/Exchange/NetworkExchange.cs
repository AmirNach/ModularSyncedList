using System;
using System.Collections;
using System.Collections.Generic;

namespace NetCom
{
    /// <summary>
    /// This interface is used in order to hold multiple generic instances of
    /// NetworkExchange in a collection.
    /// </summary>
    public interface INetworkExchange
    {
        /// <summary>
        /// Sets the response for the current exchange, effectively continuing
        /// the execution of the yielding coroutine.
        /// </summary>
        /// <param name="msg">The response message.</param>
        void SetResponse(ExchangedNetMessage msg);
    }

    /// <summary>
    /// Suspends the execution of a coroutine until a response is received.
    /// </summary>
    /// <typeparam name="TResponse">The type of the expected response message.</typeparam>
    public class NetworkExchange<TResponse> : INetworkExchange, IEnumerator where TResponse : ExchangedNetMessage
    {
        private TResponse response;
        private DateTime startTime;
        private float timeout;

        /// <summary>
        /// Creates a new NetworkExchange instance, which keeps iterating until a
        /// response is received or until the request times out.
        /// </summary>
        /// <param name="timeout">
        /// If no response is received, the exchange will return after this amount of seconds.
        /// Passing 0 or less will disable timeout for the request.
        /// </param>
        public NetworkExchange(float timeout)
        {
            this.response = null;
            this.startTime = DateTime.Now;
            this.timeout = timeout;
        }

        /// <summary>
        /// Sets the response for the current exchange, effectively continuing
        /// the execution of the yielding coroutine.
        /// This method is required by INetworkExchange.
        /// </summary>
        /// <param name="msg">The response message.</param>
        public void SetResponse(ExchangedNetMessage msg)
        {
            // The response is set if it is of type TResponse.
            if (msg is TResponse)
                response = msg as TResponse;
        }

        /// <summary>
        /// Returns the response of the exchange. If the response was not set by calling SetResponse(),
        /// it will return null.
        /// </summary>
        public TResponse GetResponse()
        {
            return response;
        }

        /// <summary>
        /// This property is unused, but required by IEnumerator.
        /// </summary>
        public object Current
        {
            get
            {
                return response;
            }
        }

        /// <summary>
        /// The IEnumerator will keep iterating until a response is set or until the request times out.
        /// This method is required by IEnumerator.
        /// </summary>
        public bool MoveNext()
        {
            return response == null && !RequestTimedOut();
        }

        /// <summary>
        /// This method is unused, but required by IEnumerator.
        /// </summary>
        public void Reset()
        {

        }

        /// <summary>
        /// Returns whether the request timed out.
        /// </summary>
        private bool RequestTimedOut()
        {
            // A timeout value which is equal to or less than zero means
            // that the exchange does not have a timeout.
            if (timeout <= 0)
                return false;

            return (DateTime.Now - startTime).TotalSeconds > timeout;
        }
    }
}