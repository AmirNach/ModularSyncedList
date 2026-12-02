using System;
using System.Collections.Generic;
using System.Reflection;

namespace ModularSyncedList
{
    // The synced fields of one row class, found with reflection once and cached
    // (concept.md section 4, "Fields"). Everything that reads, writes or sends a row field uses it.
    //
    // Example, for DetectionRowData { bool IsPinned; float Distance; int EntityId; }:
    //   ByName:  "Distance" → FieldInfo, "EntityId" → FieldInfo, "IsPinned" → FieldInfo
    //   InOrder: Distance, EntityId, IsPinned   (sorted by name; RowsAdded writes values in this order)
    internal class RowFields
    {
        // One entry per row type, filled the first time that type is asked for.
        private static readonly Dictionary<Type, RowFields> cacheByRowType = new Dictionary<Type, RowFields>();

        private readonly Dictionary<string, FieldInfo> fieldsByName;
        private readonly List<FieldInfo> fieldsInOrder;

        public Type RowType { get; private set; }

        // Field name → its FieldInfo, e.g. "IsPinned" → the IsPinned field.
        public IReadOnlyDictionary<string, FieldInfo> ByName
        {
            get { return fieldsByName; }
        }

        // The same fields sorted by name. Server and clients get the same order,
        // because reflection's GetFields doesn't promise one.
        public IReadOnlyList<FieldInfo> InOrder
        {
            get { return fieldsInOrder; }
        }

        private RowFields(Type rowType, List<FieldInfo> sortedFields)
        {
            RowType = rowType;
            fieldsInOrder = sortedFields;
            fieldsByName = new Dictionary<string, FieldInfo>();
            foreach (FieldInfo field in sortedFields)
            {
                fieldsByName.Add(field.Name, field);
            }
        }

        // Returns the cached fields of a row class, scanning it the first time.
        // Throws if the row class has no public parameterless constructor,
        // because the module creates rows from a full send with new TRow().
        public static RowFields ForType(Type rowType)
        {
            if (rowType == null)
            {
                throw new ArgumentNullException(nameof(rowType));
            }

            RowFields cached;
            if (cacheByRowType.TryGetValue(rowType, out cached))
            {
                return cached;
            }

            if (rowType.GetConstructor(Type.EmptyTypes) == null)
            {
                throw new InvalidOperationException(
                    "Row class " + rowType.Name + " needs a public parameterless constructor, "
                    + "so the module can create its rows from a full send.");
            }

            List<FieldInfo> syncedFields = new List<FieldInfo>();
            foreach (FieldInfo field in rowType.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.IsDefined(typeof(NotSyncedAttribute), true))
                {
                    continue;
                }
                syncedFields.Add(field);
            }
            syncedFields.Sort(compareByName);

            RowFields scanned = new RowFields(rowType, syncedFields);
            cacheByRowType.Add(rowType, scanned);
            return scanned;
        }

        // Ordinal, so the order is the same on every machine whatever its culture settings.
        private static int compareByName(FieldInfo first, FieldInfo second)
        {
            return string.CompareOrdinal(first.Name, second.Name);
        }
    }
}
