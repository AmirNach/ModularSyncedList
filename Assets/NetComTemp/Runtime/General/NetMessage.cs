using System;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections.Generic;


namespace NetCom
{
    /// <summary>
    /// The base class for all NetMessages. Each NetMessage must derive from this class.
    /// </summary>
    public abstract class NetMessage
    {
        private MessageIDAttribute msgIDAttr;

        private static Dictionary<uint, Type> netMessages = GetNetMessages();

        /// <summary>
        /// Returns the current NetMessage as a byte array.
        /// <para>
        /// Note that this is a generic implementation.
        /// For better performance and for more precise control, override this method.
        /// </para>
        /// </summary>
        public virtual byte[] ToBytes()
        {
            List<byte> data = new List<byte>();

            // Writes the message ID to the byte array.
            data.AddRange(Converter.GetBytes(GetMessageID()));

            // Gets all the fields associated with this type.
            IEnumerable<FieldInfo> fields = GetType().GetFields();

            foreach (FieldInfo field in fields)
            {
                // Gets the field's value in the current object.
                object value = field.GetValue(this);

                // Writes the value to the byte array.
                data.AddRange(Converter.GetBytes(value));
            }

            return data.ToArray();
        }

        /// <summary>
        /// Populates the current NetMessage with the given byte array of data.
        /// <para>
        /// Note that this is a generic implementation.
        /// For better performance and for more precise control, override this method.
        /// </para>
        /// </summary>
        /// <param name="data">The byte array used to populate the current NetMessage.</param>
        public virtual void ToMessage(byte[] data, ref int startIndex)
        {
            //no need to store reference to unused value, but need to call func to advance startindex
            /*uint msgID = */
            Converter.ToUInt32(data, ref startIndex);

            // Gets all the fields associated with this type.
            IEnumerable<FieldInfo> fields = GetType().GetFields();

            foreach (FieldInfo field in fields)
            {
                // Reads the field's value from the byte array.
                object value = Converter.ToObject(field.FieldType, data, ref startIndex);

                // Sets the value in the appropriate field of the current object.
                field.SetValue(this, value);
            }
        }

        /// <summary>
        /// Returns an instance of a NetMessage with the given ID.
        /// </summary>
        /// <param name="msgID">The Message ID of the desired NetMessage.</param>
        public static NetMessage CreateInstance(uint msgID)
        {
            if (NetMessages.ContainsKey(msgID))
            {
                // The type of the desired NetMessage object.
                Type type = NetMessages[msgID];

                // Creates an instance of the desired NetMessage.
                NetMessage msg = (NetMessage)Activator.CreateInstance(type);
                return msg;
            }

            return null;
        }

        /// <summary>
        /// Returns the ID of this NetMessage.
        /// </summary>
        public uint GetMessageID()
        {
            if (msgIDAttr == null)
                GetMessageIDAttribute();

            return msgIDAttr.MessageID;
        }

        /// <summary>
        /// Finds the Message ID Attribute of this NetMessage.
        /// </summary>
        private void GetMessageIDAttribute()
        {
            // Gets an array of all MessageIDAttributes associated with the current type.
            object[] attributes = GetType().GetCustomAttributes(typeof(MessageIDAttribute), false);

            if (attributes.Length > 0)
                msgIDAttr = (MessageIDAttribute)attributes[0];
            else
                throw new Exception("The NetMessage '" + GetType().Name + "' must have a MessageIDAttribute");
        }

        /// <summary>
        /// Finds all NetMessages in this assembly.
        /// </summary>
        private static Dictionary<uint, Type> GetNetMessages()
        {
            // Initializes the dictionary.
            Dictionary<uint, Type> netMessages = new Dictionary<uint, Type>();

            // Iterates through all the types in the executing assembly.
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                foreach (Type type in assembly.GetTypes())
                {
                    // Gets an array of all MessageIDAttributes associated with the current type.
                    object[] attributes = type.GetCustomAttributes(typeof(MessageIDAttribute), false);

                    if (attributes.Length > 0)
                    {
                        MessageIDAttribute attr = (MessageIDAttribute)attributes[0];

                        // Adds the NetMessage type to the dictionary.
                        if (attr != null)
                        {

                            if (netMessages.ContainsKey(attr.MessageID))
                            {
                                UnityEngine.Debug.LogError("Type " + netMessages[attr.MessageID].FullName + " and type " + type.FullName + " have the same NetMessageId value(" + attr.MessageID + "). ");
                                continue;
                            }
                            netMessages.Add(attr.MessageID, type);
                        }
                    }
                }
            }
            return netMessages;
        }

        /// <summary>
        /// Returns the type of the NetMessage with the given ID.
        /// </summary>
        /// <param name="msgID">The Message ID of the desired NetMessage type</param>
        public static Type GetMessageType(uint msgID)
        {
            if (NetMessages.ContainsKey(msgID))
                return NetMessages[msgID];

            return null;
        }

        /// <summary>
        /// Returns the Message ID of the given type.
        /// </summary>
        /// <param name="type">A Type that inherits from NetMessage.</param>
        public static uint GetMessageID(Type type)
        {
            if (NetMessages.ContainsValue(type))
            {
                // Gets the dictionary as a KeyValuePair list.
                List<KeyValuePair<uint, Type>> list = NetMessages.ToList();

                // Finds the element that has the given type as its value.
                KeyValuePair<uint, Type> element = list.Find(x => x.Value.Equals(type));

                // Returns the key of the found element.
                return element.Key;
            }

            return 0;
        }

        /// <summary>
        /// Returns a collection of all the existing NetMessages.
        /// </summary>
        public static Dictionary<uint, Type> NetMessages
        {
            get
            {
                return netMessages;
            }
        }
    }
  
}