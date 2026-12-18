---
title: Connect an AI agent
order: 129
summary: Let an AI agent (Claude Code, Claude Desktop, Gemini CLI, OpenCode with a local model, or any MCP client) work in the Lapin you have open: ? → Connect an AI agent gives the commands to copy; its edits show at once and are one undo step each.
---

An AI agent can drive the Lapin you have open, through the same commands as the interface. It reads the model, adds and changes elements, asks for quantities and drawings, writes documents and saves. What it does shows in the window at once, and **each of its edits is one undo step**, so Ctrl+Z takes it back like anything you did yourself.

The connection uses the Model Context Protocol (MCP), the standard way AI clients talk to programs, through a small script that comes with Lapin. It works with the **desktop app only**: the browser version of Lapin has no engine on your computer for an agent to reach.

## What you need

- The Lapin desktop app, **open** while the agent works. With several Lapins open, the agent says which are open and you name one (see below).
- **Node.js 22 or newer** on the computer (nodejs.org). Lapin does not install it. In a terminal, `node --version` shows what you have.
- An AI client that runs MCP servers on your computer: Claude Code, Claude Desktop, Gemini CLI, or another.

## Connect from the installed app

1. Open **? → Connect an AI agent…**, or **File → Connect an AI agent…** (the same window).
2. The window checks for Node.js on your computer and says so: **Node 22.x found**, **Node X found, 22 or newer needed**, or **Node not found** with the address to get it (nodejs.org, with a button that copies the link). The check never blocks anything: the commands below stay available either way.
3. It shows where the script is in your installed Lapin, and a command for each kind of client, with a **Copy** button.
4. **Claude Code**: copy the command and run it in a terminal. It looks like

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   with your own path (it has quotes because a path can contain spaces).
5. **Claude Desktop, Gemini CLI and other clients with an `mcpServers` setting**: copy the JSON into the client's settings file, then restart the client.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<the path shown in the window>"] }
     }
   }
   ```

   Claude Desktop reads `claude_desktop_config.json` (its Settings → Developer → Edit Config opens it); Gemini CLI reads `settings.json` in its `.gemini` folder. If the file already has `mcpServers`, add `lapin` beside the others.
6. **OpenCode, and a local model** (Ollama, LM Studio): copy the OpenCode command and run it in a terminal. It adds the same script with the **small profile**, made for models that run on your own computer (see *A local model* below):

   ```sh
   opencode mcp add lapin -- node "<the path shown in the window>" --profile small
   ```
7. Any other client that starts a stdio MCP server takes the same two parts: the command `node` and the script's path as its argument.

Then ask the agent about your model, for example "list the walls of the ground floor". A large model starts with `lapin_info`, which tells it the product, its modules and every command with its arguments; a small one searches (`lapin_find`) and reads the project's overview (`lapin_overview`) instead, which fits in far less room.

## A local model (Ollama, LM Studio, OpenCode)

An agent does not have to be in the cloud. OpenCode runs on your computer and finds the models of **Ollama** and **LM Studio** by itself, so with one of them running, a model of 14 to 32 billion parameters can work in your Lapin and nothing leaves the computer. Models that call tools well, such as Qwen3-Coder, are the ones to try; below about 7 billion the calls become unreliable.

A small model has little room to read, so the bridge has a **small profile** (`--profile small`, or `LAPIN_MCP_PROFILE=small` in the script's environment):

- 26 tools, each described in a line, in place of the whole list of commands: the model *searches* for what it needs (`lapin_find`, `lapin_describe`), reads the project in a few lines (`lapin_overview`, `lapin_elements`, `lapin_pick`) and gets every number from the engine (`lapin_aggregate`), never from its own sums.
- A tool of its own for the common edits: walls, doors, windows, slabs, columns, beams, rooms, storeys, rename, delete, move, copy to storeys and the wall type. Everything else goes through `lapin_execute`, with the command found by search.
- A failed call says what was wrong and what exists ("There is no storey G1. The storeys there are: Ground floor …"), so the model can try again rightly.

Give Ollama a context of **at least 16,000 tokens** (start it with `OLLAMA_CONTEXT_LENGTH=16384`); with its short default the model forgets the beginning of the conversation. A small model still guesses sometimes: look at what it did and undo what you do not want.

## Connect from the source folder

If you run Lapin from its source (`pnpm dev`), use the script in the repository instead, the same one the app carries:

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

The app's script is a copy of this one, made when the app is built, so the two always behave the same.

## What the agent gets

| Tool | What it does |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Search the commands by what you want to do, then read one: its arguments, an example, and which commands make what it needs. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | The project in a few lines (storeys with ids, elements by class, types); a page of elements picked by class, storey, type or conditions; counts, sums and averages worked out by the engine. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | What an element is tied to, how two elements are tied, and elements found from words ("the door on the first floor"). |
| `lapin_info` | The product, its modules, every command with the arguments it reads, the queries, and the classes with their fields. The agent calls it first. |
| `lapin_model` | The elements (id, class, name, storey, attributes), optionally only some classes. |
| `lapin_execute` | One command, for example `architecture.addWall`. Lengths are in metres. |
| `lapin_query` | A question that changes nothing: a drawing, a schedule, the elevation of the site at a point, what an element is built from. |
| `lapin_quantities` | An element's quantities. |
| `lapin_documents`, `lapin_document_export` | The project's written documents, and one written as DOCX, ODT or PDF to a path on your computer. |
| `lapin_export_jg` | The analytical model as JG Structures' exchange JSON, with the report of its checks. |
| `lapin_undo`, `lapin_redo` | One step back or forward. |
| `lapin_save` | Save the project. |

The full list, with the details of each, is in `docs/mcp.md` of the source.

## A house from a drawing (Claude Code skill)

Lapin's source has a **Claude Code skill**, *plan-to-shell*, that turns a drawing of a house plan (a PNG or JPG, a PDF, a photo of a sketch) into a model in the Lapin you have open, through the [Shell](shell.md). Claude reads the plan and its scale (a written dimension, never a guessed one), shows you what it understood in a table (axes, storeys, each room with its area, the hall, the stair, the open and glazed boundaries) and **waits for you to confirm or correct it**. Then it writes a notebook and runs it: you watch the shell in the window step by step (the body, the lines, the rooms, the walls between them, the upper floor, the style), the house is built as one group, and Claude compares it with the drawing room by room, lists the differences and proposes fixes, which it applies only when you choose them.

To use it from any folder:

1. Copy the folder `.claude/skills/plan-to-shell` of Lapin's source ([on GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) into `~/.claude/skills/` (on Windows `%USERPROFILE%\.claude\skills\`), so that you have `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Have Python 3.11 or newer on the computer (`python3 --version`). The skill uses the `lapinbim` package that comes inside the installed app; on macOS it finds it by itself, elsewhere Claude asks for the folder: the `python` folder beside the script path that **? → Connect an AI agent** shows.
3. Open Lapin with a new project (**File → New**), and, optionally, connect it as above so Claude can also read the model through MCP.
4. In Claude Code, give it the drawing and ask: *"model this house in Lapin from this plan"*, *"fă casa din planul ăsta"*. The skill starts by itself on words such as plan, drawing, sketch, shell; you can also call it by name, `/plan-to-shell`.

