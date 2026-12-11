# The MCP bridge and small local models (decision 2743)

Proposed, 11.12.2026. Asked for by the user: how to make the MCP bridge, and work with small local models (OpenCode, Ollama, LM Studio), better, and whether a graph index like CodeGraph can help. Nothing here is built.

## 1. The problem

`scripts/lapin-mcp.mjs` gives an agent a handful of generic tools (`lapin_info`, `lapin_model`, `lapin_execute`, `lapin_query`, `lapin_quantities`, and a few more; `docs/mcp.md`). That suits a large model with a big context. A model of 7–32B parameters running locally has 8–32k tokens of context and picks arguments less reliably:

- `lapin_info` returns every command with its arguments. The catalogue (`engine/src/Platform/Lapin.Protocol/catalogue.json`) holds **1,155 commands and 475 queries**, about 370 KB of JSON, far more than a small context can take.
- `lapin_execute {cmd, args}` takes free arguments: a small model guesses a command name, forgets an argument or gets a unit wrong.
- `lapin_model` returns whole entities; on a real project that is the end of the context.
- An error says what went wrong, not what to try next.

The in-app assistant (`docs/plan-assistant.md`) already answers this for questions and reports: eight tools, results ≤ 6,000 characters, paging, Ollama. This plan brings the same discipline to the MCP bridge, which is what OpenCode, Claude Code and any other agent use, and shares one layer between the two.

## 2. Principles

- **Ask, don't carry.** The agent never holds the catalogue or the model; it queries a small index and gets back a few lines. The same idea as CodeGraph for code: the index is built once, the questions are structural, the answers are short.
- **Derived, not stored.** The command graph is generated from the catalogue at build time and the model graph is read from the open project on each ask (the standing rule: what can be worked out is derived).
- **Extend, never break.** Today's tools and their replies stay as they are (`lapin_info`, `lapin_execute`…). Everything new is added, and a **profile** chooses what an agent sees.
- **Same engine, same undo.** Every edit is one command through the dispatcher, one undo step, whatever the profile. A guest of a shared session still only runs `EngineDispatcher.AllowedRemote`.
- **Measured.** No stage is "done" without the evaluation of §6 on at least two local models.

## 3. The command graph (the CodeGraph idea applied to Lapin)

