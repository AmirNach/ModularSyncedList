# Modular Synced List: Concept

Last updated: Dec 3, 2026 · Status: design in progress; first code for finalized topics (section 13)

This document is the single source of truth for the Modular Synced List design. Everyone working on the project, people and AI assistants alike, reads it before design or code work and updates it when a decision is made. Sections marked **Open** or **Parked** are not decided; everything else is.

---

## 1. What it is

- A reusable Unity module for server-centric lists. Every project that needs a list (for example a detection queue) builds it on this module, so new lists are quick to develop and behave consistently.
- The server holds the list, and everything passes through it. Outside systems send information only to the server, and clients connect only to the server.
- The server can change row information based on the data it receives, and clients can change it through their actions.
- Clients are not "dumb": each client holds rows as data and can filter, sort and search locally.
- Every client action is either synced through the server (it can affect other clients) or local (it changes only that client). Technically, a synced action is a **request** and a local action is a **declaration** (section 7).
- "Synced" means changes go through the server. It does **not** mean every client always shows the same list; that is one possible configuration.
- The module should support as many cases as we can think of, for example the server sending to only one client, or a client searching only its own rows.

### Name and code layout
- The module's name is **ModularSyncedList**: the folder, the assembly and the namespace.
- The module is **one assembly**, `Assets/ModularSyncedList/ModularSyncedList.asmdef`. It may use `UnityEngine`; its Unity-facing parts (toggle group UI) are in the same assembly.
- **The NetCom adapters (server and client) are in the module assembly**, next to the Routers. In the team project NetCom is its own assembly, so `ModularSyncedList.asmdef` references it directly. The core still talks only to the transport interfaces (section 7, "Transport") and never sees NetCom.
- Each list implementation lives in its own folder outside the module, with its own assembly that references the module (e.g. `Assets/DetectionQueue/DetectionQueue.asmdef`). The module never references a list implementation. No list implementation folder is created yet.
- Tests don't ship with the module. They are a separate Edit Mode test assembly outside the module's folder (`Assets/ModularSyncedListTests/ModularSyncedListTests.asmdef`), so copying `Assets/ModularSyncedList/` into another project brings no tests.
- The test assembly may use the module's `internal` members (`[assembly: InternalsVisibleTo("ModularSyncedListTests")]` in `Assets/ModularSyncedList/AssemblyInfo.cs`). This gives the tests access only; the module still never references the tests.
- **NetCom isn't in this Unity project yet**, so `ModularSyncedList.asmdef` has no NetCom reference for now. It is added when NetCom is (section 12, Open).
- **Folders** (approved Dec 1, 2026):

```
Assets/ModularSyncedList/              ModularSyncedList.asmdef (references NetCom)
  Rows/         row data base, RowFields, [NotSynced], SyncedField handles, internal row key, shared bookkeeping
  Definitions/  SyncedListDefinition<TRow> (the ScriptableObject per list)
  Server/       master list, server Router, input handler
  Client/       local list, client Router, SyncedListClient component
  Messages/     SyncedListMessage envelope, message types, payload writing and reading with Converter
  Transport/    IServerTransport, IClientTransport, the NetCom server and client adapters
  ToggleGroup/  toggle group and its UI
  UI/           optional UI binding: SyncedListView, SyncedRowBindings, SyncedRowView (section 5; added Dec 3, 2026)

Assets/ModularSyncedListTests/         ModularSyncedListTests.asmdef (Edit Mode tests)
  Loopback/     the loopback transport (test-only, so it doesn't ship)
```

**Background:** the team leader's original PRD, Architecture and Features & Tasks documents cover more areas than this document (threading, persistence, several servers, limits, diagnostics, directory and subscriptions). They are a checklist of areas the module will eventually need. Where they differ from this document, this document is the current design.

---

## 2. Terms

