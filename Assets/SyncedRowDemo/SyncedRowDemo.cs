using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ModularSyncedList.Demo
{
    // One row on a server and on two clients, all in one scene. Press Play and change values.
    // Rows can also be edited in the inspector while playing.
    //
    // Real module code: [NotSynced], RowFields, SyncedField, ValueSerializers and the transport interfaces.
    // Demo stand-ins: the network, the messages and the sending (the list classes aren't built yet).
    public class SyncedRowDemo : MonoBehaviour
    {
        // Real field handles, as a list implementation declares them.
        private static readonly SyncedField<DemoRow, string> nameField =
            SyncedField<DemoRow, string>.Find(nameof(DemoRow.Name));
        private static readonly SyncedField<DemoRow, float> distanceField =
            SyncedField<DemoRow, float>.Find(nameof(DemoRow.Distance));
        private static readonly SyncedField<DemoRow, bool> pinnedField =
            SyncedField<DemoRow, bool>.Find(nameof(DemoRow.IsPinned));

        private const float ScreenWidth = 1000f;
        private const float ColumnWidth = 190f;

        [SerializeField] private DemoRow serverRow = new DemoRow();
        [SerializeField] private DemoRow clientRowA = new DemoRow();
        [SerializeField] private DemoRow clientRowB = new DemoRow();

        private readonly DemoNetwork network = new DemoNetwork();
        private readonly DemoRow lastSent = new DemoRow();
        private readonly List<int> connections = new List<int>();

        public bool CheckPassed { get; private set; }
        public string CheckResult { get; private set; }

        private void Start()
        {
            ValueSerializers.CheckRowType(typeof(DemoRow));

            // A client that connects gets all synced values.
            network.Connected += id =>
            {
                connections.Add(id);
                network.Send(id, DemoRowBytes.WriteChanges(serverRow, lastSent, true));
            };

            addClient(clientRowA);
            addClient(clientRowB);
            sync();
            RunCheck();
        }

        private void Update()
        {
            sync();
        }

        private void addClient(DemoRow row)
        {
            DemoClientTransport client = new DemoClientTransport();
            client.DataReceived += data => DemoRowBytes.Apply(data, row);
            network.Connect(client);
        }

        // Sends the server's changes to every client.
        private void sync()
        {
            byte[] changes = DemoRowBytes.WriteChanges(serverRow, lastSent, false);
            if (changes != null)
            {
                foreach (int id in connections)
                {
                    network.Send(id, changes);
                }
            }
            network.DeliverAll();
        }

        // Changes every field, checks who got it, then puts the old values back.
        public void RunCheck()
        {
            DemoRow oldServer = copyOf(serverRow);
            DemoRow oldA = copyOf(clientRowA);
            DemoRow oldB = copyOf(clientRowB);
            List<string> problems = new List<string>();

            nameField.SetValue(serverRow, oldServer.Name + " (check)");
            distanceField.SetValue(serverRow, oldServer.Distance + 1f);
            pinnedField.SetValue(serverRow, !oldServer.IsPinned);
            serverRow.LocalZoom = oldServer.LocalZoom + 1f;
            serverRow.LocalNote = oldServer.LocalNote + " (server check)";
            clientRowA.LocalZoom = oldA.LocalZoom + 2f;
            clientRowA.LocalNote = oldA.LocalNote + " (A check)";
            DemoRow changedServer = copyOf(serverRow);
            DemoRow changedA = copyOf(clientRowA);
            sync();

            foreach (DemoRow client in new[] { clientRowA, clientRowB })
            {
                string who = client == clientRowA ? "Client A" : "Client B";
                expect(client.Name == changedServer.Name, who + " didn't get Name", problems);
                expect(client.Distance == changedServer.Distance, who + " didn't get Distance", problems);
                expect(client.IsPinned == changedServer.IsPinned, who + " didn't get IsPinned", problems);
            }
            expect(sameLocal(serverRow, changedServer), "The server's unsynced values were changed", problems);
            expect(sameLocal(clientRowA, changedA), "Client A's unsynced values were changed", problems);
            expect(sameLocal(clientRowB, oldB), "Client B's unsynced values were changed", problems);

            copyInto(oldServer, serverRow);
            copyInto(oldA, clientRowA);
            copyInto(oldB, clientRowB);
            sync();

            CheckPassed = problems.Count == 0;
            CheckResult = CheckPassed
                ? "PASSED: synced fields reached both clients, unsynced fields stayed local."
                : "FAILED: " + string.Join(", ", problems.ToArray());
            if (CheckPassed)
            {
                Debug.Log("Synced row check " + CheckResult);
            }
            else
            {
                Debug.LogError("Synced row check " + CheckResult);
            }
        }

        private static void expect(bool isRight, string problem, List<string> problems)
        {
            if (!isRight)
            {
                problems.Add(problem);
            }
        }

        private static bool sameLocal(DemoRow first, DemoRow second)
        {
            return first.LocalZoom == second.LocalZoom && first.LocalNote == second.LocalNote;
        }

        private static DemoRow copyOf(DemoRow row)
        {
            DemoRow copy = new DemoRow();
            copyInto(row, copy);
            return copy;
        }

        private static void copyInto(DemoRow from, DemoRow to)
        {
            foreach (FieldInfo field in allFields())
            {
                field.SetValue(to, field.GetValue(from));
            }
        }

        private static FieldInfo[] allFields()
        {
            return typeof(DemoRow).GetFields(BindingFlags.Public | BindingFlags.Instance);
        }

        private void OnGUI()
        {
            GUI.color = new Color(0.1f, 0.1f, 0.12f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float scale = Mathf.Min(Screen.width / ScreenWidth, Screen.height / 420f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            GUILayout.BeginArea(new Rect(20f, 15f, ScreenWidth - 40f, 400f));
            GUILayout.Label("Change a value on the server. Synced fields reach the clients; unsynced fields don't.");
            GUILayout.Space(10f);

            GUILayout.BeginHorizontal();
            drawCell("FIELD");
            drawCell("TYPE");
            drawCell("SERVER");
            drawCell("CLIENT A");
            drawCell("CLIENT B");
            GUILayout.EndHorizontal();

            foreach (FieldInfo field in allFields())
            {
                bool isSynced = RowFields.ForType(typeof(DemoRow)).ByName.ContainsKey(field.Name);

                GUI.contentColor = isSynced ? Color.green : Color.yellow;
                GUILayout.BeginHorizontal(GUILayout.Height(36f));
                drawCell(field.Name);
                drawCell(isSynced ? "synced" : "NOT synced");
                GUI.contentColor = Color.white;
                drawValue(field, serverRow, true);

                // A client can't change a synced value by itself: only the server can.
                drawValue(field, clientRowA, !isSynced);
                drawValue(field, clientRowB, !isSynced);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(15f);
            if (GUILayout.Button("Run the check again", GUILayout.Width(ColumnWidth), GUILayout.Height(30f)))
            {
                RunCheck();
            }
            GUI.contentColor = CheckPassed ? Color.green : Color.red;
            GUILayout.Label(CheckResult);
            GUI.contentColor = Color.white;
            GUILayout.EndArea();
        }

        private static void drawCell(string text)
        {
            GUILayout.Label(text, GUILayout.Width(ColumnWidth));
        }

        private static void drawValue(FieldInfo field, DemoRow row, bool canEdit)
        {
            object value = field.GetValue(row);
            GUILayout.BeginHorizontal(GUILayout.Width(ColumnWidth));
            if (!canEdit)
            {
                GUILayout.Label(value is float ? ((float)value).ToString("0.0") : value.ToString());
            }
            else if (value is bool)
            {
                field.SetValue(row, GUILayout.Toggle((bool)value, value.ToString()));
            }
            else if (value is float)
            {
                field.SetValue(row, GUILayout.HorizontalSlider((float)value, 0f, 100f, GUILayout.Width(120f)));
                GUILayout.Label(((float)value).ToString("0.0"));
            }
            else
            {
                field.SetValue(row, GUILayout.TextField((string)value, GUILayout.Width(170f)));
            }
            GUILayout.EndHorizontal();
        }
    }
}
