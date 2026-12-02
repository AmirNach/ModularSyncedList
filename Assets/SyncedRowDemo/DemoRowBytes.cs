using System;
using System.IO;
using System.Reflection;

namespace ModularSyncedList.Demo
{
    // Demo only: stands in for "values as bytes" (STEPS.md step 2), which isn't built yet.
    // Which fields are sent is decided by the real module code, RowFields.
    internal static class DemoRowBytes
    {
        // The synced fields that differ from lastSent, as name and value. Null if nothing changed.
        // With writeAll, every synced field. lastSent is updated to what was written.
        public static byte[] WriteChanges(DemoRow row, DemoRow lastSent, bool writeAll)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                foreach (FieldInfo field in RowFields.ForType(typeof(DemoRow)).InOrder)
                {
                    object value = field.GetValue(row);
                    if (!writeAll && Equals(value, field.GetValue(lastSent)))
                    {
                        continue;
                    }

                    writer.Write(field.Name);
                    writeValue(writer, value);
                    field.SetValue(lastSent, value);
                }

                return stream.Length == 0 ? null : stream.ToArray();
            }
        }

        public static void Apply(byte[] data, DemoRow row)
        {
            using (BinaryReader reader = new BinaryReader(new MemoryStream(data)))
            {
                while (reader.BaseStream.Position < data.Length)
                {
                    FieldInfo field = RowFields.ForType(typeof(DemoRow)).ByName[reader.ReadString()];
                    field.SetValue(row, readValue(reader, field.FieldType));
                }
            }
        }

        private static void writeValue(BinaryWriter writer, object value)
        {
            if (value is bool)
            {
                writer.Write((bool)value);
            }
            else if (value is float)
            {
                writer.Write((float)value);
            }
            else if (value is string)
            {
                writer.Write((string)value);
            }
            else
            {
                throw new NotSupportedException("The demo can't send this value: " + value);
            }
        }

        private static object readValue(BinaryReader reader, Type type)
        {
            if (type == typeof(bool))
            {
                return reader.ReadBoolean();
            }
            if (type == typeof(float))
            {
                return reader.ReadSingle();
            }
            if (type == typeof(string))
            {
                return reader.ReadString();
            }
            throw new NotSupportedException("The demo can't read this type: " + type.Name);
        }
    }
}
