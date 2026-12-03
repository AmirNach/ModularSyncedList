using System.Reflection;

namespace ModularSyncedList.Demo
{
    // Demo only: stands in for the messages (STEPS.md step 6), which aren't built yet.
    // Which fields are sent (RowFields) and how values become bytes (ValueSerializers) is real module code.
    internal static class DemoRowBytes
    {
        // The synced fields that differ from lastSent, as name and value. Null if nothing changed.
        // With writeAll, every synced field. lastSent is updated to what was written.
        public static byte[] WriteChanges(DemoRow row, DemoRow lastSent, bool writeAll)
        {
            PayloadWriter writer = new PayloadWriter();
            foreach (FieldInfo field in RowFields.ForType(typeof(DemoRow)).InOrder)
            {
                object value = field.GetValue(row);
                if (!writeAll && Equals(value, field.GetValue(lastSent)))
                {
                    continue;
                }

                writer.WriteString(field.Name);
                ValueSerializers.Write(writer, field.FieldType, value);
                field.SetValue(lastSent, value);
            }

            byte[] data = writer.ToArray();
            return data.Length == 0 ? null : data;
        }

        public static void Apply(byte[] data, DemoRow row)
        {
            PayloadReader reader = new PayloadReader(data);
            while (!reader.IsAtEnd)
            {
                FieldInfo field = RowFields.ForType(typeof(DemoRow)).ByName[reader.ReadString()];
                field.SetValue(row, ValueSerializers.Read(reader, field.FieldType));
            }
        }
    }
}
