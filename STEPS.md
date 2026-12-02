# Building ModularSyncedList, step by step

Last updated: Dec 2, 2026

**What we are building:** a list that lives on a server. When the server changes it, every connected client sees the change.

**The rules come from `concept.md`.** This file only says what order to build in. If they disagree, `concept.md` wins.

**Before each step:**
1. Pull from git.
2. Check section 13 of `concept.md`. Only topics listed there as finalized may be coded.
3. Check `WORK_SPLIT.md`. Each person codes only their own area.

**First version only (level 1):** every client gets the same rows and the same changes.

## The steps at a glance

| # | Step | Area | Status |
| --- | --- | --- | --- |
| 0 | Project setup | Ariel | Done |
| 1 | Fields | Ariel | Done. Tests pass in Unity |
| 2 | Values as bytes | Ariel / Amir | Waiting: NetCom must be in the project |
| 3 | Transport and fake network | Amir | Done. Tests pass in Unity |
| 4 | RowStore | Ariel | Waiting: methods not designed |
| 5 | MasterList and LocalList | Ariel | Waiting: methods not designed |
| 6 | Messages | Amir | Waiting: not finalized |
| 7 | Routers | Amir | Waiting: not finalized |
| 8 | Actions | Amir | Waiting: open questions |
| 9 | Unity parts | Both | Waiting: not finalized |
| 10 | Toggle group | Ariel | Waiting: not finalized |
| 11 | NetCom | Amir | Waiting: open questions |
| 12 | Detection queue example | Both | Last |

---

## Step 0: Project setup (done)

Ariel made the folders, the module assembly and the test assembly.

## Step 1: Fields (code done)

A *field* is one value in a row, such as `IsPinned`. A *field handle* is an object that points to it.

- `Rows/RowFields.cs` and `[NotSynced]` (Ariel): find a row's fields once and remember them.
- `Rows/SyncedField.cs` (Amir): the handle. `SyncedField<DetectionRowData, bool>.Find("IsPinned")`.
- A wrong name or type throws an error. A handle used with another row class doesn't compile.

**See it work:** open `Assets/SyncedRowDemo/SyncedRowDemo.unity` and press Play.

## Step 2: Values as bytes

**Build:** one place that turns a field's value into bytes and back, and `IValueSerializer<T>` for custom types.

**Rules:** use NetCom's `Converter` format. A field whose type can't be written throws at startup.

**Test:** write each type, read it back, and get the same value.

## Step 3: Transport and fake network (code done)

A *transport* carries bytes. The module doesn't know how.

**Build:** `IServerTransport` and `IClientTransport` in `Transport/`. The fake network (loopback) goes in `ModularSyncedListTests/Loopback/`.

**Rules:** each connection gets a new number, never reused. Messages arrive in order. The receiver gets its own copy. Nothing arrives until the test calls `DeliverAll()`.

**Test:** order, disconnecting, reconnecting, and dropping a chosen message.

## Step 4: RowStore

The shared storage used by both server and client.

**Build:** rows by key, `Add`, `Remove`, `SetValue`, `Find`, sorted order, `FieldChanged`.

**Rules:** the key always comes from outside. Setting the same value does nothing. Update lookups before raising `FieldChanged`.

**Test:** every lookup and the order stay correct after each kind of change.

## Step 5: MasterList and LocalList

**Build:** `MasterList` (server) creates keys and sends changes. `LocalList` (client) takes keys from the server and sends no changes back.

**Rules:** keys are never reused. A client can't create a key.

**Test:** keys go up and are never reused; a local list applies what it is given.

## Step 6: Messages

**Build:** the message types in section 7 of `concept.md`.

**Rules:** send each change **right away**, in order. The old idea of sending once per frame is dropped. A rule-change message still has to be added to the design.

**Test:** after any set of changes, the client's list equals the server's.

## Step 7: Routers

A *router* sends each message to the right list. There is one per program.

**Build:** server and client routers; hello, join and leave.

**Rules:** the hello carries a saved id and an instance name, so a returning client is recognized. Bad messages are dropped and never crash the program.

**Test:** join, leave, reconnect, and bad messages.

## Step 8: Actions

**Build:** actions set up in the inspector, with a profile per client; requests; `CanRequest`; one action event with stages.

**Rules:** a request changes nothing on the client by itself. The server checks the row exists, then `CanRequest`. A refusal sends nothing back.

**Test:** an allowed request reaches everyone; a refused one changes nothing.

## Step 9: Unity parts

**Build:** the list definition asset, router components, and `SyncedListClient`.

**Done when:** a scene with one server and one client shows the same rows.

## Step 10: Toggle group

Controls which rows are selected, for example "only one pinned".

**Rules:** it stores no selection. A click only asks; the picture changes when the server answers. Unselect goes before select.

## Step 11: NetCom

**Build:** the server and client adapters. They belong in the module assembly, in `Transport/`.

**What we learned about NetCom:**
- Don't change NetCom, except the two additions allowed in section 7 of `concept.md`.
- Use `NetworkClientManager`. The `New` version never connects.
- Use `OnClientDisconnectNew`. The other one gives the wrong address.
- Subscribe in `Start`. Have a `NetworkDispatcher` in the scene.
- Don't call `Connect()` after subscribing; it loses the subscriptions.
- The server listens on the computer's first IPv4 address. A client with `useMyIP` uses the last. Use `NetworkTcpServer.GetLocalIPAddress()`.
- Messages can arrive out of order. How to fix it is still open in `concept.md`.
- The message has no enum fields, no public constants, and `Payload` is never null.

**Test:** include reconnecting with two real programs, which was never tested.

## Step 12: Detection queue example

**Build:** it outside the module, with new scenes. Pinned rows come first, then nearest. Actions: pin, remove, and a vehicle action.

**Done when:** server and client show the same list, and all actions work.