| Term | Meaning |
| --- | --- |
| Module | The Modular Synced List code, the same in every project |
| List implementation | One specific list built on the module (e.g. a detection queue, a personal mission queue). It defines its row classes, compare function, conditions and actions |
| Project | The whole application. It may contain several list implementations |
| Row | One item in a list. All rows of one type share a structure, with possibly different values |
| Internal row key | A unique `int` used only by the module to identify a row, unrelated to any row data |
| Input | Something an outside system sends to the server. It may create a row, change rows, or do nothing. It is not a row and is not stored |
| Input handler | The step that matches an input against existing rows and decides: create a row, update matched rows, or ignore. Can run on the server, on a client, or both |
| Field | One public instance field of a row class that the module syncs (e.g. `IsPinned` on `DetectionRowData`). Every public instance field is synced unless marked `[NotSynced]`. The module finds a row type's fields with reflection, once, at startup (`RowFields`) |
| Field handle | A typed handle to one field, `SyncedField<TRow, TValue>` (e.g. `SyncedField<DetectionRowData, bool>` for `IsPinned`), declared once by the list implementation. Module calls that name a field take its handle, so a value of the wrong type, or a handle of another row class, doesn't compile |
| `RowFields` | The module's cached scan of one row class: `ByName` (`Dictionary<string, FieldInfo>`) and `InOrder` (the same fields sorted by name). One per row type, built the first time it's asked for. Module-only (`internal`) |
| Field entry | The module's typed helper for one synced field, `FieldEntry<TRow, TValue>`, built by reflection once at startup for every synced field. It reads or writes the field's value as bytes and calls the typed `SetValue`, so received values are never boxed. Module-only (`internal`) |
| `SyncedListView` / `SyncedRowBindings` | The module's optional UI components: one creates, removes and orders a list's row objects; the other is a per-row table of which field each UI object shows. Display only (section 5, "UI binding") |
| `[NotSynced]` | An attribute a list implementation puts on a public field of a row class to keep it out of syncing (e.g. a client-only animation value) |
| Value serializer | Writes and reads one value type as bytes (`IValueSerializer<T>`). The module has built-ins for common types; a list implementation registers its own for custom types |
| Client declaration | A local client action: done at once by that client only, then reported to the server without waiting. Other clients never perform it. Either **saved** or **unsaved** |
| Client request | A synced client action: it happens only when a perform message arrives, on the clients the server chooses (possibly only the requester) |
| Perform message | The server's message telling clients to carry out an action |
| `RowStore` | The shared bookkeeping of one list: rows by internal row key, lookups, order and `FieldChanged`, the same code on server and client. Never creates a key. Module-only (`internal`), owned by a `MasterList` or a `LocalList` |
| Master list (`MasterList<TRow>`) | The server's list: every row with base values (in its `RowStore`), plus what only the server has: key creation, `keysForNewClients`, the current rule and, at level 2, client reconnection data. The only side that sends changes |
| Local list (`LocalList<TRow>`) | A client's list: its rows with final values (in its `RowStore`), plus the client's own rules and what's shown. Takes keys from the server and sends no changes back |
| Client reconnection data | Per client, on the server: which rows the client holds and its overrides |
| Override | A value one client has differently from the master list, for one field of one row |
| Unsaved view | Client UI state that resets on reconnect (search text, expanded rows) |
| Standing rules | Filters and sorts that keep applying to new rows: **fixed rules** (from the client's setup) and **runtime rules** (set by the user during the run) |
| Saved state | Values that exist only for one client and must survive a reconnect |
| Level 1 / Level 2 | Whether the server keeps nothing per client (1) or keeps client reconnection data (2) |
| Give row / Take row | Working names: the server adds an existing row to a client, or removes it from a client |
| Transport | The two small interfaces the module sends and receives bytes through: `IServerTransport` (addresses connections by connection id) and `IClientTransport` (talks only to the server) |
| Connection id | A new `int` the server transport gives each connection, never reused. It says nothing about who the client is |
| Client id | The module's own `int` for one client, kept across reconnects. The server Router maps each connection id to a client id |
| NetCom | The team's networking library (namespace `NetCom`). The module uses it exactly as it is and never changes it |
| Router | One per process (server or client): owns the NetCom connection and routes each module message to its list. On the server it also owns everything kept per client across lists |
| List definition | A `ScriptableObject` asset that defines one list: its row type, fields, compare function, conditions and actions. Server and clients use the same asset |
| Client action profile | A per-client asset that says, for each action of a list, whether this client sends it as a request or does it as a declaration |
| Action event | The one event other scripts subscribe to, raised for every stage of an action (sent, performed, declared), on client and server |
| Join | A client's message saying it now has a list; the server's join point for that client and list |

---

## 3. Design principles

1. **Support both when both are plausible.** Before asking "can this happen?", ask "could product plausibly ask for this, or could the dev team plausibly need it?" If yes, the module supports it (for example: EntityId unique or shared by several rows).
2. **The server decides who receives what.** Recipients are part of an action's definition on the server, never chosen by the requesting client.
3. **Sharing is decided by actions, not marked on parameters.** A parameter can be local in one action and shared in another. Misconfiguration is the developer's responsibility.
4. **Keep the result for things fixed once done; keep the rule for things that must keep applying to new data.** A stored filter result goes stale as soon as a new row arrives; the rule stays correct.
5. **Order is always derived.** It is the result of running the sort rule over the row data, never a stored list of positions.
6. **Last change wins, and applying the same state twice is harmless.** The server's order decides conflicts, and duplicate messages (e.g. two identical unselects) change nothing.
7. **Identity is never row data.** Rows are identified by the internal row key only.
8. **Per-client data holds differences, never copies.**

---

## 4. Rows and data

### Row data
- Each row type is a plain data class owned by the list implementation (like `DetectionRowData`).
- The module always owns only a row's identity: internal key and row type.
- Other module states (visible, selected/pinned, position) exist only when the list turns on the feature that produces them (top N, toggle group, ordering). A list without top N has no visible state.
- The module never reads row parameters directly. It calls functions the list implementation supplies, such as a compare function for sorting. The score and its scale belong to the list implementation.

### Fields
- **The module reads and writes fields with reflection, cached, inside the module only.** This replaces the earlier "no reflection" decision (Nov 30, 2026). Builds use **Mono**.
- **Why:** the module exists so new lists are quick to build (section 1). Without reflection, every field needed a getter lambda, a setter lambda and a serializer, and the module needed generic plumbing to hold them (`Field<TRow, TValue>`, `IField<TRow>`, `FieldList<TRow>`). Reflection removes all of that, and its cost is too small to matter at our scale.
- **What is cached and what isn't:**
  - **Once, at startup:** the module scans the row class and keeps a `FieldInfo` per field, in a `Dictionary<string, FieldInfo>` per row type. This is the slow part of reflection (about a millisecond for a class with many fields), and it never runs again.
  - **Every time a field is read or written:** `fieldInfo.GetValue(row)` / `fieldInfo.SetValue(row, value)`, roughly 50–150 ns each on Mono, against 1–5 ns for direct code. It runs only when something actually happens, never per frame.
  - Scale check: 500 field changes per second cost about 0.075 ms per second. A full send of 200 rows × 10 fields on join is about 2,000 reads, roughly 0.3 ms, once.
- **Which fields are synced** (decided Dec 2, 2026 by Ariel): every public instance field of the row class, unless marked `[NotSynced]`. Static fields, private fields and properties are never synced. Chosen over "only fields marked `[SyncedField]`": a new list needs no attributes, which keeps lists quick to build (section 1). A forgotten `[NotSynced]` sends too much rather than too little.
  ```csharp
  public class DetectionRowData
  {
      public int EntityId;            // synced
      public float Distance;          // synced
      public bool IsPinned;           // synced
      [NotSynced]
      public float LocalAnimation;    // not synced: client-only
  }
  ```
- **`RowFields.ForType(rowType)`** does the scan once per row type and caches it in a `Dictionary<Type, RowFields>`. `ByName` gives a field's `FieldInfo` by name; `InOrder` gives the fields sorted by name, ordinal, so every machine gets the same order (`RowsAdded` writes values in this order, with no names).
- **Boxing is accepted.** Reading or writing a `bool` or `float` through `FieldInfo` boxes it (about 24 bytes per value). 500 changes per second is about 12 KB of garbage per second, which Unity's GC doesn't notice.
- **Sorting never uses reflection.** The compare function is the list implementation's own code (`a.Distance.CompareTo(b.Distance)`), the hottest path, and reads fields directly.
- **Field handles keep compile-time type safety.** `TRow` is the row class (e.g. `DetectionRowData`); `TValue` is one field's type (e.g. `bool` for `IsPinned`). The list implementation declares one handle per field it uses in code, once, in a static class:
  ```csharp
  public static class DetectionFields
  {
      public static readonly SyncedField<DetectionRowData, bool> IsPinned = SyncedField<DetectionRowData, bool>.Find(nameof(DetectionRowData.IsPinned));
      public static readonly SyncedField<DetectionRowData, float> Distance = SyncedField<DetectionRowData, float>.Find(nameof(DetectionRowData.Distance));
  }
  ```
  - `Find` uses reflection **once, at startup**: it looks up the `FieldInfo` and checks that the field exists and really has type `TValue`. If not, it **throws when the scene starts**, not later when some rare line runs.
  - A handle holds only the field's name, its cached `FieldInfo` and its type.
  - Every use is checked by the compiler, because the handle carries the value type and the row type (row type decided Dec 2, 2026 by Amir, confirmed Dec 3, 2026 by Ariel):
    ```csharp
    list.SetValue(5, DetectionFields.IsPinned, true);    // compiles
    list.SetValue(5, DetectionFields.IsPinned, 3.7f);    // doesn't compile: IsPinned is a SyncedField<DetectionRowData, bool>
    ```
- The handle is used everywhere a field is named: lookups (`AddLookup(DetectionFields.EntityId)`), overrides, `SetValue(key, IsPinned, true)`, `Find(EntityId, 42)`, `FieldChanged`.
- A handle has no public way to write a value. Changes go through the list's `SetValue`, so lookups and order always stay correct.
- **Fields are identified by name only, with no numeric ids.** The name comes from `nameof(...)`, so it is compile-checked. It is what travels in partial updates (e.g. `[row 5] ["IsPinned"] [true]`) and keys per-field storage (lookups, `FieldOverrides`), so messages, logs and the debugger are readable. Cost accepted: messages are about twice the size for small updates.
- Only the list implementation declares fields; the module has no fields of its own. Module code never names a list implementation's types (no `DetectionFields` inside the module); it only uses the handles it is given.
- Every row class needs a public parameterless constructor, so the module can create a row from a full send. `RowFields.ForType` throws an `InvalidOperationException` at startup if it's missing, not on the first full send.
- If profiling ever shows a hot spot, the module can switch its internals (e.g. to delegates) without any list implementation changing, because the public API takes handles and names.

### Field values as bytes
- The module writes and reads a field's value by the field's type, in one central place: a `switch` over built-in types (`int`, `float`, `double`, `long`, `bool`, `string` in NetCom's `Converter` format, `Vector3`, enums as `int`, …). No serializer is declared per field.
- For a custom type, the list implementation registers an `IValueSerializer<T>` (`Write(writer, value)`, `Read(reader)`) once at startup. At startup the module throws if a synced field's type has neither a built-in nor a registered serializer.
- Field types are never sent: server and clients build from the same project, so the list id gives the row type and the field name gives the field and its type.
- A brand-new row from a full send (create, give row, join, reconnect) is filled through `FieldInfo` before it is added, since it isn't in the list yet. A partial update of an existing row is applied through the list's `SetValue`, so lookups, order and `FieldChanged` stay correct.
- Bytes are written with NetCom's `Converter`; the message layout is Amir's proposal (section 12, "Field value serialization").
- **Field entries: the typed bridge from bytes to `SetValue`** (decided Dec 3, 2026). A message names a field only by its name, so the type is found at runtime, but `SetValue<TValue>` and the typed listeners need it at compile time. When a list starts, the module builds one `FieldEntry<TRow, TValue>` per synced field in `RowFields.InOrder`, by reflection, once:
  ```csharp
  Type entryType = typeof(FieldEntry<,>).MakeGenericType(typeof(TRow), fieldInfo.FieldType);
  entries[fieldInfo.Name] = (FieldEntry<TRow>)Activator.CreateInstance(entryType, fieldInfo);
  ```
  - All entries share the non-generic base `FieldEntry<TRow>` (`ReadAndSet(store, key, data, ref index)`), so the Router keeps them in one dictionary by name.
  - Per message: `entries[name].ReadAndSet(...)`. Inside, the serializer reads a real `TValue` and calls the typed `store.SetValue`. No reflection and no boxing per message.
  - Built for every synced field, whether or not the list implementation declared a handle for it. The list implementation writes nothing per field; a handle is only needed for fields it names in its own code.
  - A missing serializer throws when the entry is built, at startup. An unknown name in a message is dropped, as before (section 7).
  - The same entries write values when the server sends.

### Internal row key
- Lesson from the detection queue: the detection id was both a displayed parameter and the server's dictionary key. Identity must not be row data.
- An incrementing `int` per list, always assigned by the server, even for rows created on a client. Never reused.
- Ids from outside systems (EntityId, detection id) are ordinary row data, found through a lookup.

### Shared bookkeeping
- Filtering, sorting and data management are shared code used by both the server and the client.
- All bookkeeping is written once in the module: adding, removing, moving a key in a lookup when an indexed parameter changes, re-sorting.
- Every change goes through the module (`Add`, `Remove`, `SetValue`), never by editing a row object directly, so lookups and order stay correct.
- **`order` is always kept up to date, on the server and on every client** (decided Dec 1, 2026), by the same `Add` / `Remove` / `SetValue` code that keeps the lookups correct. One code path instead of a "does this side sort?" switch; the cost is a binary search and a move in a `List<int>` per change. The server's `order` follows the list's current rule (section 10, "Order").
- Lookups map a parameter value to a `HashSet<int>` of keys, so a value can belong to one row or several. A lookup can be added on any field, including a `bool` (e.g. `Find(IsPinned, true)`).
- `SetValue` raises `FieldChanged` only when the value actually changes (principle 6), and **last**: after the value is written and the lookups and order are updated, so a listener sees a fully correct list. It is shaped so an origin (local declaration, server perform, correction) can be added later.
- **`FieldChanged` is typed, per field** (decided Dec 3, 2026). There is no general "any field changed" event, so nothing is boxed, only that field's listeners are called, and the compiler checks the listener's types:
  ```csharp
  list.ListenTo(DetectionFields.IsPinned, OnPinnedChanged);       // StopListening removes it
  void OnPinnedChanged(int key, bool oldValue, bool newValue) { ... }
  ```
  - Any number of listeners per field, called in the order they subscribed.
  - Inside `RowStore`: a `Dictionary<string, Delegate>` from field name to that field's listeners (`Delegate.Combine` / `Delegate.Remove`). Raising casts the entry back to `Action<int, TValue, TValue>`; the cast can't fail, because only `ListenTo<TValue>` writes there, with a handle of that exact `TValue`.
- **Listeners only react** (UI, sounds, logs); **they never call `SetValue`** (decided Dec 3, 2026). Debug builds throw if one does. A change caused by another change is made by the action's code on the server (e.g. the toggle group unpinning other rows), and a client keeps its own value by declining an incoming change before it is applied (section 10, "A client reacting differently to a perform message"). So no listener-ordering rule or queue is needed.
- **Outside systems never touch the module's types** (decided Dec 3, 2026). `ListenTo` is for list implementation code. The list implementation relays the changes outsiders need as plain C# events of its own, in a small class next to the list (e.g. `DetectionListEvents` with `event Action<int, bool, bool> PinnedChanged`), and picks which fields get one.
- Sending to the server belongs to the action, never to a `FieldChanged` listener. A listener can't tell a server change from a local one, or which action caused it (principle 3).
- One action can make several changes; they are sent and applied in order.

---

## 5. The data structures

### The three list classes (decided Dec 2, 2026)
The shared bookkeeping (section 4) is one class used on both sides, `RowStore<TRow>`. The server-only and client-only parts are separate classes, and each owns a `RowStore`:
```csharp
// Shared, module-only (Rows/)
internal class RowStore<TRow>
{
    Dictionary<int, TRow> rows;
    // lookups, order (by the current rule), FieldChanged

    public void Add(int key, TRow row) { ... }       // the key always comes from outside
    public void Remove(int key) { ... }
    public void SetValue<TValue>(int key, SyncedField<TRow, TValue> field, TValue value) { ... }
    public HashSet<int> Find<TValue>(SyncedField<TRow, TValue> field, TValue value) { ... }
}

// Server only (Server/)
public class MasterList<TRow>
{
    RowStore<TRow> store;
    int nextKey;                        // the only place internal row keys are created
    HashSet<int> keysForNewClients;
    Rule currentRule;
    Dictionary<int, ClientReconnectionData> dataByClientId;   // level 2 lists only
}

// Client only (Client/)
public class LocalList<TRow>
{
    RowStore<TRow> store;
    // the client's own rules, what's shown
}
```
- **Keys:** `RowStore.Add` never creates a key. `MasterList` takes `nextKey++`; a `LocalList` takes the key from the `RowsAdded` message. So row 7 is row 7 on the server and on every client, and a client can't create a key.
- **Sending:** only `MasterList` sends changes (right away, section 7). `LocalList` applies what the server sends and sends nothing back, so a client can't echo a change and start a loop.
- **Why three classes, not one with server and client branches:** client code can't reach server-only parts (`nextKey`, `keysForNewClients`), so that mistake doesn't compile.

### The list methods (core topic 4, decided Dec 3, 2026)
Each public method passes straight through to the list's private `RowStore`.
- **`MasterList<TRow>` (server):**
  - `int Add(TRow row)` creates the key (`nextKey++`), **copies** the row (below), sends `RowsAdded` right away and returns the key.
  - `Remove(int key)`, `SetValue(key, field, value)`: change the master list and send right away.
  - `GetValue(key, field)`, `Find(field, value)`, `ListenTo` / `StopListening`.
- **`LocalList<TRow>` (client; the same API at every level):**
  - `SetValue(key, field, value)` and `Remove(int key)` change **only this client** and **never send**.
  - `GetValue`, `Find`, `Order`, `IndexOf(key)`, `ListenTo` / `StopListening`.
  - `internal` `ApplyRowsAdded` / `ApplyFieldsChanged` / `ApplyRowsRemoved`, called only by the client Router.
  - **No `Add`:** only the server creates rows (keys).
- **Reporting a declaration belongs to the action, not to `SetValue` / `Remove`.** Every declaration, saved or unsaved, is reported to the server once, by the action that made it (section 7, "Action events"). Its shape is the one of `Request` (`[actionId][rowKey][args]`) plus a saved/unsaved flag. The server stores only saved ones (level 2), raises the action event for all of them, and never sends a perform message to other clients for them.
- **No reference to a row inside the list ever leaves the module** (decided Dec 3, 2026), so every change goes through `SetValue`:
  - `Add` **copies** every synced field of the given row into a new `TRow` (with the field entries: typed, no boxing). The caller's object is only a form it filled in; changing it later changes nothing in the list. Usual use: `masterList.Add(new DetectionRowData { EntityId = 42, Distance = 200 })`.
  - `RowAdded` gives only the key; `GetValue` gives field values, never the row.
  - The one exception is `RowRemoved`'s row, which is already out of the list.
- **What "a row initialized with all values" means** (decided Dec 3, 2026): C# gives every field a value, so the module can't tell "0 on purpose" from "forgot it". What it enforces:
  - `Add` and `SetValue` **throw on a `null` synced value** (a `string` or custom class left `null` can't be sent and breaks lookups).
  - **Defaults belong in the row class**, in field initializers (e.g. `public float Distance = -1;`, `public string Name = "";`), so every new row starts valid.
  - A **constructor with parameters** is the list implementation's option when it wants the compiler to require values. The parameterless constructor must still exist (section 4).
- **Events** (decided Dec 3, 2026), the same on the server and the client, each raised **last**, after the lookups and the order are updated:
  ```csharp
  public event Action<int> RowAdded;                       // key only
  public event Action<int, TRow> RowRemoved;               // key, and the row as it was
  public event Action<IReadOnlyList<int>> OrderChanged;    // the keys, in order
  // plus FieldChanged, typed per field (section 4, "Shared bookkeeping")
  ```
  - `RowAdded` is raised for rows created by the server, received in `RowsAdded`, and once per row of a full send. `RowRemoved` also for a client's own local `Remove`.
  - **`OrderChanged` is raised once, and only if the order of keys actually changed:** a row added or removed (always), a field change that moved a row (10 → 1 is one event, not one per row pushed down), a rule change that re-sorted the list. How the module checks: for a field change, the row's new position against its old one; for a re-sort, the order against a copy taken before sorting, in a reused buffer (no allocation). A field change that moves no row raises nothing.
  - `OrderChanged` passes the list's own `order` as `IReadOnlyList<int>`: no copy per event, and a listener can't change it. It is live: a listener that keeps it and reads it later sees the order of that moment; one that needs a snapshot copies it.
  - Chosen over a per-row "row moved" event: the simplest, not the most optimized. A listener re-reads the whole order. Two changes in a row (e.g. the toggle group pinning row 5 and unpinning row 3) can raise two `OrderChanged`, each leaving the listener correct.
  - **Order of events within one change:** add: `RowAdded`, then `OrderChanged`. Remove: `RowRemoved`, then `OrderChanged`. Field change: `FieldChanged`, then `OrderChanged`.

### UI binding: an optional component (decided Dec 3, 2026, suggested by the team leader)
Every list implementation would otherwise rewrite the same UI code (create a row object per row, keep it by key, destroy it, keep the objects in order, fill and update their fields). The module provides it as **optional** components in `UI/`. The module still works with only data and events; a list without UI, and the server, don't use them.
- **`SyncedListView`** (on the list's UI object): references the list, the row prefab and the parent object. It creates a row object on `RowAdded`, destroys it on `RowRemoved`, and keeps the objects in order (sibling index from `OrderChanged`). Hiding rows a filter hides waits for core topic 6.
- **`SyncedRowBindings`** (on the row prefab): a table, one line per field and the UI object that shows it (e.g. `Distance` → a text, format `{0} m`; `IsPinned` → a toggle). The field is picked from a dropdown filled from the row class's synced fields (`RowFields`). No code.
- **Checked at startup:** the inspector stores a field as a name, so the compiler can't check it. When the scene starts the module checks every line and throws if the field is missing or the UI object can't show that type, as `SyncedField.Find` does.
- **Display only:** a toggle in the table shows `IsPinned`. Clicking it goes through an action (request or declaration), never `SetValue`.
- **Built-in ways to show common types:** text for numbers and strings, a toggle or show/hide for `bool`, a color for `Color`. For anything else (an icon picked by a value, an animation) a line points to a small script of the list implementation, deriving from a module base class `SyncedRowView<TRow>` with `Bind(handle, method)`: `Bind` calls the method once with the current value, then on every change of that row's field, and unsubscribes by itself when the row object is destroyed. The table uses the same `Bind`, so there is one mechanism.
- The UI parts depend on Unity UI and TextMeshPro; they stay in `UI/`, and the core never references them.

### Server: `MasterList<TRow>` (one per list)
```csharp
Dictionary<int, TRow> rows;               // every row, with base values
HashSet<int> keysForNewClients;           // rows a brand-new client starts with (rows created for all)
Dictionary<TValue, HashSet<int>> lookup;  // per indexed parameter, e.g. EntityId → keys, for the server's input handler
List<int> order;                          // sorted by the list's current rule, kept up to date like the lookups
Rule currentRule;                         // starts as the definition's default; replaced by a rule change sent to all
```

### Server: client reconnection data (one per client, only at level 2)
```csharp
HashSet<int> heldKeys;                       // every row this client holds
Dictionary<int, FieldOverrides> overrides;   // per row, only the fields that differ for this client
```
- **Every client of a level 2 list gets this data when it joins** (Ariel, Dec 1, 2026): `heldKeys` copied from `keysForNewClients`, empty overrides, stored under the client id. The server only updates it through the events in section 10, "Server flow", and never compares it with `keysForNewClients`. (An earlier idea, keeping data only for clients that differ, was dropped: knowing when a client is "the same again" needs a comparison after every change.)
- The level is decided **per list**, at startup, from its definition; never per client. How the definition says it is **Parked** (section 12).
- `FieldOverrides` holds only the changed fields (e.g. `IsPinned = true`). Its exact form is decided at implementation.
- No whole rows are copied, so a change to the master list is never hidden by a stale copy.
- `heldKeys` is "nothing unless included": a missing key hides a row rather than leaking one.
- When most rows go to everyone, every client's `heldKeys` is nearly the same set. Accepted for now (one `int` per row per client). A later optimization can store it as "`keysForNewClients` minus these, plus these" inside the same class, without changing the design.

### Client: `LocalList<TRow>` (one per list, on each client)
```csharp
Dictionary<int, TRow> rows;               // the client's final values, already combined with its overrides
List<int> order;                          // from the current rule plus the client's own rules, never sent
Dictionary<TValue, HashSet<int>> lookup;  // for local search and the client's input handler
```
- The unsaved view (search text, expanded rows) is UI state on the client only.
- `order` may hold `TRow` references instead of keys if dictionary reads inside the comparer ever become costly.

---

## 6. Inputs and the input handler

- An input is matched against existing rows on any parameter the list implementation chooses (e.g. EntityId), through the lookups.
- The list implementation supplies the conditions: per matched row, whether to update it and with which values, and separately whether a new row is created. "Always create" and "never create when matched" are just settings.
- An input may carry extra data used only for the decision and never stored on the row.
- The server processes inputs one at a time per list. This doesn't decide whether duplicates are allowed (that's the list implementation's rule); it guarantees the second input sees the row the first one created.
- **Server input handler:** its conditions decide for every client.
- **Client input handler:** its conditions apply only to that client, to what the server sends it. A list implementation can use either, or both (server first, client on top).
- **Outside systems stay completely separate from the list** (decided Dec 2, 2026 by Amir). An outside system can easily say "change this": the list updates the existing row or creates a new one. How it says it (an event, a delegate or a call) is **Open** (section 12).

---

## 7. Client actions and networking

### Declarations and requests
- Each client action is configured as a declaration or a request. Configuration is per action and can differ per client (e.g. only client 1 may remove rows).
- **Declaration = local.** The client acts at once and reports to the server. The server never sends a perform message to other clients for it: they would act later than the sender, and the clients would be out of step. For a saved declaration the server only records the result or rule for that client.
- **Request = synced.** Anything that must happen on more than one client is a request, so every client that performs it does so on the same perform message (e.g. the detection queue's shared pin). The client chooses declaration or request; the server chooses the perform message's recipients, which can be only the requester.
- An action's configuration controls only what a client can **send**, never what it accepts. Every client applies every change the server sends it.
- **Unsaved declaration:** changes only the unsaved view. The server keeps nothing.
  - **It may change row fields, at level 1 too** (decided Dec 3, 2026 by Ariel). E.g. "Pin" as a declaration pins the row only on that client. The change lasts until the server changes that field or the client reconnects. Level 1 means the server keeps nothing per client, not that every client always shows the server's values; nothing here has to survive a reconnect, so it isn't level 2.
- **Saved declaration:** its effect must survive a reconnect, whatever it touches (a row field, a row state, the order). It carries either saved state (the server keeps the result) or a runtime rule (the server keeps the rule).
- Each declaration is marked unsaved or saved by the list implementation when the action is defined. The same action (e.g. "sort by distance") can be either; it's the developer's choice.

### Defining actions (decided Dec 2, 2026 by Amir)
- **No code for the usual case.** A list, with its actions, can be built in the inspector from `ScriptableObject` assets. Two kinds of asset:
  - **List definition** (one per list; the server and every client use the same asset, which is how they know which list to sync): the list, **every action that can affect a row**, and for each action **the row fields it changes** (e.g. "Pin" changes `IsPinned`).
  - **Client action profile** (per client): for each action, whether it is a **request** (synced) or a **declaration** (not synced) for this client.
- **Action kind "set a field to a value":** the field is picked from the row class's synced fields (section 4), and the value comes from the action's arguments or is fixed in the asset. Other kinds are **Open** (section 12).
- **Arguments:** a small class per action, whose public fields are written with the same code as row fields (section 4, "Field values as bytes"), so there is one serialization path. An action with no arguments has no class. The row key is always sent separately.
- **The profile stays on the client.** The server isn't told which profile a client uses. Who may send what is checked on the server only, by the callback below (principle 2). In the first version, clients aren't told what they may send.

### The server receiving a request (decided Dec 2, 2026 by Amir)
- The Router finds the list by its id, the list finds the action by its id, and the arguments are read into the action's class.
- The checks, in order: the row still exists (the module), then `CanRequest(clientId, action, rowKey)`, a server callback of the list definition.
- What runs gets the client id, the row key, the arguments and the server's list.
- A rejection sends nothing back (below). In debug builds it is logged.

### Action events (decided Dec 2, 2026 by Amir)
- Other scripts are completely separate from the module: they react to actions only by subscribing to events, or they don't subscribe.
- **One event with a stage**, not one event per stage, raised on the client and on the server: list, action, client id, row key, arguments and the stage:
  - `Sent`: a request was sent.
  - `Performed`: the server approved a request and it was carried out.
  - `Declared`: a declaration was made.
- Why one event: a subscriber listens in one place and filters by stage, and a new stage later doesn't add an event.
- **Every declaration is reported to the server**, saved or not, at every level. The server may do nothing with it except raise the event. "The server keeps nothing" for an unsaved declaration (above) is unchanged: reported isn't stored.

### Requests
- A request means "send it, and act only if the server tells you to". The client doesn't wait, has no pending state and no timeout. A rejection is simply no perform message.
- The client doesn't change its UI for a request until the perform message arrives (don't disable a button while waiting; nothing would re-enable it).
- Before sending a perform message, the server always checks the request still makes sense; at minimum, that the row still exists. List implementations add their own checks.

### Who receives a message
- The server alone decides: the sender only, all clients, a group, one client, or everyone except the sender.
- One shared rule decides recipients, whatever caused the send: a client request, an input, or a timer.
- **First version (level 1, section 10):** recipients are always every client that joined the list. A `Perform` (side effects only) can still go to one client, e.g. the requester. The recipient API, groups and per-action recipient rules are designed with level 2.

### Messages
- The full row is sent when a row is created, when a row is given to a client, and on join or reconnect.
- Only the changed parameters are sent when a row is updated.

### Message catalog
Every module message is one `SyncedListMessage` envelope (section 7, "Networking library and project"): `ListId` says which list (`0` = Router), `Type` says which module message, and `Payload` holds the data, written and read with NetCom's `Converter`. `Type` is a `byte` enum (`MessageType`).

| # | `Type` | Direction | Payload | Used for |
| --- | --- | --- | --- | --- |
| 1 | `Hello` | client → server, list id `0` | the client's saved id and instance name (section 7, "Client identity") | right after connecting |
| 2 | `Join` | client → server, list id `0` | `[int listId]` | a `SyncedListClient` component enables |
| 3 | `Leave` | client → server, list id `0` | `[int listId]` | the component is destroyed |
| 4 | `RowsAdded` | server → client | `[int rowCount]`, then per row `[int key]` and every synced field's value in the fixed order (no names) | row created, give row, full send |
| 5 | `FieldsChanged` | server → client | see below | value changes |
| 6 | `RowsRemoved` | server → client | `[int count]`, then `[int key]` each | removed for all, take row (the client doesn't need to know which) |
| 7 | `FullSendBegin` | server → client | `[int rowCount]` | join or reconnect: the client clears its list for that list id |
| 8 | `FullSendEnd` | server → client | none | the client checks it got `rowCount` rows, then rebuilds its order |
| 9 | `Perform` | server → client | `[int actionId][int rowKey][args]` | an action that isn't only data (e.g. the detection queue's vehicle action, run once on the requester) |
| 10 | `Request` | client → server | `[int actionId][int rowKey][args]` | a request (section 7, "Requests") |
| 11 | `DeclareFields` | client → server | the same body as `FieldsChanged` | a saved declaration changing values; the server sets that client's overrides, not the master list (level 2, **Parked**) |
| 12 | `DeclareRemove` | client → server | `[int count]`, then `[int key]` each | saved "remove for me" (level 2, **Parked**) |
| 13 | `ResendAll` | client → server | none | kept for later: the module assumes no message is lost (section 7, "Networking library and project"), so nothing sends it yet |

**`FieldsChanged`: the generic field change.** One message type for every list, row type and field. One message can carry many rows and many fields per row:
```
[int rowCount]
  per row:   [int rowKey] [byte fieldCount]
    per field: [string fieldName] [value]
```
Example: row 5 changed `IsPinned` and `Distance`, row 8 changed `Distance`, in one message:
```
2 | 5 | 2 | "IsPinned" true | "Distance" 120.5 | 8 | 1 | "Distance" 80.0
```
- The field's type is never sent. The receiving list knows its row type, so the name gives the cached `FieldInfo`, its type tells the section 4 `switch` how to read the value, and the value is applied with `SetValue` (lookups, order and `FieldChanged` stay correct).
- An unknown field name: the reader can't skip the value (values have no length in front), so it drops the whole message, with a log in debug builds. It can't happen with one project build.
- A row key the client doesn't hold: that row's change is ignored (the row may have just been taken from it).
- **Sent right away, no batching** (decided Dec 1, 2026 by Ariel; replaces "collected and sent once per frame in `LateUpdate`"). Every change goes out at the moment it's made, so clients get exactly what the server did, in the same order. A delay would break things: a `Perform` could arrive before the field changes it depends on, a change followed by a remove in one frame would need a value that no longer exists, and `RowsAdded` / `FieldsChanged` / `RowsRemoved` would lose their relative order. TCP keeps the order for free only when each message is sent when it happens. Cost accepted: more, smaller messages (one per `SetValue`), each with NetCom's per-message reflection. If it is ever measured as a problem, merging can be added inside the module without changing this order guarantee. One `FieldsChanged` can still carry several rows and fields when one call changes them together.
- A perform whose effect is only data is sent as `FieldsChanged` (or `RowsAdded` / `RowsRemoved`), so clients apply all data the same way, whatever caused it. `Perform` is only for side effects that aren't row data.
- **Action ids** are a 32-bit FNV-1a hash of the action's name, like list ids; the server throws at startup if two actions of one list give the same id.
- The row count in `FullSendBegin` lets a client check the full send; a mismatch is logged in debug builds.

Sketch of the receiving side (names like `Converter.ReadInt` stand for NetCom's real `Converter` methods):
```csharp
void ReadFieldsChanged(byte[] p)
{
    int i = 0;
    int rowCount = Converter.ReadInt(p, ref i);
    for (int r = 0; r < rowCount; r++)
    {
        int key        = Converter.ReadInt(p, ref i);
        int fieldCount = Converter.ReadByte(p, ref i);
        for (int f = 0; f < fieldCount; f++)
        {
            string name     = Converter.ReadString(p, ref i);          // "IsPinned"
            FieldInfo field = fieldsByName[name];                      // cached at startup
            object value    = Values.Read(p, ref i, field.FieldType);  // the section 4 switch
            SetValue(key, field, value);
        }
    }
}
```
- **Ariel, Dec 3, 2026:** the three lines that read the value (`FieldInfo`, `object value`, the untyped `SetValue`) are replaced by `entries[name].ReadAndSet(store, key, p, ref i)` (section 4, "Field entries"), so the value is never boxed and the typed listeners run. The message layout is unchanged.

### Client identity
- The server identifies the sender from the network layer (the sender IP comes with every message), never from data the client writes into a message.
- The module uses its own **client id**, kept across reconnects, in case several clients share a machine or an IP changes. The transport only knows connection ids; the server Router maps a connection id to a client id using the **hello** the client sends on Router id `0` right after connecting.
- **What the hello carries** (decided Dec 2, 2026 by Amir): a random id saved on disk the first time the client runs, plus an **instance name** (e.g. the client action profile's name or a startup argument). A client that crashes and comes back is recognized as the same client and gets its data; the instance name keeps two clients on one machine apart (e.g. editor and build). What "its data" is follows the list's level (section 10).

### Networking library and project
- The server and the clients build from **one Unity project** (shared `Assets/`). The module only needs to know at startup whether it is the server or a client; scenes or a role switch are a separate choice.
- Messages are carried by **NetCom**, used exactly as it is: its files are never edited, copied or replaced. The module adapts to NetCom.
  - **Two additions to NetCom are allowed** (decided Dec 2, 2026 by Amir), because neither changes behavior, methods or names: a value in its `NetMessageID` enum for the module's envelope, and an `.asmdef`, so the module's assembly can reference it (section 1). Nothing else in NetCom changes.
  - Reliable (TCP) sends only, no UDP (decided Dec 2, 2026 by Amir).
  - A message is a `NetMessage` subclass marked `[MessageID(uint)]`. Every message starts with that 4-byte id, and ids are global across the project.
  - Server: `NetworkServerManager` sends to one client (`SendReliable(msg, IPEndPoint)`) or to all (`SendReliableToAll`), and gives the sender's `IPEndPoint` with every message (`Subscribe<T>(Action<T, IPEndPoint>)`). It raises `OnClientConnect` and `OnClientDisconnectNew` with the client's end point. `OnClientDisconnect` gives the server's own local end point, so the adapter can't use it.
  - Client: `NetworkClientManager` sends to the server (`SendReliable(msg)`) and receives with `Subscribe<T>(Action<T>)`. It retries the connection by itself and raises `OnTcpConnected` / `OnTcpDisconnected`. In the source, nothing in `NetworkClientManagerNew` starts a TCP connection, so it isn't used.
  - Found in a local trial over NetCom (Dec 1, 2026): the adapters must subscribe in `Start`, after the managers' `Awake`, and a `NetworkDispatcher` must already be in the scene (without one, no event arrived; adding one fixed it).
  - NetCom's default `ToBytes` writes every public field, constants included, throws on `null`, and reads an enum field back as `int`. So the envelope has no enum fields, no public constants, and `Payload` is never `null`.
  - All module traffic uses one envelope, `SyncedListMessage : NetMessage` (`ListId`, `Type`, `Payload` as `byte[]`). It keeps NetCom's default `ToBytes` / `ToMessage`; the module writes only the payload bytes, with `Converter`. NetCom's reflection is part of NetCom and accepted as is; the module adds no reflection on the networking side.
- NetCom's TCP has no length framing: each read is parsed as whole messages, and a message split across two reads is dropped. Receive buffers are 2048 bytes on the server and 100000 on the client. **The module assumes NetCom doesn't lose messages** (decided Dec 1, 2026): it doesn't detect or recover from a lost or cut message. **It also assumes NetCom delivers messages in order** (decided Dec 3, 2026; section 12, Parked, "Messages out of order"). Messages are still kept small (the `FieldsChanged` size budget, "Message catalog") so a cut stays unlikely.
- The module's core depends on no networking library. It talks to a **transport** (below). The NetCom adapters implement it and live in the module assembly, which references NetCom's assembly (section 1); an in-process loopback transport implements it for tests.

### Transport
The core sits above these interfaces and never sees NetCom. The networking side sits below them and never sees rows.

```csharp
public interface IServerTransport
{
    void Send(int connectionId, byte[] data);
    event Action<int> Connected;              // connection id
    event Action<int> Disconnected;           // connection id
    event Action<int, byte[]> DataReceived;   // connection id, data
}

public interface IClientTransport
{
    void Send(byte[] data);                   // always to the server
    event Action Connected;
    event Action Disconnected;
    event Action<byte[]> DataReceived;
}
```

- **Two interfaces:** a client only ever talks to the server, so its `Send` takes no id. NetCom fits both: the server's `SendReliable(msg, IPEndPoint)` and `OnClientConnect` / `OnClientDisconnectNew`, the client's `SendReliable(msg)` and `OnTcpConnected` / `OnTcpDisconnected`.
- **Connection id, not client id:** the transport gives each connection a new `int`, never reused, and knows nothing about who the client is. The server NetCom adapter maps an `IPEndPoint` to a connection id only. Recognizing a returning client is the server Router's job (client identity above), because NetCom's port changes on every reconnect.
- **No `SendToAll`:** recipients are always chosen by the server Router per list (principle 2), so the Router calls `Send` once per recipient. A transport-level "all" would also reach clients that haven't joined the list or said hello.
- **What the transport promises:**
  - Delivery is in order per connection.
  - Every event is raised on Unity's main thread.
  - A message **can be lost** without notice (NetCom has no length framing). The module assumes it doesn't happen (section 7, "Networking library and project") and doesn't recover from it.
  - After `Send`, the caller doesn't touch the `byte[]` again; the receiver gets its own copy.
  - The transport never reads the bytes. The list id and message type are inside them, written by the Router.
- **Loopback transport (tests):** one server side and several client sides in one process. `Send` queues the data; the test calls `loopback.DeliverAll()` to deliver everything queued, in order. A test can drop a chosen message on purpose to check recovery.

### Several lists on one connection
- A project's server holds many lists. One **Router** per process (server or client) owns the connection and routes each module message to its list.
- **The Router:** a plain C# class with a thin `MonoBehaviour` for scenes, never a static singleton, so a test can run one server Router and several client Routers in one process. The server Router also owns everything kept per client across lists: the client id, reconnect recognition and the reconnection data timer.
- **List id:** every module message carries its list's id, a stable 32-bit FNV-1a hash of the list's name (never `string.GetHashCode()`). Server and clients compute it the same way because they build from one project. The server Router throws at registration if two names give the same id. Id `0` is reserved for the Router's own messages (hello, join, leave).
- **List definition:** each list is a `ScriptableObject` asset of a class from the list implementation, e.g. `DetectionQueueDefinition : SyncedListDefinition<DetectionRowData>`. The list's name defaults to the asset's name. The asset carries the row type, so `router.Get(detectionQueue)` returns the typed list with no cast. Two assets of the same class are two separate lists.
- **Server lists come from the inspector only:** the server Router has a list of definition assets and creates those lists at startup. Lists aren't created from code at runtime, because each list needs its own config and that belongs in its asset.
- **Joining:** a client puts a `SyncedListClient` component in its scene and drags the definition asset into it. When the component enables, the client Router sends a join on id `0`. On join, a new client's `heldKeys` is created from `keysForNewClients`, and a known client gets its full send with overrides (the same as a reconnect). Until a client joins a list, the server sends it nothing for that list; a message for a list the client hasn't joined is dropped, with a log in debug builds.
- **Leaving:** when the component is destroyed (for example its scene unloads), the client Router tells the server, which stops sending that list to the client but keeps its `heldKeys` and overrides, like a disconnect for one list. It never counts as "remove for me". If the component comes back, the join does a full send.

### Threading
- NetCom delivers every message, and its connect and disconnect events, on Unity's main thread: `NetworkDispatcher` queues them and runs them one at a time in `Update`. So two input handlers never run at once.
- The module is single-threaded on the main thread: every call (`SubmitInput`, `Add`, `Remove`, `SetValue`, sorting, UI reads) comes from it. No queue and no locks, so inputs get no extra delay.
- In debug builds every module call checks that it runs on the main thread and throws a clear error if not.

---

## 8. Toggle group

- Problem in the detection queue: the toggle changed its state on click in order to fire its event, so the sender changed before the server approved while other clients waited for the perform message.
- The module has its own toggle group: a click only raises a "toggle requested" event, and the state changes only when the group is told to apply it (locally for a declaration, on the perform message for a request). Sender and other clients go through the same path.
- Select and unselect are two separate messages. Pinning a new row sends unselect (old) then select (new), in order.
- Each client's toggle group corrects itself to its rule (e.g. only one pinned), and a correction is an ordinary action. A brief double pin can show for a moment and corrects itself; acceptable on a LAN.
- Rules such as one-at-a-time, allow-none or max N are group settings.

### How it works
- The toggle group holds **no state**. It keeps no copy of which rows are selected; it is a rule over a `bool` field (e.g. `IsPinned`) and reads the current selection through the list's lookup: `Find(IsPinned, true)`. It works the same for any `bool` field.
- It does keep a `Dictionary<int, RowToggle>` (row key → toggle). That is UI wiring, not state.
- A perform is the only thing that changes row fields (from the server's perform message for a request, or done locally for a declaration), and a toggle always shows its field's value, so a toggle is never out of step with its row.
- Flow, with row 3 pinned and the user clicking row 7 under "one at a time":
  1. The toggle tells the group "row 7 clicked". Nothing visual changes.
  2. The group reads what's selected and applies its rule: unselect row 3 (`IsPinned = false`), then select row 7 (`IsPinned = true`), in order.
  3. The action runs as a request or a declaration.
  4. The perform calls `SetValue`, `SetValue` raises `FieldChanged`, and the group tells the toggles of rows 3 and 7 what to show.
- Every client goes through the same perform path.
- The toggle group is built after the core, on top of fields, `SetValue`, lookups and `FieldChanged`.

---

## 9. Several lists in one project

- A project can have several lists, e.g. a group mission queue (identical on all clients) and a personal mission queue (independent per client).
- **Taking a mission** from the group queue into your personal queue: the remove from the group queue is a synced action. Only when the server's remove actually changed the state does the server add the mission's data to the requesting client's personal queue.
- If two clients take the same mission at the same moment, only the first gets it; the second just sees the row disappear. A rare edge case on a LAN, so nothing more is shown by default.
- The module provides a server-side event when a row is removed (with the requesting client and whether the state changed), and operations to add rows for specific clients. List implementations connect them.

---

## 10. Client-specific state and reconnection

### Three kinds of client-specific things

| Kind | Examples | Server keeps it | On reconnect |
| --- | --- | --- | --- |
| Unsaved view | Search text, an expanded row | Never | Reset with the UI |
| Standing rules | "Only rows under 150 m", "sort by distance" | The list's current rule: yes. A client's own saved rule: yes, at level 2 (name and values). Unsaved local rules: no | The current rule, and the client's own saved rules, come with the full send. Fixed rules are reapplied by the client from its setup |
| Saved state | `IsPinned` for this client only, a `ManualRank`, a personal note, rows only this client holds | Yes, as the resulting state | Restored |

### Holding vs showing
- **Holding a row** is a permanent decision: the row was sent to this client and wasn't removed for it. The server updates `heldKeys` itself whenever it sends a row, so the normal case needs no declaration. The client sends a saved declaration only for exceptions ("remove this row for me").
- **Showing a row** is a filter over held rows, applied on the client and derived every time, like the order. It is never reported to the server.
- Example: with the rule "only rows under 150 m", row 7 at 200 m stays held but hidden. If it moves to 100 m (even while the client is disconnected), it shows, including right after a reconnect.

### Order
- Order is derived from row data and the sort rule. A saved declaration that affects order changes row data (`IsPinned`, `ManualRank`), never a position. "Pinned rows first" is part of the sort rule, usually a fixed rule.
- **Rules are shared, orders are not** (decided Dec 1, 2026). Sort and filter rules are shared code: a rule reads the keys and rows one side holds and gives an order (sort) or the visible rows (filter). The server never sends an order or a list of keys; it sends data and rules, and every client runs the rule on its own rows. So at level 1 every client gets the same order as the server.
- The server keeps an `order` by the list's current rule (section 4, "Shared bookkeeping"), but nothing in the module uses it yet; a list implementation can. The server keeps no order for a client's own rules.
- **Current rule:** the default sort and filter rule is in the list definition and starts as the list's current rule.
- **Changing a rule while running:** a client requests an action whose effect is a rule change, not a field change. The server decides who it applies to, as for a field change:
  - **all clients:** it becomes the current rule and is sent to every client; a client joining later gets it before the rows.
  - **some clients:** it is stored as each one's own rule in client reconnection data (level 2; the rule's name and values, e.g. "max distance: on, 150") and sent only to them.
- **A rule change sent to all clears every client's own stored rule** (last change wins), as a field change sent to all clears overrides. On the client, the list implementation decides whether to keep its own rule; to keep it, the client declines the incoming rule change and sends a saved declaration (as for fields, "A client reacting differently to a perform message"). The disconnect race is accepted, as for fields (section 12, Parked). Chosen over declaring "keep or accept" in the list definition: the server decides for everyone, and a client decides only for itself, by reacting.
- A client's **unsaved** local sort or filter is its own: it keeps or drops it when a rule changes, and nothing is sent.
- A **rule changed** message (server → client: the rule's name and values, never an order) is to be added to the message catalog (section 7).
- Not decided yet (core topic 6): when re-sorting happens (one row at a time or the whole list) and the details of top N.
- **Top N** can run on the server only when everything that decides it is identical on every client: the same rows, the same values on every parameter the sort and filter use, and the same rules. If anything can differ per client (a removed row, a local pin, an override, a client filter), top N runs on the client.

### Levels (derived automatically, no manual setting)
- **Level 1:** the list has no saved declarations and the server never sends list changes to fewer than all clients. The server keeps only the master list.
- **Level 2:** the list has saved declarations, or the server can send list changes to fewer than all clients. The module automatically creates client reconnection data for each client and wires the networking.
- **The first version builds level 1 only** (decided Nov 30, 2026). Every client that joined a list gets every row and every change, so every client has the same rows and the same values. Each client still does its own local view: search, filter, sort, top N. Level 2 is **Parked** (section 12): per-client rows (`heldKeys`, give row / take row, rows created for some clients, "remove for me") and per-client values (saved declarations that change values, overrides). The level 2 design stays in this document for later.

### Where overrides come from
1. **Saved declarations from a client**, for that client only.
2. **Value changes the server sends to only some holders of a row** (most often a client request whose perform message goes to some clients). The server writes these overrides itself; recipients send nothing back.

### Server flow

| Event | Master list | `keysForNewClients` | Client's `heldKeys` | Client's overrides |
| --- | --- | --- | --- | --- |
| Row created for all | Add row | Add key | Add key for every client, connected or not | — |
| Row created for some | Add row | — | Add key for those clients | — |
| Give row (existing row to a client) | — | — | Add key, send full row | — |
| Value change sent to all holders | Update row | — | — | Clear that field on that row for everyone (last change wins) |
| Value change sent to some holders | — | — | — | Set the field for each recipient |
| Saved declaration changing a value | — | — | — | Set the field for that client |
| Saved declaration "remove for me" | — | — | Remove key | Clear that row's overrides |
| Take row (server removes a row from a client) | — | — | Remove key, tell the client | Clear that row's overrides |
| Row removed for all | Remove row | Remove key | Remove key everywhere | Clear that row everywhere |
| New client joins | — | — | Created from `keysForNewClients` | Empty |
| Client reconnects | — | — | Used to build its full send | Applied to each row |

### A client reacting differently to a perform message
- A client's own conditions can decide not to apply a server change the same way as others. Example: the server sends "row 5 `IsPinned = false`" to all and clears overrides; client B keeps its pin locally and sends a saved declaration; the server sets B's override back. B's declaration is caused by the server's change, so it always arrives after it, and the final state matches what B shows.
- **How B keeps its value** (decided Dec 3, 2026): B **declines the incoming change before it is applied**, not by reacting after it. B's list implementation is asked "accept this change?" for a change that comes from the server; it answers no and sends the saved declaration. Nothing changes on B, so no `FieldChanged` is raised and the UI never flickers. This is also why listeners never call `SetValue` (section 4, "Shared bookkeeping"). The shape of that check is **Parked** with level 2 (section 12).

### Reconnect flow
1. The server recognizes the client (how: decided at implementation).
2. For each key in the client's `heldKeys`, the server takes the row from the master list, applies the client's overrides, and sends the result as a full send. At level 1, it sends the master list.
3. The client applies its standing rules and sort, and derives its order and what it shows.
4. The unsaved view starts reset.

### Lifetime of client reconnection data (direction agreed, details later)
- After a client disconnects, the server keeps updating its data and starts a timer. If the client doesn't return within that time, its data is deleted.
- A client returning after its data was deleted is treated as brand new (starts from `keysForNewClients`, no overrides).

---

## 11. Example: the detection queue from the last project

One project's implementation, used as a test case for the module, **not** its blueprint.

**Product view**
- The detection list holds detection rows with the same structure and different values. Rows are created and updated from detections sent by several outside systems. Not every detection creates a row: if a row with the same EntityId exists, a condition decides whether it is updated.
- Displayed parameters: detection id (unique, +1 per new row), distance from the vehicle, and more values from the detection.
- Row buttons: one makes the vehicle act, one removes the row, and more. Clicking a row pins it: it changes color and moves to the top. Only one row can be pinned; clicking it again unpins it, and clicking another row moves the pin.
- At most 10 rows are shown, ordered by a priority score calculated from each row's parameters. Hidden rows can appear later when another row disappears or a score changes.
- Every client shows the exact same list at all times, including the pinned row.

**How it was built**
- The server connected to the outside systems, held all sorting logic (custom comparer, descending priority), and changed row values on client requests or outside data.
- The client was deliberately "dumb": no list or order, only a `DetectionIdToRowManager` mapping detection id to its row game object.
- A button press sent a request; the server sent an execute to all clients, plus an extra "perform this action" message only to the requesting client (e.g. the vehicle action), so it ran once.
- On connect, the server sent the full sorted list. It told clients about every created row, even hidden ones; the client kept hidden rows disabled, and the server sent which rows to turn on or off by comparing the last visible list with the new one.
- Data: a `List<DetectionRowData>` sorted with a custom comparer, plus dictionaries keyed by detection id and EntityId. Value changes were easy (rows were reference types); adding, removing and changing an EntityId meant updating every structure by hand.

**What the module takes from it**
- Keep: one row data class, a sorted list plus dictionaries, a custom comparer, top N, full state on connect, targeted messages.
- Change: an internal key instead of the detection id, lookups that allow several rows per value, bookkeeping written once in the module, a client that holds data and can act locally, and a toggle group that doesn't change state on click.

---

## 12. Open, parked and out of scope

### Next topic
- **One list holding two different row types.** Options: a common base type with casts; one set of structures per type with a shared key counter; a module-owned record per row plus typed data stored per type; a superset row class; two lists combined on the client. Not decided.

### Open
- **Overriding a parameter the server matches on** (e.g. a client overrides EntityId, but the server's input handler matches on the master value). Two options: (a) the module forbids overrides on matched parameters by default; (b) overrides are allowed, and a client that can override a matched parameter doesn't receive the server's matched results; the server forwards it the input instead, and its own client input handler matches against its own values.
- **A master row no client holds anymore:** keep it (so the input handler can still match it) or delete it.
- **A client input handler skipping a row:** on reconnect the skip isn't replayed. Probably expressed either as "remove for me" (permanent) or as a standing rule (re-evaluated); the list implementation chooses.
- **Action kinds in the inspector** besides "set a field to a value" (section 7, "Defining actions"): toggling a `bool` field by the toggle group's rule, removing the row, and an action that needs code (e.g. the vehicle action). Opinion: all three; the detection queue needs them.
- **How an action's fields and its argument class fit together:** whether a "set a field" action needs a class at all, or its arguments are its fields. Opinion: no class when the arguments are exactly the fields.
- **Where the client action profile says which list it is for,** and whether it is a `ScriptableObject` or a script on the client. Opinion: a `ScriptableObject`, one per list definition, dragged into the `SyncedListClient` component.
- **The message that reports a declaration.** The catalog has only `DeclareFields` / `DeclareRemove` (saved, level 2). Opinion: a new client → server message `Declare` with the layout of `Request`.
  - **Ariel, Dec 3, 2026: agreed, plus a saved/unsaved flag** (section 5, "The list methods"). The action sends it, never `SetValue` / `Remove`. Amir to confirm and add it to the catalog.
- **How clients learn that an action was performed.** `Performed` is raised on clients too, but a perform whose effect is only data is sent as `FieldsChanged`, which doesn't name the action (section 7, "Message catalog"; **core**). Opinion: the server also sends `Perform` for every approved action, after its data messages, so a subscriber sees the updated row.
- **`Perform` and side effects:** whether side effects (the vehicle action) are simply subscribers of `Performed`, and how the server picks one recipient. Opinion: yes, subscribers; the recipient is picked by the server's code for the action.
- **How an outside system hands over a change** (section 6): an event, a delegate or a call. Opinion: a call on the server's list that takes the input, which an adapter script can connect to any event; it goes straight to the master list, not through actions.
- **The module's `NetMessageID` value:** its name and number, and how a project whose own ids already use that number avoids a clash (NetCom only logs an error).
- **UI binding:** whether the module owns the binding from rows to UI game objects, or only data and events.
  - **Ariel, Dec 3, 2026: decided,** as optional module components (section 5, "UI binding: an optional component").
- **How NetCom gets into this Unity project** (found Dec 2, 2026): NetCom isn't in the project yet, and its reference copy has no `.asmdef`, while section 1 says the module assembly references NetCom's assembly. Needed before the NetCom adapters or values as bytes (`Converter`) can be written. Amir's topic (`WORK_SPLIT.md`, topic 8). Decided Dec 2, 2026 by Amir: NetCom gets an `.asmdef` (section 7). Still open: NetCom also needs the host project's `Core.Common.Utils` and Odin, plus types it uses without a namespace (`Timer`, `ObjectFinder`), and its assembly must be able to reference them.
- **Field value serialization: the byte level** (Amir's proposal, not approved; updated Nov 30, 2026 to the reflection decision in section 4 and to use NetCom's `Converter`).
  - **Bytes are written and read with NetCom's `Converter`** (its typed methods with `(byte[] data, ref int index)`), which is already reflection-free and garbage-less. The module writes no byte utility of its own. Strings use `Converter`'s format (UTF-16 with a 4-byte length).
  - **Messages:** the layouts are decided in section 7, "Message catalog". A full row (`RowsAdded`) writes every synced field in a fixed order; the receiver creates `new TRow()`, fills each field, then `Add`s it. The fixed order must be sorted (e.g. by name), because reflection's `GetFields` doesn't guarantee an order.
  - **Cost accepted:** reading a field name allocates a small `string` per field per message (looking fields up by raw bytes would avoid it, later and inside the module).
- **Custom value types** (raised Dec 3, 2026, not decided): `SetValue`'s equality check and the lookups use `EqualityComparer<TValue>.Default`, which compares classes by reference, and a value object changed in place (`list.GetValue(5, Target).X = 10`) is never seen by the module: no event, no lookup update, no message. Opinion: custom field types are structs implementing `IEquatable<T>` (`GetValue` then returns a copy), checked at startup next to the serializer check.

### Left for implementation
- How a client gets a key for a row it creates (wait for the server, or a temporary key).
- The exact timer and deletion rule for client reconnection data.
- The exact form of `FieldOverrides`.

### Parked
- **Level 2** (section 10, "Levels"): per-client rows and per-client values, and with them `DeclareFields` / `DeclareRemove` (section 7, "Message catalog"), client reconnection data, the recipient API and groups. The first version builds level 1 only.
  - **How a list's level is known** (parked Dec 1, 2026; the first real list implementation has no client data to keep across a reconnect). It can't be checked at compile time, only at startup from the list definition. Saved declarations can be declared on actions, but "send to fewer than all clients" (give row, take row, a row created for some, a value sent to some) are calls in server code the definition can't see. Options: (1) a "per-client data" flag in the definition, and the server throws if a list without it calls a level 2 method (replaces "no manual setting" in section 10); (2) declare every "send to some" in the definition too, which needs the recipient API. Opinion: (1).
  - **The "accept this change?" check** (parked Dec 3, 2026; the next list implementation has no client-specific data): how a client's list implementation declines an incoming server change (section 10, "A client reacting differently to a perform message"). Opinion when it's picked up: typed per field like `ListenTo` (`list.CheckIncoming(DetectionFields.IsPinned, KeepMyPin)` with `bool KeepMyPin(int key, bool currentValue, bool incomingValue)`), client only, only for changes from the server, one check per field (a second one throws), no check means accept.
  - Other level 2 gaps, also for later: how long reconnection data is kept after a disconnect (section 10), runtime rules storage (decided: name and values in client reconnection data, section 10 "Order"), and what a returning client gets back (recognizing it is decided: section 7, "Client identity").
- **Saved declaration racing a server change during a crash:** the server clears a client's override as part of a change to all, and the client crashes before it can react and restore it, so after reconnect it shows the server's value. Rare; revisit after the project is done. Fix ideas: don't clear overrides on fields where the client may react, or have the client re-run its reactions over the full send on reconnect.
- **Lost or cut messages** (set aside Dec 1, 2026; the module assumes NetCom doesn't lose messages): noticing a lost message and getting back in sync (e.g. a sequence number and `ResendAll`), the server's shared 2048-byte receive buffer, and how large a message or a burst can get before NetCom cuts it.
- **Messages out of order** (set aside Dec 3, 2026 by Ariel, with Amir; **the module assumes NetCom delivers messages in order**, as it assumes none are lost). Kept as a note: in a local trial (Dec 1, 2026), of 50 messages sent back to back by one client, all arrived but several in the wrong order, and a `Join` was handled before its `Hello`. The cause wasn't established. Idea if it's ever needed: the adapters number each envelope per connection (`Seq`) and the receiver holds early arrivals.
- Optimistic actions (act at once, roll back on rejection).
- An explicit rejection message for requests.
- Recording that an input didn't create a row because a matching row already existed.
- Server-side filtering per client (the server sends only what passes a client's conditions).
- Storing overrides once per group instead of per client.
- The `heldKeys` "default minus/plus" optimization.
- Toggle group, until it is implemented:
  - Overflow behavior for "at most N": move, refuse, unselect the oldest, or custom. "Oldest" needs a selection-order field declared by the list implementation.
  - "At least N" selected.
  - Rows that can't be toggled.
  - Adding the origin to `FieldChanged`.

### Out of scope for now
- Server restart: all data, including client reconnection data, is lost.

---

## 13. Working agreements

These apply to everyone working on the design, including AI assistants.

- **Use this document's vocabulary.** Don't introduce new terms in code or discussion without agreeing on them and adding them to section 2.
- **Keep the module and any one list implementation separate.** An example (like the detection queue) is a test case, not the shape of the module.
- **Apply principle 1 before asking questions:** if both answers are plausible for some product, the module supports both, and there's nothing to ask.
- **When someone restates a design point to check understanding,** answer first with "same", "corrected" or "partly", then explain.
- **Explain complex behavior fully,** with a concrete example and code-level terms (`Dictionary`, `HashSet`, `Sort`), and split long explanations into parts.
- **Give an opinion with every question** where there's a reasonable default.
- **Code and tests only for finalized topics** (decided Dec 1, 2026 by Ariel; replaces "design only, no code"). A topic is finalized when its section here is decided and no **Open** item in section 12 changes what its code looks like. Everything else stays design only: describe it here first.
- **Finalized now:**
  - Layout (section 1): the module and test assemblies and the folders.
  - Transport (section 7, "Transport"): `IServerTransport`, `IClientTransport` and the loopback transport, **built and tested** (the NetCom adapters are not).
  - Fields (section 4, "Fields"): `RowFields` (the cached `FieldInfo` scan, the field order sorted by name, the parameterless constructor check), `[NotSynced]` and `SyncedField<TRow, TValue>`, **built and tested**.
  - Values as bytes (section 4): the type `switch` and `IValueSerializer<T>`, tested by writing a value and reading it back. Exact byte layouts wait for the byte-level proposal (section 12). Waits for NetCom to be in the project (its `Converter`; section 12, Open).
- **Not finalized yet:** the list classes (`RowStore`, `MasterList`, `LocalList`; their split, methods and events are decided in sections 4 and 5; they wait for lookups (core topic 5) and order rules (core topic 6)), the UI binding components, `Add` / `Remove` / `SetValue`, lookups, order, messages, Routers, actions and the toggle group.
- **Code comes with its tests** (Edit Mode, `Assets/ModularSyncedListTests/`), in the same commit as any change to this document it needs (section 14). If code shows the design is wrong or missing something, stop, fix it here first, then continue.
- Each person writes code only in their own area (`WORK_SPLIT.md`).

## 14. Updating this document

- Update it in the same commit or pull request as the decision or code it describes.
- Move items from **Open** to the relevant section when they're decided, and record anything newly undecided under **Open** rather than leaving it implied.
- Bump "Last updated" at the top.
