using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NetCom
{
    /// <summary>
    /// A singleton class used to invoke actions on the main thread from other threads.
    /// <para>
    /// This class is thread-safe and can be accessed by multiple threads at the same time.
    /// </para>
    /// </summary>
    public class NetworkDispatcher : MonoBehaviour
    {
        private readonly Queue<Action> executionQueue = new Queue<Action>();

        private static NetworkDispatcher instance;

        /// <summary>
        /// This method is invoked once when the script initializes.
        /// </summary>
        private void Awake()
        {
            if (instance == null)
                instance = this;
            else
            {
                Debug.LogError("Multiple NetworkDispatcher components: On gameobjects " + name + ", " + instance.name);
                Destroy(this);
            }
        }

        /// <summary>
        /// This method is invoked every frame.
        /// </summary>
        private void Update()
        {
            //prevent unnecessary lock
            if (executionQueue.Count > 0)
            {
                // The following code is surrounded by a lock statement in order to prevent
                // multiple threads from accessing the execution queue simultaneously.
                lock (executionQueue)
                {
                    // Executes until the queue is empty.
                    while (executionQueue.Count > 0)
                    {
                        Action action = executionQueue.Dequeue();
                        if (null == action)
                        {
                            Debug.LogError("Action In execution queue is null.");
                            continue;
                        }
                        // Removes an action from the queue and invokes it.
                        action();
                    }
                }
            }
        }

        /// <summary>
        /// Adds an action to the execution queue.
        /// </summary>
        /// <param name="action">The Action to add.</param>
        public void Enqueue(Action action)
        {
            // The following code is surrounded by a lock statement in order to prevent
            // multiple threads from accessing the execution queue simultaneously.
            lock (executionQueue)
            {
                // Adds the given action to the execution queue.
                executionQueue.Enqueue(action);
            }
        }

        /// <summary>
        /// The NetworkDispatcher singleton object.
        /// </summary>
        public static NetworkDispatcher Instance
        {
            get
            {
                if (null == instance)
                    instance = ObjectFinder.FindObjectOfType<NetworkDispatcher>();
                if (null == instance)
                    instance = FindObjectOfType<NetworkDispatcher>();
                if (null == instance)
                    instance = (GameObject.Find("Globals") ?? new GameObject("Globals")).AddComponent<NetworkDispatcher>();
                return instance;
            }
        }
    }
}