Nodes: commands, queries, element classes, parameters, modules. Edges: *creates* (a command → the class it makes), *reads/needs* (a command → the class or parameter it works on), *requires module* (from `module.json`), *often after* (taken from the command groups and the recorder's sequences, only where there is evidence), *same family* (the prefix, `architecture.add…`).

Built by `scripts/command-catalogue.mjs` beside the catalogue (the same source of truth, `node scripts/command-catalogue.mjs --check` keeps it fresh), as a compact file the bridge loads: names, one-line labels, argument names and types, the `// catalogue` notes, the returns, a short example per frequent command. No second place to edit.

Tools it gives (all read-only, every reply ≤ ~1,500 characters):

| Tool | What it does |
|---|---|
| `lapin_find` `{query, kind?, module?, limit ≤ 8}` | The commands and queries that fit a request in words ("add a door to a wall", "wall length"): name, label, one-line signature. A lexical index first (names, labels, argument names, synonyms), embeddings only if the evaluation shows it needed. |
| `lapin_describe` `{name}` | One command: arguments with types, units, defaults and notes, what it returns, an example call, the modules it needs, and the usual commands before and after it. |
| `lapin_related` `{name}` | Its neighbours in the graph: what makes the thing it needs, what to run next. |
| `lapin_classes` `{filter?}` | The element classes and their fields, paged. |

Only the modules of the open product are indexed, so a small edition shows a small catalogue.

## 4. The model graph (the open project)

The IFC model is already a graph (elements, objectified relationships, spatial structure, types, layer sets). The bridge exposes it as short questions instead of dumps. The in-app assistant's tools (`model_overview`, `list_elements`, `get_element`, `aggregate`, `property_names`, schedules) are the pattern; they move to a shared module, `ui/src/assistant/tools.ts` today, so the bridge and the panel call the same code and agree on every number.

| Tool | What it does |
|---|---|
| `lapin_overview` | Project, storeys with counts by class, types with use counts, materials, selection size. About 1 KB. |
| `lapin_elements` `{filter, fields, sort_by, offset, limit ≤ 50}` | A page of elements, with a total and `next_offset`. |
| `lapin_neighbors` `{id, relation?}` | What an element touches or is built from, hosted in, joined to (`core.dependents` and the spatial structure). |
| `lapin_aggregate` `{filter, group_by, metrics}` | Counts, sums, min and max computed by code, never by the model. |
| `lapin_path` `{from, to}` | How two elements are related (storey, room, host, join), when they are. |
| `lapin_pick` `{text}` | "the wall in the kitchen": a match over names, rooms, types and storeys, returning ids with the reason; the model confirms before acting. |

Results are capped (≤ 6,000 characters, paging, `truncated`) as in the assistant.

## 5. High-level tools and the profiles

**Typed tools generated from the catalogue.** For the 30–40 commands most used (walls, openings, slabs, rooms, dimensions, types, selection) the bridge makes a tool of its own with a strict schema from the catalogue: `lapin_add_wall {from:[x,y], to:[x,y], type?, storey?}`, `lapin_add_door {wall, offset, type?}`… Which commands get one is a list in `scripts/lapin-mcp-tools.json`, not code; adding a command is adding a line. They call the same command as `lapin_execute` would.

**Reply shape.** Every write replies `{ok, ids, summary}` in a line or two, and every failure `{ok:false, error, hint}` where the hint carries the command's signature (the schema of the argument that failed) and the closest other command by name. A small model repairs a call when it is told how.

**Dry run.** `lapin_execute {…, dryRun:true}` runs the command in a transaction and rolls it back, returning what it would make (count and ids' classes, warnings). Plan → check → apply is then possible without changing the project. (Engine side: the session already runs each command in one transaction; dry-run is the rollback with the diff kept.)

**Profiles.** `lapin-mcp.mjs --profile full|small` (or `LAPIN_MCP_PROFILE`), default `full` = today's tools plus the new read-only ones. `small` exposes only: the find/describe/related trio, the model graph's six, the typed tools, `lapin_undo`, `lapin_save`. Fewer than 25 tools and short descriptions, about 3k tokens in all. `lapin_info` is not in `small` (it is the 370 KB problem).

**A short instruction file.** `docs/mcp-agents.md` carries a ready `AGENTS.md`/rules text under 1.5k tokens: metres and m², the plan's axes, find → describe → act → check, always `aggregate` for numbers, dry-run before a big batch.

## 6. Evaluation (before and after every stage)

`scripts/mcp-eval/`: 20–30 tasks on a fixed small project (draw a room of walls, add two doors of given width, rename a type, count windows per storey, total wall length, place a dimension, change a layer, find "the wall in the kitchen"), each with a check run by the engine (counts, lengths, a query), not by reading the model's words. A runner drives a model through the bridge (an OpenAI-compatible endpoint: Ollama, LM Studio; the agent loop is a small script of ours, not OpenCode itself, so the result is repeatable) and records per task: solved or not, number of calls, tokens in and out, wall time, the first wrong call.

Models to measure: Qwen3-Coder 30B and Qwen3 14B, GPT-OSS 20B, Gemma 12B (the assistant's models, `docs/plan-assistant.md`), and one large model as the reference. Reported per profile (`full` today, `small` new). The target: at least 80 % of the tasks solved with a 14B model in `small`, and no task needs more than 8 calls.

## 7. Stages

1. **S0 – the baseline. Harness and first numbers done (11.12.2026, §7a); the other models and three runs each are left.** The evaluation harness and the task set, run against today's bridge on local models. (No engine change.)
2. **S1 – the command graph. Done (11.12.2026).** `scripts/lapin-mcp-graph.mjs` (the index made from the catalogue when the bridge connects, nothing stored), `lapin_find`, `lapin_describe`, `lapin_related`, the hint on errors, empty arguments left out, curated examples in `scripts/lapin-mcp-examples.json` (each checked against the engine; a test keeps their names real), copied into the app with the bridge. Tests: `scripts/lapin-mcp-graph.test.mjs` (in `pnpm test:catalogue`).
3. **S2 – the model graph. Done (11.12.2026), the code not yet shared.** `scripts/lapin-mcp-model.mjs`: `lapin_overview`, `lapin_elements`, `lapin_aggregate`, `lapin_neighbors`, `lapin_path`, `lapin_pick`, over `doc.snapshot` and `quantities.many`; the assistant's rules (class in words, storey by name, a field is a quantity, an attribute or a parameter, a measure written "900 mm", sums by code) written again in plain JavaScript because the bridge has no dependencies and `ui/src/assistant/tools.ts` is tied to the interface's model state; `scripts/lapin-mcp-model.test.mjs` has the same cases. Left: one shared pure core for both (the assistant's tests as the check), and a lighter engine query than `doc.snapshot` for a big model (the bridge reads the whole snapshot on each ask).
4. **S3 – typed tools and the `small` profile. Done (11.12.2026).** `scripts/lapin-mcp-tools.json` (13 typed tools, drawing and editing: walls, doors, windows, slabs, columns, beams, rooms, storeys, rename, delete, move, copy to storeys, wall type; each one command, its checked against the catalogue by `scripts/lapin-mcp-tools.test.mjs`), `scripts/lapin-mcp-tools.mjs`, `--profile small` or `LAPIN_MCP_PROFILE=small` (26 tools in one line each, no `lapin_info`, `lapin_model`, documents or exports; `lapin_execute` stays for the rest), the profile's `instructions`. Views, sheets and schedules wait for the answer to §9, question 1.
5. **S4 – dry run. Done (11.12.2026), with no engine change: the engine already had it.** `doc.preview {command, args}` (decision 1792, `Session.Preview`) runs a command on a copy of the model inside a transaction it gives back, and answers `{changed, removed}` or `{problem}`; nothing changes and there is no undo step (checked: the model is as it was after a preview). The bridge's `lapin_execute` takes `dryRun: true` and answers in a few lines what would be created (by class), changed (the properties that differ, from → to) or removed (`previewSummary`, tested), and the `small` profile's instructions tell the model to use it for a big or risky change. The Python package has `lapin.preview(command, args)` (docs/python.md, tested against the engine).
6. **S5 – guides. Done (11.12.2026).** `docs/mcp.md`, `docs/user/mcp.md` and `docs/user/ro/mcp.md` (the OpenCode step, a section *A local model*, the new tools in the table); Help → Connect an AI agent… has an *OpenCode and local models* section with `opencode mcp add lapin -- node "<path>" --profile small` (`openCodeCommand`, tested; two strings in all 16 languages). The command, not a settings file: OpenCode's JSON has changed shape between versions (its current docs put servers under `mcp.servers`, older ones directly under `mcp`), while its CLI writes the shape it reads; Ollama and LM Studio models are found by OpenCode itself. No guide scene: none drives this dialog.
7. **S6. Done in part (11.12.2026).** *Embeddings for `lapin_find`*: `scripts/lapin-mcp-embed.mjs`, off by default, on with `--embed [model]` or `LAPIN_MCP_EMBED=<model>`: a local Ollama's embedding model (`nomic-embed-text` by default), the address loopback only (a far one is refused), the vectors cached in a file by the texts' hash, each command embedded as its name, label and argument words (never project data); the lexical and the semantic rankings fused by reciprocal rank; Ollama missing or failing leaves the lexical result. `lapin_pick` (element names) is not embedded: it would send the project's names to a model, and the words match well already. *Measured* (`node scripts/mcp-eval/find-eval.mjs`, 30 requests worded as people word them, `nomic-embed-text`): the command asked for is among the 8 results for **21 of 30** with words alone and **24 of 30** with the meaning fused in (top 3: 17 → 22), at a cost of the first place (15 → 12 of 30); a heavier weight on the words gave back first places and lost the gain (22 of 30 in the 8). Not done: the graph of sequences from the Python recorder (there is no recorded data of users' sequences to build it from, and a graph made of guesses would only repeat the names), and a CodeGraph index of this repository for agents that develop Lapin (the user's own tool setup; the freeze of 02.12.2026 says to index once, without the watcher, and outside the repository's worktrees).

## 7a. Results so far (11.12.2026)

Harness: `scripts/mcp-eval/` (`node scripts/mcp-eval/run.mjs --model <ollama model> [--bridge <script>] [--hide <tools>] [--tasks …]`; its own engine on port 47830 and a fresh user folder; 14 tasks, checked by reading the engine). Model `qwen3-coder:30b`, `num_ctx` 16384, temperature 0.1, Apple silicon. One run each, so a task or two of noise (two identical runs gave 9 and 8).

| Bridge | Solved | Calls | Tokens in / out |
|---|---|---|---|
| S0, the bridge as it was (`lapin_info` and the generic tools) | **3 / 14** | 27 | 128k / 11k |
| S1, `lapin_find`, `lapin_describe`, `lapin_related`, hints on errors | 8–9 / 14 | 63–65 | 221–226k / 5–6k |
| S1 + empty arguments dropped, `add` as a verb, verified examples | **11 / 14** | 47 | 171k / 5k |

What the old bridge did: `lapin_info` filled the context (the first call alone read ~9,800 tokens of 16,384), and the model then guessed one call or none. Still failing: *slab* (the points as objects instead of pairs), *total length* and *wall types* (sums and lists the model should not do in its head: S2's `lapin_aggregate` and `lapin_elements`). The numbers are one model and one run: S0 stays open until the same is measured on two more models (Qwen3 14B, GPT-OSS 20B, Gemma 12B) and each task three times.

Three runs of each task (`--repeat 3`, 42 runs), same model and settings:

| Bridge | Solved | Calls | Tokens in / out |
|---|---|---|---|
| S1 | 31 / 42 (74 %) | 137 | 481k / 15k |
| S1 + S2 (the model graph) | **34 / 42 (81 %)** | 162 | 794k / 8k |

S2 fixed what S1 could not: the total length (0 → 3 of 3) and the slab (0 → 3 of 3, with the engine's points read from `{x, y}` objects) and the storey (1 → 3), and the model writes less (8k tokens out against 15k). It cost 65 % more tokens read: the bridge now offers 17 tools, and their definitions are sent with every call (about 5,000 tokens a round against 3,400), which is S3's `small` profile to answer. Still open: *wall types* (0 of 3: the model asks `lapin_elements` for types instead of searching for the command, `types.list`; a fresh project has no type elements) and *move* (0 of 3 in this run: it chose `drafting.transform` over `element.transform`, and the empty `{ids: []}` reply passed as success: now the reply carries a warning). Three runs of one model is a direction, not a proof (S0 stays open for more models).

The `small` profile (S3), three runs per task, same model:

| Bridge | Main set (14 tasks) | Calls | Tokens in | Held-out set (3 tasks) |
|---|---|---|---|---|
| S1 | 31 / 42 (74 %) | 137 | 481k | – |
| S1 + S2, `full` | 34 / 42 (81 %) | 162–166 | 794–822k | 3 / 9 |
| **`small`** | **42 / 42 (100 %)** | 90–102 | 480–536k | **6 / 9 (67 %)** |

The main set holds what the typed tools were made for (draw, move, rename, delete, count…), so its 100 % shows the tools work, not that a model copes with anything. The held-out set (`--set extra`: change a wall's height, rotate a wall, add a stair) has no typed tool, so the model must find the command: `small` solves 6 of 9 against 3 of 9, with the instructions the profile sends at start and an example per command. The stair (1 of 3) and the rotation (2 of 3) are where a model still guesses arguments. Two things made the difference that are not tools: the working order in the MCP `instructions` (look before you write, never invent an id, "the wall" is already there, numbers from `lapin_aggregate`), and an error that lists what exists ("There is no IfcBuildingStorey G1. The IfcBuildingStorey there are: Ground floor (id …)"). An early "nothing was changed" warning on an empty `ids` reply was wrong (a move returns no new ids) and made the model move twice; it is gone.

## 8. Not in this plan

- **CodeGraph on Lapin's own repository** for agents that develop Lapin: it works through its own MCP server and is the user's own tool setup. It is not shipped with Lapin. Caution from 02.12.2026: the watcher held worktrees open and filled the vnode table; use worktrees outside the repository, or index once without the watcher.
- A new protocol or a hosted model: the bridge stays stdio, local, loopback.
- Letting an agent design: the assistant's rule stays; the bridge's write tools are the user's own commands, run at the user's request.

## 9. Questions for the user

1. Should the typed tools of §5 cover only drawing and editing the model, or also views, sheets and schedules in the first round?
2. Is a dry-run in the engine (S4) worth its engine change now, or should S1–S3 be measured first?
3. Which local models do you actually run, so the evaluation uses them?
