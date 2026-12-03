using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ModularSyncedList
{
    // The one place that turns a field's value into bytes and back, by the field's type
    // (concept.md section 4, "Field values as bytes").
    // Built in: bool, int, long, float, double, string, Vector3 and enums (sent as int).
    // For any other type, register an IValueSerializer once at startup.
    public static class ValueSerializers
    {
        // A registered serializer, usable without knowing its type at compile time.
        private class CustomSerializer
        {
            public Type SerializerType;
            public Action<PayloadWriter, object> Write;
            public Func<PayloadReader, object> Read;
        }

        private static readonly Dictionary<Type, CustomSerializer> customByType = new Dictionary<Type, CustomSerializer>();

        // Registering the same serializer class again is fine: Unity can keep statics between two Plays.
        public static void Register<T>(IValueSerializer<T> serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            Type type = typeof(T);
            if (isBuiltIn(type))
            {
                throw new InvalidOperationException(type.Name + " is built in; it can't have its own serializer.");
            }

            CustomSerializer existing;
            if (customByType.TryGetValue(type, out existing) && existing.SerializerType != serializer.GetType())
            {
                throw new InvalidOperationException(
                    type.Name + " already has a serializer: " + existing.SerializerType.Name + ".");
            }

            customByType[type] = new CustomSerializer
            {
                SerializerType = serializer.GetType(),
                Write = (writer, value) => serializer.Write(writer, (T)value),
                Read = reader => serializer.Read(reader)
            };
        }

        // Called at startup for every list: throws if a synced field of the row class can't be sent.
        internal static void CheckRowType(Type rowType)
        {
            foreach (FieldInfo field in RowFields.ForType(rowType).InOrder)
            {
                if (!isBuiltIn(field.FieldType) && !customByType.ContainsKey(field.FieldType))
                {
                    throw new InvalidOperationException(
                        rowType.Name + "." + field.Name + " is a " + field.FieldType.Name
                        + ", which can't be sent. Register an IValueSerializer for it, or mark it [NotSynced].");
                }
            }
        }

        internal static void Write(PayloadWriter writer, Type type, object value)
        {
            if (isSmallEnum(type))
            {
                writer.WriteInt(Convert.ToInt32(value));
            }
            else if (type == typeof(bool))
            {
                writer.WriteBool((bool)value);
            }
            else if (type == typeof(int))
            {
                writer.WriteInt((int)value);
            }
            else if (type == typeof(long))
            {
                writer.WriteLong((long)value);
            }
            else if (type == typeof(float))
            {
                writer.WriteFloat((float)value);
            }
            else if (type == typeof(double))
            {
                writer.WriteDouble((double)value);
            }
            else if (type == typeof(string))
            {
                writer.WriteString((string)value);
            }
            else if (type == typeof(Vector3))
            {
                Vector3 vector = (Vector3)value;
                writer.WriteFloat(vector.x);
                writer.WriteFloat(vector.y);
                writer.WriteFloat(vector.z);
            }
            else
            {
                customFor(type).Write(writer, value);
            }
        }

        internal static object Read(PayloadReader reader, Type type)
        {
            if (isSmallEnum(type))
            {
                return Enum.ToObject(type, reader.ReadInt());
            }
            if (type == typeof(bool))
            {
                return reader.ReadBool();
            }
            if (type == typeof(int))
            {
                return reader.ReadInt();
            }
            if (type == typeof(long))
            {
                return reader.ReadLong();
            }
            if (type == typeof(float))
            {
                return reader.ReadFloat();
            }
            if (type == typeof(double))
            {
                return reader.ReadDouble();
            }
            if (type == typeof(string))
            {
                return reader.ReadString();
            }
            if (type == typeof(Vector3))
            {
                float x = reader.ReadFloat();
                float y = reader.ReadFloat();
                float z = reader.ReadFloat();
                return new Vector3(x, y, z);
            }
            return customFor(type).Read(reader);
        }

        private static CustomSerializer customFor(Type type)
        {
            CustomSerializer serializer;
            if (!customByType.TryGetValue(type, out serializer))
            {
                throw new InvalidOperationException(type.Name + " can't be sent: it has no IValueSerializer.");
            }
            return serializer;
        }

        private static bool isBuiltIn(Type type)
        {
            return type == typeof(bool) || type == typeof(int) || type == typeof(long)
                || type == typeof(float) || type == typeof(double) || type == typeof(string)
                || type == typeof(Vector3) || isSmallEnum(type);
        }

        // Enums are sent as int, so an enum whose values may not fit in an int isn't built in.
        private static bool isSmallEnum(Type type)
        {
            if (!type.IsEnum)
            {
                return false;
            }

            Type numberType = Enum.GetUnderlyingType(type);
            return numberType != typeof(uint) && numberType != typeof(long) && numberType != typeof(ulong);
        }
    }
}
