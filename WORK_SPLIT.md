# Work split: Ariel and Amir

Last updated: Dec 3, 2026

How the two of us work on ModularSyncedList in parallel without getting in each other's way. `concept.md` is still the single source of truth for the design; this file only says who works on what.

**Where things stand:** the design is in `concept.md`. No module code exists yet. **Code is allowed only for finalized topics** (`concept.md` §13, `WORKFLOW.md`); everything else stays design only until we agree the design is complete. Each of us writes code only in our own folders below.

---

## Who does what

| | Ariel | Amir |
| --- | --- | --- |
| Area | **Core data** | **Networking** |
| What | The list class and internal row key; `Add` / `Remove` / `SetValue` and `FieldChanged`; lookups and `Find`; the derived `order`; fields (cached reflection, `SyncedField<T>` handles, value serializers) | The transport and its NetCom adapter; the loopback transport for tests; the module's message envelope; NetCom's limits; the Router and routing several lists |
| Folder | `Assets/ModularSyncedList/Core/` | `Assets/ModularSyncedList/Transport/` and the NetCom adapter's folder |
| `concept.md` sections | 4, 5, 8 | 7 (networking, several lists, threading), and his items in 12 |

---

## Amir: networking design topics, in this order

Each topic ends as a decision written into `concept.md` §7 (or §12 **Open** if it isn't settled), through `/update-concept`. Code only once a topic is finalized (`concept.md` §13); the transport (topic 1) already is.

1. **The transport: done.** Decided in `concept.md` §7, "Transport": two interfaces (`IServerTransport`, `IClientTransport`), connection ids mapped to client ids by the server Router, no `SendToAll`, a queued loopback with `DeliverAll()`. Ariel can now design on top of it.
2. **Getting back in sync after a lost message: set aside.** The module assumes NetCom doesn't lose messages (Ariel, Dec 1, 2026).
3. **The server's shared receive buffer: set aside,** for the same reason.
4. **Message sizes: set aside,** for the same reason. Messages are still kept small (the `FieldsChanged` budget in §7).
5. **The message catalog: done.** Decided in `concept.md` §7, "Message catalog": 13 message types in one `SyncedListMessage` envelope, a generic `FieldsChanged` that carries many rows and fields in one message, every change sent right away (the earlier once-per-frame batching was dropped), and action ids from an FNV-1a hash. Still **Open**: the `args` layout of `Request` and `Perform`.
6. **Message envelope and NetCom id.** One `NetMessage` type for all module traffic (list id, message type, payload) is the current proposal. Which NetCom message id the module takes, and how a project avoids a clash, is **Open**.
7. **Client identity and reconnect recognition.** Decided: the transport gives connection ids, and the server Router maps them to client ids from a hello on Router id `0`. Still **Open**: what the hello carries, so a returning client is recognized (NetCom's port changes on every reconnect, and several clients can share a machine). Note that NetCom's "send to all except" filters by IP address, so "everyone except the sender" needs one send per recipient.
8. **Where the NetCom adapter lives** (**Open** in §12; NetCom has no `.asmdef`), and **which NetCom client manager** the adapter uses: `NetworkClientManager` or `NetworkClientManagerNew`. The server adapter maps NetCom's `IPEndPoint` to a connection id only; mapping to the client id is the Router's job (topic 7).
9. **Smaller points:** reliable (TCP) sends only, no UDP; how long the server keeps a disconnected client's reconnection data.
10. **Router and routing several lists: done.** The decisions are in `concept.md` §7, "Several lists on one connection": one Router per process (no singleton), list ids from an FNV-1a hash of the list name, `ScriptableObject` list definitions, server lists from the inspector only, and joining and leaving per `SyncedListClient` component.

### For Amir: what to add from Ariel's sort and filter decisions (Dec 1, 2026)

Ariel decided how sort and filter rules work (`concept.md` §10, "Order"): **the server sends rules, never an order.** Every client runs the shared rule on its own rows. A rule can change while running, through a client request, and the server decides whether it applies to all clients (it becomes the list's **current rule**) or only to some (level 2, stored per client like overrides). What this needs from your side:

1. **A new message in the catalog: rule changed** (server → client). Payload: which rule, and its values (e.g. "max distance: on, 150"), never an order or a list of keys. Sent to every client when the current rule changes, or only to the clients a per-client rule applies to.
2. **The full send carries the rules before the rows** (join and reconnect): the list's current rule, and at level 2 the client's own saved rules, so the client sorts and filters the rows as they arrive.
3. **The wire layout of a rule** (how its name and values are written). Opinion: the same way as action arguments (step 2 of the actions topic below), so rules, arguments and fields share one serialization path.
4. **Actions topic:** a rule change is an action whose effect isn't a field change. Add it as a fourth case in step 8: a client requests "sort everyone by distance", the server checks it and decides all or some.
5. **Level 2, for later:** a client that wants to keep its own rule after a rule change sent to all reacts with a saved declaration (the same as for fields), so a "declare rule" client → server message joins `DeclareFields` / `DeclareRemove` in the parked level 2 messages.

### For Amir: Ariel's answers to your Dec 2 changes (Dec 3, 2026)

1. **Declarations that change row fields at level 1: allowed.** An unsaved declaration may change a row field on that client (e.g. a local pin) until the server changes that field or the client reconnects. Level 1 means the server keeps nothing per client. Your Open item is closed; see `concept.md` §7, "Declarations and requests". No startup check in the client Router.
2. **Messages out of order: set aside.** The module assumes NetCom delivers in order, as it assumes no loss. No `Seq` in the adapters. Your trial result is kept under Parked in §12.
3. **Row type in the field handle: confirmed.** Items in Ariel's sections (4, 5, 8) wait for her answer before they're written as decided.

### For Amir: Ariel's core topic 4 decisions that touch your side (Dec 3, 2026)

Details in `concept.md` §4 ("Shared bookkeeping", "Field entries") and §5 ("The list methods").

1. **Your `FieldsChanged` reading sketch (§7) changes, the layout doesn't.** The module builds a typed `FieldEntry<TRow, TValue>` per synced field at startup (reflection, once). The Router calls `entries[name].ReadAndSet(store, key, data, ref index)` instead of reading an `object` and calling an untyped `SetValue`. A note is under your sketch.
2. **The declaration message:** Ariel agrees with your `Declare` with `Request`'s layout, plus a saved/unsaved flag. The action sends it, never `SetValue` / `Remove`. Please confirm and add it to the catalog.
3. **`FieldChanged` is typed per field** (`list.ListenTo(handle, listener)`), with no general event. Outside systems never touch module types: the list implementation relays what they need as its own plain C# events. This fits your "Action events" and "outside systems stay separate".
4. **`LocalList.SetValue` / `Remove`** change only that client and never send. `LocalList` has no `Add`. Its `internal` `Apply...` methods are what your client Router calls.
5. **New terms in §2:** "Field entry", "`SyncedListView` / `SyncedRowBindings`".
6. **Your §12 item "UI binding" is decided** (Ariel, with the team leader's suggestion): optional module components in a new `UI/` folder (`concept.md` §1, §5, "UI binding"). Display only: a click goes through an action.
7. **The list events** (§5, "The list methods"): `RowAdded(key)`, `RowRemoved(key, row)`, `OrderChanged(order)`, each raised last. `Add` copies the row, so no row reference leaves the module, and `Add` / `SetValue` throw on `null`.

### Amir's next topic: actions, end to end, step by step

`concept.md` says **what** actions are (§7, "Declarations and requests", "Requests", "Who receives a message") and has the messages for them (`Request`, `Perform`), but not **how a list implementation writes one** or what the server does when a request arrives. This is the biggest piece nobody has designed yet. Ariel is on core topic 3 (the list classes) meanwhile; nothing here waits for her. Work through the steps in order: each is a question with an opinion to start from. Each answer goes into `concept.md` §7 (or stays in §12 **Open**) through `/update-concept`. No code until actions are finalized (`concept.md` §13).

**Assume NetCom doesn't lose messages** (Ariel, Dec 1, 2026). Lost-message handling is not part of this topic.

**Done when:** §7 shows how a list implementation defines an action, its arguments and its server check; the path of a request from button press to every client's screen; and §12 "The `args` layout of `Request` and `Perform`" and "Where per-client action configuration comes from" are closed or explicitly parked.

1. **Defining an action.** What does a list implementation write to add an action, and where does it go (in the list definition asset, in code next to it, or both)? It needs a name (its id is the name's hash), declaration or request, and what runs on the server. Opinion: a small class per action, registered with its list at startup, so the server and every client find it by id; sketch it for the detection queue's "pin".

2. **Arguments.** How an action declares its arguments and how they're written into `Request` / `Perform` (§12 Open). Opinion: reuse what fields already have (§4): an action's arguments are a small class whose public fields are written with the same type `switch`, the same `Converter` calls and the same cached reflection as row fields, so there is one serialization path, not two. Decide what happens for an action with no arguments or only a row key.

3. **The server receiving a request.** From the `Request` bytes to the change: find the list, find the action by id, read the arguments, check, run. Decide:
   - what the server-side code of an action receives (client id, row key, arguments, the server list);
   - the checks: the module's own (the row still exists, §7) and the list implementation's;
   - a rejection is silence (§7), but is there a debug log?
   - The action changes data only through the server list's `SetValue` / `Add` / `Remove` (Ariel's topics 3 and 4); those changes go out by themselves as `FieldsChanged` / `RowsAdded` / `RowsRemoved`, right away (§7, "Message catalog"; §5, "The list methods"). Treat them as given.

4. **Who may send what.** §12: "Where per-client action configuration comes from, and whether the server checks a client's authority" (example: only client 1 may remove rows). Opinion: the server always checks (principle 2, the server decides); decide where the per-client rule comes from (the definition asset, a server callback, or the hello's client identity from topic 7), and whether a client's UI learns what it may send (e.g. to hide a button).

5. **`Perform`: side effects that aren't data.** Example: the detection queue's vehicle action runs once, only on the requester. Decide how a client registers what runs for a `Perform`, how the server's action asks for one and picks its recipient, and the order of the messages one action sends: data messages first, then `Perform`, so the side effect sees the updated row. Opinion: yes, data first.

6. **Declarations at level 1.** §7 says a declaration "reports to the server", but at level 1 the server keeps nothing per client. Does an unsaved declaration send anything at all? Opinion: no message at level 1; saved declarations (`DeclareFields`, `DeclareRemove`) wait for level 2, and the action definition only needs a place to say "saved" so level 2 can plug in.

7. **Changes the server starts itself** (an input, a timer). Do they go through the same action path, or straight to the server list? Opinion: straight to the server list; the outgoing messages are the same either way, and actions stay a client thing.

8. **Walk through three real cases end to end** to prove the design, on paper: the shared pin with the toggle group (§8, a request; check with Ariel, since the toggle group is her section), the vehicle action (a request plus a `Perform` to the requester only), and "sort by distance" (an unsaved declaration). Each one: what the developer writes, what is sent, what every client sees.

### What to read
- `concept.md` §1–2 (what it is, terms), §3 (principles), §7 (actions, NetCom, several lists, threading), §12 (your Open items).
- From §4 you only need: fields are identified by **name**, and the module reads and writes row fields with **cached reflection** (decided Nov 30, 2026; builds use Mono). "Field values as bytes" in §4 says what's decided about serialization; your message layout (using NetCom's `Converter`) is still your proposal in §12, updated to fit.
- You can skip §8 (toggle group) and §10–11 for now.

### Not yours for now
- **Which value types exist and how a field's value is found.** That's fields (Ariel, §4). The message layout (using NetCom's `Converter`) is yours.
- Anything inside `Assets/ModularSyncedList/Core/`.

---

## Ariel: core data, in this order

Topics still to discuss before coding (topic 1, layout, and topic 2, fields, are decided and in `concept.md`):
3. **Done (Dec 2, 2026).** One list class for both sides: decided in `concept.md` §5, "The three list classes": a shared `RowStore<TRow>` owned by `MasterList<TRow>` (server) and `LocalList<TRow>` (client); only `MasterList` creates keys, and a client takes them from `RowsAdded`.
4. **Done (Dec 3, 2026).** `Add` / `Remove` / `SetValue` and the events they raise: the list methods, typed `FieldChanged`, field entries, row and order events, copy on `Add`, and the optional UI binding components (`concept.md` §4, §5). The client "accept this change?" check is parked with level 2.
5. Lookups: declaring them, `Find`, empty sets.
6. Order: the compare function, when re-sorting happens, and the details of top N. (Partly decided Dec 1, 2026: rules are shared and sent, orders never are; `order` is kept up to date on both sides; rule changes while running. See `concept.md` §10, "Order".)
7. Tests: what the first tests must prove.

No networking code in the core. The core never references NetCom or a transport.

---

## The shared contract: the transport (decided)

The boundary between our two parts is decided and lives in `concept.md` §7, "Transport": `IServerTransport` and `IClientTransport`. The core sits above them and never sees NetCom; the networking side sits below them and never sees rows. Ariel's original single `ITransport` was replaced: a client got its own interface, ids are connection ids (the server Router maps them to client ids), and `SendToAll` was dropped. The transport is finalized (`concept.md` §13), so these interfaces can be written now in `Assets/ModularSyncedList/Transport/`, and the loopback in `Assets/ModularSyncedListTests/Loopback/`.

---

## How we work together

- **One branch each.** Work on your own branch (e.g. `core-data`, `networking`) and merge into `main` through a pull request. Don't push straight to `main`.
- **Pull before you start,** and before editing `concept.md`.
- **`concept.md`:** edit your own sections. A change to the other person's section, or to §2 (terms), gets a heads-up first. Keep commits small so merges stay easy. Use `/update-concept` after a design discussion.
- **NetCom is never changed** (see `CLAUDE.md`).
- **One person can decide.** The owner of a topic can settle an Open item alone, then tells the other. If the other disagrees, it goes back to **Open**.
- **Update this file** when the split changes.
