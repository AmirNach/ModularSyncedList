using System;

namespace ModularSyncedList
{
    // Every public instance field of a row class is synced (concept.md section 4, "Fields").
    // Mark a field [NotSynced] to keep it out: it is never sent and never compared.
    //
    //   public class DetectionRowData
    //   {
    //       public float Distance;          // synced
    //       [NotSynced]
    //       public float LocalAnimation;    // not synced
    //   }
    [AttributeUsage(AttributeTargets.Field)]
    public class NotSyncedAttribute : Attribute
    {
    }
}
