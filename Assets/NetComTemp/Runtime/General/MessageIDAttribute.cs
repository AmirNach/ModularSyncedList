using System;
using System.Linq;
using System.Text;

namespace NetCom
{
    /// <summary>
    /// Defines the unique ID of a NetMessage. NetMessages must have this attribute.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public class MessageIDAttribute : Attribute
    {
        public uint MessageID;

        public MessageIDAttribute(uint id)
        {
            MessageID = id;
        }

        public MessageIDAttribute(NetMessageID id)
        {
            MessageID = (uint)id;
        }
    }
}
