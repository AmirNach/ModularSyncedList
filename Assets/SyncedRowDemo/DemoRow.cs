using System;

namespace ModularSyncedList.Demo
{
    [Serializable]
    public class DemoRow
    {
        // Synced: the server's value reaches every client.
        public string Name = "Truck";
        public float Distance = 50f;
        public bool IsPinned;

        // Not synced: everyone keeps their own value.
        [NotSynced]
        public float LocalZoom = 10f;
        [NotSynced]
        public string LocalNote = "my note";
    }
}
