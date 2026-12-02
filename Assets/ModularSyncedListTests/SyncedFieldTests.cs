using System;
using System.Reflection;
using NUnit.Framework;

namespace ModularSyncedList.Tests
{
    // Tests for the fields topic (concept.md section 4, "Fields"): the typed field handle.
    public class SyncedFieldTests
    {
        private enum Source
        {
            Radar,
            Camera
        }

        private class TestRow
        {
            public bool IsPinned;
            public float Distance;
            public string Label;
            public Source Source;

            [NotSynced]
            public float LocalAnimation;

            public static float SharedCounter;
            public float Property { get; set; }
        }

        private class RowWithoutEmptyConstructor
        {
            public int EntityId;

            public RowWithoutEmptyConstructor(int entityId)
            {
                EntityId = entityId;
            }
        }

        [Test]
        public void Find_KnownField_HoldsItsNameAndCachedFieldInfo()
        {
            SyncedField<TestRow, bool> handle = SyncedField<TestRow, bool>.Find(nameof(TestRow.IsPinned));

            Assert.AreEqual("IsPinned", handle.Name);
            Assert.AreSame(RowFields.ForType(typeof(TestRow)).ByName["IsPinned"], handle.Info);
            Assert.AreEqual("TestRow.IsPinned", handle.ToString());
        }

        [Test]
        public void Handle_ReadsAndWritesTheRow()
        {
            SyncedField<TestRow, float> distance = SyncedField<TestRow, float>.Find(nameof(TestRow.Distance));
            SyncedField<TestRow, string> label = SyncedField<TestRow, string>.Find(nameof(TestRow.Label));
            SyncedField<TestRow, Source> source = SyncedField<TestRow, Source>.Find(nameof(TestRow.Source));
            TestRow row = new TestRow();

            Assert.IsNull(label.GetValue(row));

            distance.SetValue(row, 120.5f);
            label.SetValue(row, "Truck");
            source.SetValue(row, Source.Camera);

            Assert.AreEqual(120.5f, row.Distance);
            Assert.AreEqual("Truck", row.Label);
            Assert.AreEqual(Source.Camera, row.Source);
            Assert.AreEqual(120.5f, distance.GetValue(row));
            Assert.AreEqual("Truck", label.GetValue(row));
            Assert.AreEqual(Source.Camera, source.GetValue(row));
        }

        [TestCase("Missing")]
        [TestCase("LocalAnimation")]
        [TestCase("SharedCounter")]
        [TestCase("Property")]
        [TestCase("")]
        public void Find_NotASyncedField_Throws(string name)
        {
            Assert.Throws<InvalidOperationException>(() => SyncedField<TestRow, float>.Find(name));
        }

        [Test]
        public void Find_NullName_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => SyncedField<TestRow, bool>.Find(null));
        }

        // Exact type only: an int handle on an enum field, or an object handle on a string field, is refused.
        [Test]
        public void Find_WrongValueType_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => SyncedField<TestRow, float>.Find(nameof(TestRow.IsPinned)));
            Assert.Throws<InvalidOperationException>(() => SyncedField<TestRow, int>.Find(nameof(TestRow.Source)));
            Assert.Throws<InvalidOperationException>(() => SyncedField<TestRow, object>.Find(nameof(TestRow.Label)));
        }

        [Test]
        public void Find_RowWithoutParameterlessConstructor_Throws()
        {
            Assert.Throws<InvalidOperationException>(
                () => SyncedField<RowWithoutEmptyConstructor, int>.Find(nameof(RowWithoutEmptyConstructor.EntityId)));
        }

        // Values change only through the list, so lookups and order stay correct.
        [Test]
        public void Handle_HasNoPublicWayToWriteAValue()
        {
            Type type = typeof(SyncedField<TestRow, bool>);

            Assert.IsNull(type.GetMethod("SetValue", BindingFlags.Public | BindingFlags.Instance));
            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                Assert.IsNull(property.GetSetMethod(), property.Name + " has a public setter.");
                Assert.AreNotEqual(typeof(FieldInfo), property.PropertyType);
            }
        }
    }
}
