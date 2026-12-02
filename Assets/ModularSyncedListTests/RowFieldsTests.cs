using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace ModularSyncedList.Tests
{
    // Tests for the fields topic (concept.md section 4, "Fields"): the cached scan of a row class.
    public class RowFieldsTests
    {
        // A test row. Fields are declared out of name order on purpose.
        private class TestRow
        {
            public bool IsPinned;
            public float Distance;
            public int EntityId;

            [NotSynced]
            public float LocalAnimation;          // excluded by the attribute

            public static int SharedCounter;      // static: not a row field
            private int hiddenValue;              // private: not synced
            public string Label { get; set; }     // a property, not a field: not synced

            public int GetHiddenValue()
            {
                return hiddenValue;
            }
        }

        // A row class without a public parameterless constructor.
        private class RowWithoutEmptyConstructor
        {
            public int EntityId;

            public RowWithoutEmptyConstructor(int entityId)
            {
                EntityId = entityId;
            }
        }

        // Reflection runs once per row type: asking twice returns the same cached object.
        [Test]
        public void ForType_SameRowTypeTwice_ReturnsSameCache()
        {
            RowFields first = RowFields.ForType(typeof(TestRow));
            RowFields second = RowFields.ForType(typeof(TestRow));

            Assert.AreSame(first, second);
        }

        // Every public instance field is synced, except [NotSynced] (decided Dec 1, 2026: option (a)).
        [Test]
        public void ByName_HoldsEveryPublicInstanceField_ExceptNotSynced()
        {
            RowFields fields = RowFields.ForType(typeof(TestRow));

            CollectionAssert.AreEquivalent(
                new[] { "Distance", "EntityId", "IsPinned" },
                fields.ByName.Keys);
        }

        // RowsAdded writes values without names, so server and clients must agree on one order.
        // GetFields doesn't promise an order, so the module sorts by name.
        [Test]
        public void InOrder_IsSortedByName()
        {
            RowFields fields = RowFields.ForType(typeof(TestRow));

            List<string> names = new List<string>();
            foreach (FieldInfo field in fields.InOrder)
            {
                names.Add(field.Name);
            }

            CollectionAssert.AreEqual(new[] { "Distance", "EntityId", "IsPinned" }, names);
        }

        // The cached FieldInfo is the real field: it reads and writes a row.
        [Test]
        public void ByName_FieldInfo_ReadsAndWritesTheRow()
        {
            RowFields fields = RowFields.ForType(typeof(TestRow));
            TestRow row = new TestRow();

            fields.ByName["Distance"].SetValue(row, 120.5f);

            Assert.AreEqual(120.5f, row.Distance);
            Assert.AreEqual(120.5f, fields.ByName["Distance"].GetValue(row));
        }

        // The module creates rows from a full send with new TRow(), so it needs a public
        // parameterless constructor. Missing one throws at startup, not on the first full send.
        [Test]
        public void ForType_RowWithoutParameterlessConstructor_Throws()
        {
            Assert.Throws<InvalidOperationException>(() =>
            {
                RowFields.ForType(typeof(RowWithoutEmptyConstructor));
            });
        }
    }
}
