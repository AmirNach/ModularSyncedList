# Modular Synced List

Read [concept.md](concept.md) before any design or code work, and follow its working agreements (section 13).

**Current phase: design, plus code for finalized topics.** We are filling the gaps in `concept.md` until the design is complete. Code and tests are allowed only for the topics `concept.md` §13 lists as finalized. For everything else, don't write module code, scripts, `.asmdef`s, prefabs or scenes, and answer "how would we code this?" by describing it in `concept.md`. The full process is in [WORKFLOW.md](WORKFLOW.md); who works on what is in [WORK_SPLIT.md](WORK_SPLIT.md).

## Git: coworkers push to this repo too

- **At the start of every prompt, fetch and check** whether a coworker pushed anything new (`git fetch`, then `git log HEAD..@{u}`). If there are new commits, tell the user who pushed what, and read the changes to `concept.md` before working on it. A `UserPromptSubmit` hook in `.claude/settings.json` runs this check and reports new commits; do the check yourself if it reports nothing and you have reason to doubt it.
- **Merge, never overwrite `main`.** Before every push, fetch and bring in the coworkers' commits first (`git pull`), resolve conflicts by keeping both sides' work, and only then push. Never `git push --force` (or `--force-with-lease`), never `git reset` `main` to an older commit, and never resolve a conflict by discarding the other side. If a conflict is unclear, stop and ask the user.
- **Conflicts and core changes are told, not resolved silently.** One person can still decide their own topics (`WORKFLOW.md`). But if your work conflicts with something the other person pushed, in git or in the design, or changes the core design, stop and point it out to your user right away, so the other person hears about it. Never overwrite, revert or reword the other person's work to resolve it. If Ariel and Amir disagree, Ariel decides.
- Commit only the files the user asked for. Unity's own changes to `ProjectSettings/` and `Packages/` stay out unless the user says otherwise.

- `concept.md` is the single source of truth for the design. Use its vocabulary (section 2), and update it in the same commit as the decision or code it describes (section 14).
- After a design discussion, run `/update-concept` (`.claude/skills/update-concept/`): it proposes the `concept.md` update with a short summary and applies it only after approval.
- Items marked **Open** or **Parked** in `concept.md` are not decided. Raise them with the user instead of picking an answer silently.
- Project: Unity 2022.3.62f1. Module code goes under `Assets/`; never commit `Library/`, `Temp/`, `Logs/` or `UserSettings/`.

## Networking: use NetCom exactly as it is

The team's networking library is **NetCom** (namespace `NetCom`). The module uses exactly this library.

- **Never change NetCom's behavior.** Don't change its functions, their names or parameters, its classes, its message format, or anything about how it works; don't fork, patch or replace it. The module adapts to NetCom, never the other way round.
  - **Why:** the module will later be used in another project that already has its own NetCom. Anything that relies on a changed NetCom would break there.
  - **Only minor additions are okay:** a new value in an enum (e.g. `NetMessageID` for the module's envelope) or an `.asmdef`, which change no behavior. Each one must be easy to repeat in the other project's NetCom, so list every addition here: `NetCom.asmdef` (Dec 3, 2026).
  - If something seems to need more than that, stop and ask the user. `.claude/settings.json` denies Claude file edits to any `NetworkCommunication` folder; don't remove that rule.
- A temporary copy of NetCom is in `Assets/NetComTemp/` (in git since Dec 3, 2026, decided by Amir). `HostStubs/` holds small stand-ins for host-project types NetCom needs. The same rule applies to its `Runtime/` files.
- What the module relies on:
  - Messages are `NetMessage` subclasses marked `[MessageID(uint)]`. Every message starts with that 4-byte id, and ids are global across the project.
  - Server: `NetworkServerManager`: `SendReliable(msg, IPEndPoint)`, `Subscribe<T>(Action<T, IPEndPoint>)` (gives the sender), `OnClientConnect`, and `OnClientDisconnectNew` (the client's end point; `OnClientDisconnect` gives the server's local end point).
  - Client: `NetworkClientManager` (`NetworkClientManagerNew` never starts its TCP connection): `SendReliable(msg)`, `Subscribe<T>(Action<T>)`, `OnTcpConnected` / `OnTcpDisconnected`. Subscribe in `Start`, after the managers' `Awake`.
  - Callbacks and connect/disconnect events arrive on Unity's main thread through `NetworkDispatcher`, which must already be in the scene.
  - NetCom delivered back-to-back messages out of order in a trial. How the module handles it is **Open** (`concept.md` section 12).
- Limits to design around (see `concept.md` section 7):
  - TCP data has no length framing. Each read is parsed as whole messages, and a message split across reads is dropped. Receive buffers are 2048 bytes on the server and 100000 on the client.
  - `NetMessage`'s default `ToBytes` / `ToMessage` use reflection. The module's envelope keeps NetCom's default `ToBytes` / `ToMessage`; NetCom's own reflection is accepted as is. (The module itself uses cached reflection for row fields; see `concept.md` section 4.)
