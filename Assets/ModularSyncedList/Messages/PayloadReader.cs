using System;
using NetCom;

namespace ModularSyncedList
{
    // Reads the values of one message, in the order PayloadWriter wrote them.
    // Throws if the message ends too early.
    public class PayloadReader
    {
        private readonly byte[] data;
        private int index;

        public bool IsAtEnd
        {
            get { return index >= data.Length; }
        }

        public PayloadReader(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            this.data = data;
        }

        public byte ReadByte()
        {
            return Converter.ToInt8(data, ref index);
        }

        public bool ReadBool()
        {
            return Converter.ToBoolean(data, ref index);
        }

        public int ReadInt()
        {
            return Converter.ToInt32(data, ref index);
        }

        public long ReadLong()
        {
            return Converter.ToInt64(data, ref index);
        }

        public float ReadFloat()
        {
            return Converter.ToSingle(data, ref index);
        }

        public double ReadDouble()
        {
            return Converter.ToDouble(data, ref index);
        }

        public string ReadString()
        {
            return Converter.ToString(data, ref index);
        }
    }
}
