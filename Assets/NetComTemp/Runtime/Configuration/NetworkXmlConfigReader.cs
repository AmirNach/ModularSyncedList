using System;
using System.IO;
using System.Xml.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace NetCom
{
    /// <summary>
    /// Reads an XML configuration file and stores the data.
    /// </summary>
    public class NetworkXmlConfigReader
    {
        /// <summary>
        /// Stores information relevant to a computer element.
        /// </summary>
        private struct NetworkConfig
        {
            public string Address;
            public string Port;
        }

        #region XML Element & Attribute Names

        private const string ComputerElementName = "Computer";
        private const string ComputerAttributeName = "name";
        private const string AddressElementName = "Address";
        private const string PortElementName = "Port";

        #endregion

        /// <summary>
        /// Contains the data from the config file.
        /// </summary>
        private Dictionary<string, NetworkConfig> config;

        /// <summary>
        /// Returns an instance containing the data from the config file.
        /// </summary>
        /// <param name="path">The path to the config file.</param>
        public NetworkXmlConfigReader(string path)
        {
            // Makes sure that the file exists.
            if (!File.Exists(path))
                throw new FileNotFoundException("File not found", path);

            // Makes sure that the provided file has an .xml extension.
            if (Path.GetExtension(path).ToLower() != ".xml")
                throw new ArgumentException("The provided file does not have an XML extension.");

            // Initializes the dictionary.
            config = new Dictionary<string, NetworkConfig>();

            ReadXml(path);
        }

        /// <summary>
        /// Reads the XML config file.
        /// </summary>
        /// <param name="path">The path to the config file.</param>
        private void ReadXml(string path)
        {
            // Gets the root element from the file.
            XElement root = XElement.Load(path);

            // Iterates through the computer elements.
            foreach (XElement element in root.Elements(ComputerElementName))
            {
                ProcessComputerElement(element);
            }
        }

        /// <summary>
        /// Reads and stores data from a computer element.
        /// </summary>
        private void ProcessComputerElement(XElement element)
        {
            // Gets the computer's name.
            string name = GetAttributeValue(element.Attribute(ComputerAttributeName));

            // Gets the IP address and port associated with the computer.
            string address = GetElementValue(element.Element(AddressElementName));
            string port = GetElementValue(element.Element(PortElementName));

            if (name != null)
            {
                NetworkConfig netConfig = new NetworkConfig();
                netConfig.Address = address;
                netConfig.Port = port;

                // Stores the computer's data in the dictionary.
                config.Add(name.ToUpper(), netConfig);
            }
        }

        /// <summary>
        /// Returns the value of the given element.
        /// </summary>
        private string GetElementValue(XElement element)
        {
            if (element != null)
                return element.Value;

            return null;
        }

        /// <summary>
        /// Returns the value of the given attribute.
        /// </summary>
        private string GetAttributeValue(XAttribute attr)
        {
            if (attr != null)
                return attr.Value;

            return null;
        }

        /// <summary>
        /// Returns the IP address for the specified computer.
        /// </summary>
        public string GetAddress(string computerName)
        {
            string compName = computerName.ToUpper();

            if (config.ContainsKey(compName))
            {
                return config[compName].Address;
            }

            return null;
        }

        /// <summary>
        /// Returns the port for the specified computer.
        /// </summary>
        public int GetPort(string computerName)
        {
            string compName = computerName.ToUpper();

            if (config.ContainsKey(compName))
            {
                int port = 0;
                int.TryParse(config[compName].Port, out port);
                return port;
            }

            return 0;
        }
    }
}