using System;
using NUnit.Framework;
using UnityEngine;

namespace ModularSyncedList.Tests
{
    // Tests for the values-as-bytes topic (concept.md section 4, "Field values as bytes").
    public class ValueSerializersTests
    {
        private enum Source
        {
            Unknown = -1,
            Radar = 0,
            Camera = 7
        }

        private enum SmallSource : byte
        {
            Last = 255
        }

        private enum BigSource : long
        {
            Huge = long.MaxValue
        }

        private struct Point
        {
            public int X;
            public string Label;
        }

        private class PointSerializer : IValueSerializer<Point>
        {
            public void Write(PayloadWriter writer, Point value)
            {
                writer.WriteInt(value.X);
                writer.WriteString(value.Label);
            }

            public Point Read(PayloadReader reader)
            {
                return new Point { X = reader.ReadInt(), Label = reader.ReadString() };
            }
        }

        private class OtherPointSerializer : PointSerializer
        {
        }

        private class IntSerializer : IValueSerializer<int>
        {
            public void Write(PayloadWriter writer, int value)
            {
            }

            public int Read(PayloadReader reader)
            {
                return 0;
            }
        }

        private class GoodRow
        {
            public bool IsPinned;
            public string Name;
            public Vector3 Position;
            public Source Source;

            [NotSynced]
            public DateTime LocalTime;    // not synced, so it doesn't need a serializer
        }

        private class BadRow
        {
            public DateTime Time;
        }

        private class BigEnumRow
        {
            public BigSource Source;
        }

        private static object writeAndRead(Type type, object value)
        {
            PayloadWriter writer = new PayloadWriter();
            ValueSerializers.Write(writer, type, value);
            PayloadReader reader = new PayloadReader(writer.ToArray());
            object result = ValueSerializers.Read(reader, type);
            Assert.IsTrue(reader.IsAtEnd, "Not everything that was written was read: " + type.Name);
            return result;
        }

        [Test]
        public void BuiltInTypes_AreReadBackTheSame()
        {
            object[] values =
            {
                true, false, 0, int.MinValue, int.MaxValue, long.MinValue, long.MaxValue,
                1.5f, float.NaN, float.NegativeInfinity, Math.PI, double.MaxValue,
                "", "Truck", "שלום 🚚", new Vector3(1f, -2.5f, 3f),
                Source.Unknown, Source.Camera, SmallSource.Last
            };

            foreach (object value in values)
            {
                Assert.AreEqual(value, writeAndRead(value.GetType(), value));
            }
        }

        // NetCom's format has no null string.
        [Test]
        public void NullString_IsReadBackAsEmpty()
        {
            Assert.AreEqual("", writeAndRead(typeof(string), null));
        }

        // The bytes are NetCom's: strings are UTF-16 after a 4-byte length.
        [Test]
        public void String_HasNetComsFormat()
        {
            PayloadWriter writer = new PayloadWriter();
            writer.WriteString("A");

            CollectionAssert.AreEqual(new byte[] { 2, 0, 0, 0, 65, 0 }, writer.ToArray());
        }

        [Test]
        public void SeveralValues_AreReadInTheSameOrder()
        {
            PayloadWriter writer = new PayloadWriter();
            writer.WriteByte(9);
            writer.WriteString("IsPinned");
            writer.WriteBool(true);
            writer.WriteLong(5L);
            writer.WriteDouble(0.5);

            PayloadReader reader = new PayloadReader(writer.ToArray());
            Assert.AreEqual(9, reader.ReadByte());
            Assert.AreEqual("IsPinned", reader.ReadString());
            Assert.IsTrue(reader.ReadBool());
            Assert.AreEqual(5L, reader.ReadLong());
            Assert.AreEqual(0.5, reader.ReadDouble());
            Assert.IsTrue(reader.IsAtEnd);
        }

        [Test]
        public void CustomType_UsesItsRegisteredSerializer()
        {
            ValueSerializers.Register(new PointSerializer());
            ValueSerializers.Register(new PointSerializer());    // the same class again is fine

            Point point = (Point)writeAndRead(typeof(Point), new Point { X = 4, Label = "here" });

            Assert.AreEqual(4, point.X);
            Assert.AreEqual("here", point.Label);
        }

        [Test]
        public void Register_WrongUse_Throws()
        {
            ValueSerializers.Register(new PointSerializer());

            Assert.Throws<InvalidOperationException>(() => ValueSerializers.Register(new OtherPointSerializer()));
            Assert.Throws<InvalidOperationException>(() => ValueSerializers.Register(new IntSerializer()));
            Assert.Throws<ArgumentNullException>(() => ValueSerializers.Register<Point>(null));
        }

        [Test]
        public void CheckRowType_AllFieldsCanBeSent_Passes()
        {
            Assert.DoesNotThrow(() => ValueSerializers.CheckRowType(typeof(GoodRow)));
        }

        // Found at startup, not when the field is first sent. The error names the field.
        [Test]
        public void CheckRowType_FieldThatCannotBeSent_Throws()
        {
            InvalidOperationException error =
                Assert.Throws<InvalidOperationException>(() => ValueSerializers.CheckRowType(typeof(BadRow)));

            StringAssert.Contains("BadRow.Time", error.Message);
        }

        [Test]
        public void CheckRowType_EnumTooBigForInt_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ValueSerializers.CheckRowType(typeof(BigEnumRow)));
        }

        [Test]
        public void UnknownType_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => writeAndRead(typeof(DateTime), DateTime.MinValue));
        }

        [Test]
        public void Read_MessageCutShort_Throws()
        {
            Assert.Catch(() => new PayloadReader(new byte[0]).ReadByte());
            Assert.Catch(() => new PayloadReader(new byte[] { 1, 2 }).ReadInt());
            Assert.Catch(() => new PayloadReader(new byte[] { 50, 0, 0, 0, 65, 0 }).ReadString());
            Assert.Throws<ArgumentNullException>(() => new PayloadReader(null));
        }
    }
}