The notebook it writes is saved in your scripts (Script panel → **Mine**): change a number in its first cell and **Run all**, and the house follows with the same IDs. Double-click the house to change it in the shell's edit mode; **Explode** makes plain elements of it. The skill needs a Lapin recent enough to have **Add storey above** in the shell; with an older one it says so.

## Several Lapins open

With one Lapin open the script finds it by itself. With several, the agent's reply lists them; to pick one, set an environment variable for the script: `LAPIN_PROJECT` (a part of the project's name or path) or `LAPIN_PORT`. In Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<path>"
```

In an `mcpServers` setting, add `"env": { "LAPIN_PROJECT": "House" }` beside `command` and `args`.

## Good to know

- The agent only reaches Lapin on **your own computer**: the engine listens on 127.0.0.1 and nothing is sent anywhere by the script. What the AI client itself sends to its provider is that client's matter, so read its terms before you let it see a project that is confidential.
- An agent can make mistakes. Look at what it did, and undo any step you do not want.
- This is separate from the **CDE server's MCP address**, which lets an AI client reach a project's documents and issues on Atrium Server, with no Lapin open. That one is set up in [Working on a CDE server](cde-server.md).

From a Python notebook instead of an agent, see [Jupyter notebooks](python.md#jupyter-notebooks): the same Lapin can be driven by both at once.
