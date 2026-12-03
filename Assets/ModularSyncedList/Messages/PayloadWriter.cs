using System.Collections.Generic;
using NetCom;

namespace ModularSyncedList
{
    // Collects the bytes of one message, one value after another, in NetCom's Converter format.
    public class PayloadWriter
    {
        private readonly List<byte> bytes = new List<byte>();

        public void WriteByte(byte value)
        {
            bytes.Add(value);
        }

        public void WriteBool(bool value)
        {
            bytes.AddRange(Converter.GetBytes(value));
        }

        public void WriteInt(int value)
        {
            bytes.AddRange(Converter.GetBytes(value));
        }

        public void WriteLong(long value)
        {
            bytes.AddRange(Converter.GetBytes(value));
        }

        public void WriteFloat(float value)
        {
            bytes.AddRange(Converter.GetBytes(value));
        }

        public void WriteDouble(double value)
        {
            bytes.AddRange(Converter.GetBytes(value));
        }

        // NetCom writes null like "", so null is read back as "".
        public void WriteString(string value)
        {
            bytes.AddRange(Converter.GetBytes(value));
        }

        public byte[] ToArray()
        {
            return bytes.ToArray();
        }
    }
}
