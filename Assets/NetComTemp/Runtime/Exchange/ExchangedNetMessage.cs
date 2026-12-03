using System.Collections;
using System.Collections.Generic;

namespace NetCom
{
    /// <summary>
    /// A special kind of NetMessage that is used in a request/response sequence.
    /// </summary>
    public class ExchangedNetMessage : NetMessage
    {
        /// <summary>
        /// This ID has to be the same in the request and response messages.
        /// </summary>
        public int ExchangeID;

        /// <summary>
        /// Must be added first to the byte array in the ToBytes() method.
        /// </summary>
        public byte[] EncodeHeader(uint msgID)
        {
            List<byte> data = new List<byte>();

            data.AddRange(Converter.GetBytes(msgID));
            data.AddRange(Converter.GetBytes(ExchangeID));

            return data.ToArray();
        }

        /// <summary>
        /// Must be called first in the ToMessage() method.
        /// </summary>
        public void DecodeHeader(byte[] data, ref int startIndex)
        {
            //no need to store reference to unused value, but need to call func to advance startindex
            /*uint id = */Converter.ToUInt32(data, ref startIndex);
            ExchangeID = Converter.ToInt32(data, ref startIndex);
        }
    }
}