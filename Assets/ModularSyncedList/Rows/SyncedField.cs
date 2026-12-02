using System;
using System.Reflection;

namespace ModularSyncedList
{
    // A typed handle to one synced field of a row class (concept.md section 4, "Fields").
    // A list implementation declares each one once, in a static class:
    //
    //   public static class DetectionFields
    //   {
    //       public static readonly SyncedField<DetectionRowData, bool> IsPinned =
    //           SyncedField<DetectionRowData, bool>.Find(nameof(DetectionRowData.IsPinned));
    //   }
    //
    // The handle carries the row type and the value type, so using it with the wrong list
    // or a value of the wrong type doesn't compile.
    // It has no public way to write a value: changes go through the list's SetValue.
    public sealed class SyncedField<TRow, TValue> where TRow : class
    {
        // The name identifies the field in messages, lookups and overrides.
        public string Name { get; private set; }

        internal FieldInfo Info { get; private set; }

        private SyncedField(FieldInfo info)
        {
            Name = info.Name;
            Info = info;
        }

        // Finds a field by name. Throws if the row class has no such synced field,
        // or if its type isn't exactly TValue.
        public static SyncedField<TRow, TValue> Find(string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            FieldInfo info;
            if (!RowFields.ForType(typeof(TRow)).ByName.TryGetValue(name, out info))
            {
                throw new InvalidOperationException(
                    "Row class " + typeof(TRow).Name + " has no synced field named '" + name + "'. "
                    + "A synced field is public, not static and not marked [NotSynced].");
            }

            if (info.FieldType != typeof(TValue))
            {
                throw new InvalidOperationException(
                    typeof(TRow).Name + "." + name + " is a " + info.FieldType.Name
                    + ", not a " + typeof(TValue).Name + ".");
            }

            return new SyncedField<TRow, TValue>(info);
        }

        internal TValue GetValue(TRow row)
        {
            return (TValue)Info.GetValue(row);
        }

        // Module-only: the caller must keep lookups and order correct.
        internal void SetValue(TRow row, TValue value)
        {
            Info.SetValue(row, value);
        }

        public override string ToString()
        {
            return typeof(TRow).Name + "." + Name;
        }
    }
}
