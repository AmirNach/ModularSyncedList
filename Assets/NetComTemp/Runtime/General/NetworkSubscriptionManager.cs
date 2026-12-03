using System;
using System.Net;
using System.Collections;
using System.Collections.Generic;
namespace NetCom
{
    /// <summary>
    /// Provides methods for maintaining a collection of subscribers.
    /// <para>
    /// This class contains a collection of callbacks sorted by the NetMessage they subscribed to.
    /// </para>
    /// </summary>
    public class NetworkSubscriptionManager
    {
        /// <summary>
        /// Stores a callback delegate and a hash value associated with it.
        /// </summary>
        private struct SubscriptionCallback
        {
            public Action<NetMessage> Callback;
            public int HashCode;
        }

        private struct SubcriptionCallbackWithIPAddress
        {
            public Action<NetMessage, IPEndPoint> Callback;
            public int HashCode;
        }

        private Dictionary<uint, List<SubscriptionCallback>> subscribers;
        private Dictionary<uint, List<SubcriptionCallbackWithIPAddress>> ipSubscribers;

        /// <summary>
        /// Initializes a new instance of NetworkSubscriptionManager.
        /// </summary>
        public NetworkSubscriptionManager()
        {
            Initialize();
        }

        /// <summary>
        /// Initializes the collection that stores the subscription data.
        /// </summary>
        private void Initialize()
        {
            // Initializes the dictionary.
            subscribers = new Dictionary<uint, List<SubscriptionCallback>>();
            ipSubscribers = new Dictionary<uint, List<SubcriptionCallbackWithIPAddress>>();

            // Runs for each existing NetMessage.
            foreach (KeyValuePair<uint, Type> msg in NetMessage.NetMessages)
            {
                // Initializes the callbacks list.
                subscribers[msg.Key] = new List<SubscriptionCallback>();
                ipSubscribers[msg.Key] = new List<SubcriptionCallbackWithIPAddress>();
            }
        }

        /// <summary>
        /// Adds a callback that will be invoked when a message of type T is received.
        /// </summary>
        /// <typeparam name="T">The type of NetMessage to subscribe to.</typeparam>
        /// <param name="callback">The callback to add.</param>
        public void Subscribe<T>(Action<T> callback) where T : NetMessage
        {
            // Gets the message ID associated with the given type.
            uint msgID = NetMessage.GetMessageID(typeof(T));

            if (subscribers.ContainsKey(msgID))
            {
                SubscriptionCallback subCallback = new SubscriptionCallback();

                // Converts the action from type T to type NetMessage.
                subCallback.Callback = (NetMessage msg) => callback((T)msg);

                // Stores the callback's hash code.
                subCallback.HashCode = callback.GetHashCode();

                // Adds the subscription callback object to the list associated with the message ID.
                subscribers[msgID].Add(subCallback);
            }
        }

        /// <summary>
        /// Removes a callback that was added.
        /// </summary>
        /// <typeparam name="T">The type of NetMessage to unsubscribe to.</typeparam>
        /// <param name="callback">The callback to remove.</param>
        public void Unsubscribe<T>(Action<T> callback) where T : NetMessage
        {
            // Gets the message ID associated with the given type.
            uint msgID = NetMessage.GetMessageID(typeof(T));

            if (subscribers.ContainsKey(msgID))
            {
                // The callback is found using its hash code instead of comparing
                // the Action objects. The reason is that the callback stored in
                // the subscribers dictionary is not the original Action object,
                // it is an anonymous function written as a lambda expression.

                // Gets the callback's hash code.
                int hashCode = callback.GetHashCode();

                // Attempts to find a subscription callback with a matching hash code.
                SubscriptionCallback subCallback = subscribers[msgID].Find(x => x.HashCode == hashCode);

                // If a match is found, the subscription callback is removed from
                // the list associated with the message ID.
                if (subCallback.Callback != null)
                    subscribers[msgID].Remove(subCallback);
            }
        }

        public void Subscribe<T>(Action<T, IPEndPoint> callback) where T : NetMessage
        {
            // Gets the message ID associated with the given type.
            uint msgID = NetMessage.GetMessageID(typeof(T));

            if (subscribers.ContainsKey(msgID))
            {
                SubcriptionCallbackWithIPAddress subCallback = new SubcriptionCallbackWithIPAddress();

                // Converts the action from type T to type NetMessage.
                subCallback.Callback = (NetMessage msg, IPEndPoint addr) => callback((T)msg, addr);

                // Stores the callback's hash code.
                subCallback.HashCode = callback.GetHashCode();

                // Adds the subscription callback object to the list associated with the message ID.
                ipSubscribers[msgID].Add(subCallback);
            }
        }

        /// <summary>
        /// Removes a callback that was added.
        /// </summary>
        /// <typeparam name="T">The type of NetMessage to unsubscribe to.</typeparam>
        /// <param name="callback">The callback to remove.</param>
        public void Unsubscribe<T>(Action<T, IPEndPoint> callback) where T : NetMessage
        {
            // Gets the message ID associated with the given type.
            uint msgID = NetMessage.GetMessageID(typeof(T));

            if (subscribers.ContainsKey(msgID))
            {
                // The callback is found using its hash code instead of comparing
                // the Action objects. The reason is that the callback stored in
                // the subscribers dictionary is not the original Action object,
                // it is an anonymous function written as a lambda expression.

                // Gets the callback's hash code.
                int hashCode = callback.GetHashCode();

                // Attempts to find a subscription callback with a matching hash code.
                SubcriptionCallbackWithIPAddress subCallback = ipSubscribers[msgID].Find(x => x.HashCode == hashCode);

                // If a match is found, the subscription callback is removed from
                // the list associated with the message ID.
                if (subCallback.Callback != null)
                    ipSubscribers[msgID].Remove(subCallback);
            }
        }

        /// <summary>
        /// Publishes the message to the subscribers.
        /// </summary>
        /// <param name="msg">The NetMessage to publish.</param>
        public void Invoke(NetMessage msg)
        {
            // Gets the message ID associated with the given NetMessage object.
            uint msgID = msg.GetMessageID();

            if (subscribers.ContainsKey(msgID))
            {
                // Iterates through the subscribers for the given NetMessage type.
                foreach (SubscriptionCallback subscriber in subscribers[msgID])
                {
                    // Callbacks are added to an execution queue in the NetworkDispatcher,
                    // which invokes them on the main thread, used by Unity.
                    // Invoking the callbacks immediately would make it impossible to use
                    // most of Unity's API, because it does not support multi-threading.
                    NetworkDispatcher.Instance.Enqueue(() => subscriber.Callback(msg));
                }
            }
        }

        /// <summary>
        /// Publishes the message to the subscribers.
        /// </summary>
        /// <param name="msg">The NetMessage to publish.</param>
        /// <param name="addr">The IPEndPoint of the sender. </param>
        public void Invoke(NetMessage msg, IPEndPoint addr)
        {
            // Gets the message ID associated with the given NetMessage object.
            uint msgID = msg.GetMessageID();

            if (subscribers.ContainsKey(msgID))
            {
                // Iterates through the subscribers for the given NetMessage type.
                foreach (SubcriptionCallbackWithIPAddress subscriber in ipSubscribers[msgID])
                {
                    // Callbacks are added to an execution queue in the NetworkDispatcher,
                    // which invokes them on the main thread, used by Unity.
                    // Invoking the callbacks immediately would make it impossible to use
                    // most of Unity's API, because it does not support multi-threading.
                    NetworkDispatcher.Instance.Enqueue(() => subscriber.Callback(msg, addr));
                }
            }
        }
    }
}