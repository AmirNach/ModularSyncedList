using System.Collections;
using System.Collections.Generic;
using System.Net;
using UnityEngine;

namespace NetCom.Utils
{
    public class NetworkUtils
    {
        public static NetworkUtils Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new NetworkUtils();
                return _instance;
            }
        }

        private static NetworkUtils _instance;

        private NetworkUtils() { }

        public IPAddress LocalIPv4
        {
            get
            {
                if (_localIP4 == null)
                    SetLocalIps();
                return _localIP4;
            }
        }

        public IPAddress LocalIPv6
        {
            get
            {
                if (_localIP6 == null)
                    SetLocalIps();
                return _localIP6;
            }
        }

        private IPAddress _localIP4;
        private IPAddress _localIP6;

        private void SetLocalIps()
        {
            var hostAddresses = Dns.GetHostAddresses(Dns.GetHostName());

            if (hostAddresses.Length > 0)
            {
                _localIP6 = hostAddresses[0];
                if (hostAddresses.Length > 1)
                    _localIP4 = hostAddresses[1];
            }
        }
    }
}
