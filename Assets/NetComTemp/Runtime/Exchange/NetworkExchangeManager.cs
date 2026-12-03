using System;
using System.Collections;
using System.Collections.Generic;

namespace NetCom
{
    /// <summary>
    /// Manages requests and responses. Holds collections of active message exchanges.
    /// <para>
    /// The exchange response can be received in one of two ways:
    /// </para>
    /// <para>
    /// 1. Callback - the response of the exchange is sent to a provided callback function.
    /// </para>
    /// <para>
    /// 2. Coroutine - the StartExchange() method returns an IEnumerator representing the
    /// request. It will keep iterating until a response is received.
    /// </para>
    /// <para>
    /// This IEnumerator can be yielded by a coroutine, which will cause the coroutine to
    /// suspend until the response is received.
    /// </para>
    /// </summary>
    public class NetworkExchangeManager
    {
        private Dictionary<int, INetworkExchange> exchangeCoroutines;
        private Dictionary<int, Action<ExchangedNetMessage>> exchangeCallbacks;

        /// <summary>
        /// Initializes a new instance of NetworkExchangeManager.
        /// </summary>
        public NetworkExchangeManager()
        {
            // Initializes the dictionaries.
            exchangeCoroutines = new Dictionary<int, INetworkExchange>();
            exchangeCallbacks = new Dictionary<int, Action<ExchangedNetMessage>>();
        }

        /// <summary>
        /// Checks whether the received message is a response to a previously sent request.
        /// </summary>
        /// <param name="msg">The message that was received.</param>
        public void MessageReceived(NetMessage msg)
        {
            // Checks whether the message is an ExchangedNetMessage.
            if (msg is ExchangedNetMessage)
            {
                ExchangedNetMessage exMsg = (ExchangedNetMessage)msg;

                // Gets the message's exchange ID.
                int exchangeID = exMsg.ExchangeID;

                if (exchangeCoroutines.ContainsKey(exchangeID))
                {
                    // The message is part of an exchange that has an IEnumerator
                    // representing it. This exchange IEnumerator stops iterating
                    // when its response is set.

                    INetworkExchange exchange = exchangeCoroutines[exchangeID];

                    // Setting the response allows the yielding coroutine to continue.
                    exchange.SetResponse(exMsg);

                    // Removes the exchange from the dictionary.
                    exchangeCoroutines.Remove(exchangeID);
                }
                else if (exchangeCallbacks.ContainsKey(exchangeID))
                {
                    // The message is part of an exchange that expects to receive
                    // the response message via callback.

                    Action<ExchangedNetMessage> callback = exchangeCallbacks[exchangeID];

                    // The callback containing the response is invoked on the main thread.
                    NetworkDispatcher.Instance.Enqueue(() => callback(exMsg));

                    // Removes the exchange from the dictionary.
                    exchangeCallbacks.Remove(exchangeID);
                }
            }
        }

        /// <summary>
        /// Starts a request/response exchange of messages. Returns an IEnumerator representing
        /// the request, which will contain the response once it is received.
        /// <para>
        /// If no response is received, the exchange will return after timeout seconds.
        /// </para>
        /// <para>
        /// Passing 0 or less will disable timeout for the request.
        /// </para>
        /// </summary>
        /// <typeparam name="TResponse">The type of the expected response message.</typeparam>
        /// <param name="requestMsg">The message to send.</param>
        /// <param name="sendMethod">The method to use in order to send the message.</param>
        /// <param name="timeout">If no response is received, the exchange will return after this amount of seconds.</param>
        public NetworkExchange<TResponse> StartExchange<TResponse>(ExchangedNetMessage requestMsg, Action<NetMessage> sendMethod, float timeout) where TResponse : ExchangedNetMessage
        {
            // Creates the NetworkExchange IEnumerator representing the request.
            NetworkExchange<TResponse> exchange = new NetworkExchange<TResponse>(timeout);

            // Adds the exchange IEnumerator to the dictionary.
            exchangeCoroutines.Add(requestMsg.ExchangeID, exchange);

            // Sends the request message.
            sendMethod(requestMsg);

            // Returns the exchange IEnumerator.
            return exchange;
        }

        /// <summary>
        /// Starts a request/response exchange of messages. Invokes the provided callback when
        /// a response is received.
        /// </summary>
        /// <typeparam name="TResponse">The type of the expected response message.</typeparam>
        /// <param name="requestMsg">The message to send.</param>
        /// <param name="sendMethod">The method to use in order to send the message.</param>
        /// <param name="responseCallback">The method that will be invoked when a response is received.</param>
        public void StartExchange<TResponse>(ExchangedNetMessage requestMsg, Action<NetMessage> sendMethod, Action<TResponse> responseCallback) where TResponse : ExchangedNetMessage
        {
            // Converts the callback to be of type ExchangedNetMessage instead of TResponse.
            Action<ExchangedNetMessage> callback = x => responseCallback((TResponse)x);

            // Adds the exchange callback to the dictionary.
            exchangeCallbacks.Add(requestMsg.ExchangeID, callback);

            // Sends the request message.
            sendMethod(requestMsg);
        }
    }
}