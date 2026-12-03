using System;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;

namespace NetCom
{
    /// <summary>
    /// Contains methods for converting data types into byte arrays and vice versa.
    /// </summary>
    public static class Converter
    {
        #region Encodings

        public static byte[] GetBytes(short value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(ushort value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(int value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(uint value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(long value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(ulong value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(float value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(double value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(char value)
        {
            return BitConverter.GetBytes(value);
        }

        public static byte[] GetBytes(bool value)
        {
            // Boolean values are converted to integers.
            return new byte[1] { value ? (byte)1 : (byte)0 };
        }

        public static byte[] GetBytes(byte value)
        {
            return new byte[1] { value };
        }

        public static byte[] GetBytes(sbyte value)
        {
            return new byte[1] { (byte)(value + 128) };
        }

        public static byte[] GetBytes(string value)
        {
            // Handles a null or empty string.
            if (string.IsNullOrEmpty(value))
                return GetBytes(0);

            List<byte> data = new List<byte>();

            int byteCount = Encoding.Unicode.GetByteCount(value);

            // The byte count of the string.
            data.AddRange(GetBytes(byteCount));

            // The string in bytes.
            data.AddRange(Encoding.Unicode.GetBytes(value));

            return data.ToArray();
        }

        public static byte[] GetBytes(Enum value)
        {
            // Converts the enum's value to int.
            int enumValue = (int)Enum.Parse(value.GetType(), value.ToString());
            return BitConverter.GetBytes(enumValue);
        }

        public static byte[] GetBytes(Array array)
        {
            List<byte> data = new List<byte>();
            int Rank = array.Rank;
            int[] Sizes = new int[array.Rank];
            for (int i = 0; i < Rank; i++)
            {
                Sizes[i] = array.GetLength(i);
                data.AddRange(GetBytes(Sizes[i]));
            }
            GetArrayValuesRecursively(array, Rank, Sizes, 0, new int[Rank], data);
            return data.ToArray();
        }

        public static byte[] GetBytes(IDictionary Dictionary)
        {
            List<byte> data = new List<byte>();
            data.AddRange(GetBytes(Dictionary.Count));
            IDictionaryEnumerator en = Dictionary.GetEnumerator();
            while (en.MoveNext())
            {
                data.AddRange(GetBytes(en.Key));
                data.AddRange(GetBytes(en.Value));
            }
            return data.ToArray();
        }

        public static byte[] GetBytes(IList List)
        {
            List<byte> data = new List<byte>();
            data.AddRange(GetBytes(List.Count));
            IEnumerator en = List.GetEnumerator();
            while(en.MoveNext())
            {
                data.AddRange(GetBytes(en.Current));
            }
            return data.ToArray();
        }

        #endregion

        #region Decodings

        public static byte ToInt8(byte[] data, ref int startIndex)
        {
            byte result = data[startIndex];
            startIndex++;
            return result;
        }

        public static sbyte ToUInt8(byte[] data, ref int startIndex)
        {
            sbyte result = (sbyte)(data[startIndex] - 128);
            startIndex++;
            return result;
        }

        public static short ToInt16(byte[] data, ref int startIndex)
        {
            short result = BitConverter.ToInt16(data, startIndex);
            startIndex += 2;
            return result;
        }

        public static ushort ToUInt16(byte[] data, ref int startIndex)
        {
            ushort result = BitConverter.ToUInt16(data, startIndex);
            startIndex += 2;
            return result;
        }

        public static int ToInt32(byte[] data, ref int startIndex)
        {
            int result = BitConverter.ToInt32(data, startIndex);
            startIndex += 4;
            return result;
        }

        public static uint ToUInt32(byte[] data, ref int startIndex)
        {
            uint result = BitConverter.ToUInt32(data, startIndex);
            startIndex += 4;
            return result;
        }

        public static long ToInt64(byte[] data, ref int startIndex)
        {
            long result = BitConverter.ToInt64(data, startIndex);
            startIndex += 8;
            return result;
        }

        public static ulong ToUInt64(byte[] data, ref int startIndex)
        {
            ulong result = BitConverter.ToUInt64(data, startIndex);
            startIndex += 8;
            return result;
        }

        public static float ToSingle(byte[] data, ref int startIndex)
        {
            float result = BitConverter.ToSingle(data, startIndex);
            startIndex += 4;
            return result;
        }

        public static double ToDouble(byte[] data, ref int startIndex)
        {
            double result = BitConverter.ToDouble(data, startIndex);
            startIndex += 8;
            return result;
        }

        public static char ToChar(byte[] data, ref int startIndex)
        {
            char result = BitConverter.ToChar(data, startIndex);
            startIndex += 2;
            return result;
        }

        public static bool ToBoolean(byte[] data, ref int startIndex)
        {
            // Converts the integer value to boolean.
            return ToInt8(data, ref startIndex) == 1;
        }

        public static string ToString(byte[] data, ref int startIndex)
        {
            // Gets the byte count of the string.
            int byteCount = ToInt32(data, ref startIndex);

            if (byteCount > 0)
            {
                // Reads the string from the byte array.
                string result = Encoding.Unicode.GetString(data, startIndex, byteCount);
                startIndex += byteCount;

                return result;
            }

            // Returns an empty string.
            return "";
        }

        public static T ToEnum<T>(byte[] data, ref int startIndex)
        {
            // Gets the enum's value as an integer.
            int value = ToInt32(data, ref startIndex);

            // Converts the integer value to an enum object of the given type.
            return (T)Enum.ToObject(typeof(T), value);
        }

        public static T[] ToArray<T>(byte[] data, ref int startIndex)
        {
            // Gets the array's length.
            int length = ToInt32(data, ref startIndex);

            if (length > 0)
            {
                // The type of each element in the array.
                Type element = typeof(T);

                // Creates an array instance.
                Array result = Array.CreateInstance(element, length);

                for (int i = 0; i < length; i++)
                {
                    // Reads an element from the byte array.
                    object value = ToObject(element, data, ref startIndex);

                    // Sets the element in the array.
                    result.SetValue(value, i);
                }

                // Converts the array object to an array of the given type.
                return (T[])result;
            }

            // The array is empty, so null is returned.
            return null;
        }

        public static Array ToArray(Type ArrayType, byte[] data, ref int startIndex)
        {
            Type elementType = ArrayType.GetElementType();
            int Rank = ArrayType.GetArrayRank();
            List<int> sizeList = new List<int>();
            for (int i = 0; i < Rank; i++)
            {
                sizeList.Add(ToInt32(data, ref startIndex));
            }
            int[] Sizes = sizeList.ToArray();
            Array array = Array.CreateInstance(elementType, Sizes);
            SetArrayValuesRecursively(array, elementType, Rank, Sizes, 0, new int[Rank], data, ref startIndex);
            return array;
        }

        public static IDictionary ToDictionary(Type DictionaryType, byte[] data, ref int startIndex)
        {
            IDictionary d = (IDictionary)Activator.CreateInstance(DictionaryType);
            int count = ToInt32(data, ref startIndex);
            Type[] types = DictionaryType.GetGenericArguments();
            for (int i = 0; i < count; i++)
            {
                d.Add(ToObject(types[0], data, ref startIndex), ToObject(types[1], data, ref startIndex));
            }
            return d;
        }

        public static IList ToList(Type ListType, byte[] data, ref int startIndex)
        {
            IList list = (IList)Activator.CreateInstance(ListType);
            int count = ToInt32(data, ref startIndex);
            Type[] type = ListType.GetGenericArguments();
            for(int i = 0; i < count; i++)
            {
                list.Add(ToObject(type[0], data, ref startIndex));
            }
            return list;
        }
        #endregion

        #region Generic

        public static byte[] GetBytes(object value)
        {
            // The object parameter cannot be null.
            if (value == null)
                throw new ArgumentNullException("value");

            // Gets the object's type.
            Type type = value.GetType();

            if (type == typeof(byte)) return GetBytes((byte)value);
            if (type == typeof(sbyte)) return GetBytes((sbyte)value);
            if (type == typeof(short)) return GetBytes((short)value);
            if (type == typeof(ushort)) return GetBytes((ushort)value);
            if (type == typeof(int)) return GetBytes((int)value);
            if (type == typeof(uint)) return GetBytes((uint)value);
            if (type == typeof(long)) return GetBytes((long)value);
            if (type == typeof(ulong)) return GetBytes((ulong)value);
            if (type == typeof(float)) return GetBytes((float)value);
            if (type == typeof(double)) return GetBytes((double)value);
            if (type == typeof(char)) return GetBytes((char)value);
            if (type == typeof(bool)) return GetBytes((bool)value ? ((byte)1) : ((byte)0));
            if (type == typeof(string)) return GetBytes((string)value);
            if (type.IsEnum) return GetBytes((int)value);
            if (type.IsArray) return GetBytes((Array)value);
            if (typeof(IList).IsAssignableFrom(type)) return GetBytes((IList)value);
            if (typeof(IDictionary).IsAssignableFrom(type)) return GetBytes((IDictionary)value);
            if ((type.IsValueType && !type.IsPrimitive) || (type.IsClass && type.IsSerializable)) return GetStructBytes(value);
            if (type.IsClass) throw new Exception("Unserializable classes are not supported (except strings and arrays of supported types).");

            return null;
        }

        public static object ToObject(Type type, byte[] data, ref int startIndex)
        {
            if (type == typeof(byte)) return ToInt8(data, ref startIndex);
            if (type == typeof(sbyte)) return ToUInt8(data, ref startIndex);
            if (type == typeof(short)) return ToInt16(data, ref startIndex);
            if (type == typeof(ushort)) return ToUInt16(data, ref startIndex);
            if (type == typeof(int)) return ToInt32(data, ref startIndex);
            if (type == typeof(uint)) return ToUInt32(data, ref startIndex);
            if (type == typeof(long)) return ToInt64(data, ref startIndex);
            if (type == typeof(ulong)) return ToUInt64(data, ref startIndex);
            if (type == typeof(float)) return ToSingle(data, ref startIndex);
            if (type == typeof(double)) return ToDouble(data, ref startIndex);
            if (type == typeof(char)) return ToChar(data, ref startIndex);
            if (type == typeof(bool)) return ToBoolean(data, ref startIndex);
            if (type == typeof(string)) return ToString(data, ref startIndex);
            if (type.IsEnum) return ToInt32(data, ref startIndex);
            if (type.IsArray) return ToArray(type, data, ref startIndex);
            if (typeof(IList).IsAssignableFrom(type)) return ToList(type, data, ref startIndex);
            if (typeof(IDictionary).IsAssignableFrom(type)) return ToDictionary(type, data, ref startIndex);
            if ((type.IsValueType && !type.IsPrimitive) || (type.IsClass && type.IsSerializable)) return ToStructObject(type, data, ref startIndex);
            if (type.IsClass) throw new Exception("Classes are not supported (except strings and arrays of supported types).");

            return null;
        }

        public static T ToObject<T>(byte[] data, ref int startIndex)
        {
            Type type = typeof(T);
            object result = null;

            if (type == typeof(byte)) result = ToInt8(data, ref startIndex);
            if (type == typeof(sbyte)) result = ToUInt8(data, ref startIndex);
            if (type == typeof(short)) result = ToInt16(data, ref startIndex);
            if (type == typeof(ushort)) result = ToUInt16(data, ref startIndex);
            if (type == typeof(int)) result = ToInt32(data, ref startIndex);
            if (type == typeof(uint)) result = ToUInt32(data, ref startIndex);
            if (type == typeof(long)) result = ToInt64(data, ref startIndex);
            if (type == typeof(ulong)) result = ToUInt64(data, ref startIndex);
            if (type == typeof(float)) result = ToSingle(data, ref startIndex);
            if (type == typeof(double)) result = ToDouble(data, ref startIndex);
            if (type == typeof(char)) result = ToChar(data, ref startIndex);
            if (type == typeof(bool)) result = ToBoolean(data, ref startIndex);
            if (type == typeof(string)) result = ToString(data, ref startIndex);
            if (type.IsEnum) result = ToInt32(data, ref startIndex);
            if ((type.IsValueType && !type.IsPrimitive) || (type.IsClass && type.IsSerializable)) result = ToStructObject<T>(data, ref startIndex);
            if (type.IsClass) throw new Exception("Classes are not supported (except strings and arrays of supported types).");

            // Converts the result object to the given type.
            return (T)Convert.ChangeType(result, type);
        }

        #region Structs

        private static byte[] GetStructBytes(object structObj)
        {
            // Gets the object's type.
            Type type = structObj.GetType();

            // Gets all the fields associated with this type.
            IEnumerable<FieldInfo> fields = type.GetFields();

            // Gets only the fields that are not constant.
            fields = fields.Where(x => !x.IsLiteral);

            List<byte> data = new List<byte>();

            foreach (FieldInfo field in fields)
            {
                // Converts the field's value to bytes.
                data.AddRange(GetBytes(field.GetValue(structObj)));
            }

            return data.ToArray();
        }

        private static object ToStructObject(Type type, byte[] data, ref int startIndex)
        {
            // Gets all the fields associated with this type.
            IEnumerable<FieldInfo> fields = type.GetFields();

            // Gets only the fields that are not constant.
            fields = fields.Where(x => !x.IsLiteral);

            // Creates an instance of the struct.
            object result = Activator.CreateInstance(type);

            foreach (FieldInfo field in fields)
            {
                // Reads the field's value from the byte array.
                object fieldObject = ToObject(field.FieldType, data, ref startIndex);

                // Sets the field's value in the result struct.
                field.SetValue(result, fieldObject);
            }

            return result;
        }

        private static T ToStructObject<T>(byte[] data, ref int startIndex)
        {
            // Gets the struct's type.
            Type type = typeof(T);

            // Gets all the fields associated with this type.
            IEnumerable<FieldInfo> fields = type.GetFields();

            // Gets only the fields that are not constant.
            fields = fields.Where(x => !x.IsLiteral);

            // Creates an instance of the struct.
            object result = Activator.CreateInstance(type);

            foreach (FieldInfo field in fields)
            {
                // Reads the field's value from the byte array.
                object fieldObject = ToObject(field.FieldType, data, ref startIndex);

                // Sets the field's value in the result struct.
                field.SetValue(result, fieldObject);
            }

            // Converts the result struct object to the given type.
            return (T)result;
        }

        #endregion

        #endregion

        #region Array
        /// <summary>
        /// Recursively parse an array, convert its data, and add it to the given <paramref name="data"/> List[byte]. 
        /// </summary>
        /// <param name="array">The array to read. </param>
        /// <param name="Rank">The rank (number of dimensions) of the array. </param>
        /// <param name="Sizes">Each element in this array should contain the size of the array at this dimention. Should have (<paramref name="Rank"/>) elements. </param>
        /// <param name="CurrentRank">The current rank of the array. Should be initialized to 0. </param>
        /// <param name="currentIndices">the current indices. Should be initialized to a new List[int]. </param>
        /// <param name="data">The List[byte] into which to save the data array. </param>
        private static void GetArrayValuesRecursively(Array array, int Rank, int[] Sizes, int CurrentRank, int[] currentIndices, List<byte> data)
        {
            int lengthAtCurrentRank = Sizes[CurrentRank];
            //copy list of indices to keep it unchanged
            if (Rank == CurrentRank + 1)
            {
                for (int i = 0; i < lengthAtCurrentRank; i++) // if this is the final dimension over which to loop
                {
                    currentIndices[CurrentRank] = i;
                    data.AddRange(GetBytes(array.GetValue(currentIndices)));
                }
            }
            else
            {
                //loop recursively over all sub-arrays in higher dimensions. 
                for (int i = 0; i < lengthAtCurrentRank; i++)
                {
                    currentIndices[CurrentRank] = i;
                    GetArrayValuesRecursively(array, Rank, Sizes, CurrentRank + 1, currentIndices, data);
                }
            }
        }

        /// <summary>
        /// Recursively parse an array, convert its data, and add it to the given <paramref name="data"/> List[byte]. 
        /// </summary>
        /// <param name="array">The array to read. </param>
        /// <param name="ElementType">The type of the elements in the array. </param>
        /// <param name="Rank">The rank (number of dimensions) of the array. </param>
        /// <param name="Sizes">Each element in this array should contain the size of the array at this dimention. Should have (<paramref name="Rank"/>) elements. </param>
        /// <param name="CurrentRank">The current rank of the array. Should be initialized to 0. </param>
        /// <param name="currentIndices">The current indices. Should be initialized to a new int[] of size (<paramref name="Rank"/>). </param>
        /// <param name="data">The List[byte] into which to save the data array. </param>
        /// <param name="startIndex">The starting index of the array data in the data array. </param> 
        private static void SetArrayValuesRecursively(Array array, Type ElementType, int Rank, int[] Sizes, int CurrentRank, int[] currentIndices, byte[] data, ref int startIndex)
        {
            int lengthAtCurrentRank = Sizes[CurrentRank];
            //copy list of indices to keep it unchanged
            if (Rank == CurrentRank + 1)
            {
                for (int i = 0; i < lengthAtCurrentRank; i++) // if this is the final dimension over which to loop
                {
                    currentIndices[CurrentRank] = i;
                    array.SetValue(ToObject(ElementType, data, ref startIndex), currentIndices);
                }
            }
            else
            {
                //loop recursively over all sub-arrays in higher dimensions. 
                for (int i = 0; i < lengthAtCurrentRank; i++)
                {
                    currentIndices[CurrentRank] = i;
                    SetArrayValuesRecursively(array, ElementType, Rank, Sizes, CurrentRank + 1, currentIndices, data, ref startIndex);
                }
            }
        }

        #endregion
    }
}