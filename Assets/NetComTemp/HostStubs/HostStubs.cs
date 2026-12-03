// -----------------------------------------------------------------------------
// TEMPORARY (POC): minimal stand-ins for the host-project types NetCom expects
// (the team's Core.Common.Utils library and Odin Inspector). They exist only so an
// unchanged copy of NetCom (Runtime/) compiles in this project as its own assembly.
// Written for ModularSyncedList; not copied from anywhere. Delete this folder when
// the real NetCom and host libraries are used instead.
// -----------------------------------------------------------------------------
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace Core.Common.Utils
{
    /// <summary>Host configuration contract (stand-in).</summary>
    public interface IConfiguration
    {
        HashSet<string> RelatedToScenes { get; }
    }

    /// <summary>
    /// Host configurable MonoBehaviour (stand-in). It never loads a configuration, so
    /// ApplyConfiguration(false) runs and the inspector values are used.
    /// </summary>
    public abstract class ConfigurationScript<T> : MonoBehaviour where T : class, IConfiguration, new()
    {
        public T Config { get; private set; }

        protected virtual void Awake()
        {
            Config = new T();
            ApplyConfiguration(false);
        }

        protected abstract void ApplyConfiguration(bool GotConfiguration);
    }

    /// <summary>Host network helpers (stand-in).</summary>
    public static class NetComUtils
    {
        public static IPAddress LocalIPAddress
        {
            get
            {
                foreach (IPAddress address in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (address.AddressFamily == AddressFamily.InterNetwork) return address;
                return IPAddress.Loopback;
            }
        }
    }
}

namespace Core.Common.Utils.Extensions
{
    /// <summary>Exists only so NetCom's <c>using Core.Common.Utils.Extensions;</c> resolves.</summary>
    internal static class HostExtensionsPlaceholder { }
}

namespace Sirenix.OdinInspector
{
    /// <summary>Odin's HideIf attribute (stand-in, no editor behaviour).</summary>
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class HideIfAttribute : Attribute
    {
        public HideIfAttribute(string condition) { Condition = condition; }
        public string Condition { get; }
    }
}

/// <summary>Host object finder (stand-in), used by NetworkDispatcher.</summary>
public static class ObjectFinder
{
    public static T FindObjectOfType<T>() where T : UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>();
}

/// <summary>
/// Host timer (stand-in), used by NetworkTcpClient: runs an action once after a delay on the main thread.
/// NetCom creates it from the main thread (inside NetworkDispatcher).
/// </summary>
public class Timer
{
    public Timer(float seconds, Action action)
    {
        HostTimerRunner.Instance.StartCoroutine(Run(seconds, action));
    }

    static IEnumerator Run(float seconds, Action action)
    {
        yield return new WaitForSeconds(seconds);
        action?.Invoke();
    }
}

/// <summary>Hidden object that runs the stand-in timers.</summary>
public sealed class HostTimerRunner : MonoBehaviour
{
    static HostTimerRunner instance;

    public static HostTimerRunner Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("[NetCom host timers]") { hideFlags = HideFlags.HideAndDontSave };
                instance = go.AddComponent<HostTimerRunner>();
            }
            return instance;
        }
    }
}
