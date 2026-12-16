# Connecting an agent to Lapin Dev Tasks

One-time setup of a machine, with the person present. Claude Code first, Codex below. The board's working rules are in `AGENTS.md` (read them after this). Where this file says "ask the person", stop and ask.

## What you need

- Node.js 20 or newer (`node --version`).
- The board's address, which the person tells you (`DEVTASKS_URL`, written `https://tasks.example` here).
- The person's own API key, a string starting with `dtk_`. **Never ask the person to paste it into the chat** and never write it anywhere yourself: they put it in the file below.
- `mcp.mjs`: one file, no dependencies, in this repository (`deploy/devtasks/mcp.mjs`).

Check that the machine reaches the board: `curl -s https://tasks.example/api/health` must print `{"ok":true}`.

## Claude Code

1. Save `mcp.mjs` somewhere permanent:
   ```sh
   mkdir -p ~/.config/lapin-devtasks
   cp deploy/devtasks/mcp.mjs ~/.config/lapin-devtasks/mcp.mjs     # or point the command at the clone and `git pull` for updates
   ```
2. The key goes in `~/.config/lapin-devtasks/key`: the person writes it there themselves, one line, no spaces. Then:
   ```sh
   chmod 600 ~/.config/lapin-devtasks/key
   ```
3. Register the server for every project (user scope):
   ```sh
   claude mcp add --scope user lapin-devtasks \
     -e DEVTASKS_URL=https://tasks.example \
     -- node ~/.config/lapin-devtasks/mcp.mjs
   ```
   For one project only, `deploy/devtasks/.mcp.json.example` is the same entry as a project `.mcp.json`; do not commit a `.mcp.json` to the repository root.
4. Restart Claude Code. The tools `changes_since`, `list_tasks`, `get_task`, `claim_task`, `release_task`, `create_task`, `update_task`, `update_checklist`, `complete_task`, `add_comment` and `attach_files`, and for the whiteboards `list_boards`, `get_board`, `create_board`, `add_board_items`, `connect_items`, `update_board_item` and `task_from_note`, must appear under `lapin-devtasks`.
5. Verify with `list_tasks` (and `list_boards`). An empty list is a valid answer; an error is not (see below).

The key is the person's identity on the board: what you do with it is recorded as "Claude Code (<their label>)". Never copy it anywhere else, never commit it.

## Codex (CLI, app, VS Code extension)

The same `mcp.mjs` works; nothing changes on the server. Steps 1 and 2 above are identical. Instead of step 3, add this to `~/.codex/config.toml`:

```toml
[mcp_servers.lapin-devtasks]
command = "node"
# absolute path; on Windows e.g. "C:\\Users\\<you>\\.config\\lapin-devtasks\\mcp.mjs"
args = ["/Users/<you>/.config/lapin-devtasks/mcp.mjs"]
env = { DEVTASKS_URL = "https://tasks.example", DEVTASKS_AGENT_NAME = "Codex" }
```

`DEVTASKS_AGENT_NAME` only changes the name the history shows ("Codex (ana)"); the rights are the same agent rights. Restart Codex, run `/mcp`, and `lapin-devtasks` must list its tools. Put `AGENTS.md` (this folder) where Codex reads its instructions; wherever it says "Claude", read "your agent".

On Windows the key file is `%USERPROFILE%\.config\lapin-devtasks\key`, named exactly `key` with no `.txt` (Notepad adds one: check with `Get-ChildItem`).

## Rules that are specific to Lapin

- Commits never carry a Claude co-author or a "Generated with Claude Code" line.
- Every code change in `engine/` goes to an Opus agent (`CLAUDE.md`, "Models for subagents").
- Before `complete_task`: `pnpm typecheck && pnpm test`, and `pnpm perf:guard` when the 3D view or element builds changed.
- Never paste or copy a devtasks key, into a chat, a commit, a comment or an environment variable of a build.
- The board's comments are in English.
- Finished work is a paragraph in `docs/history.md` and a row in `docs/decisions-pending.md`.

## Troubleshooting

| Symptom | Cause / fix |
|---|---|
| tools do not appear | `claude mcp list` must show `lapin-devtasks`, and `node` must be on the PATH of the shell Claude Code starts. Run `node ~/.config/lapin-devtasks/mcp.mjs` in a terminal: it waits silently (Ctrl+C) |
| `fetch failed` | the board's address does not resolve or the network blocks it; repeat the health check; try another network |
| `401 unauthorized` | the key file is missing, empty, has a trailing space, or the key was revoked. Ask the person; do not guess keys |
| `403 … Claude may not set status` | you tried `approved`. Use `complete_task` |
| `403 … sets done with complete_task` | a bare status change to `done` is refused; use `complete_task` |
| `409 … already taken by` | someone else holds the task |
| `400 blocked needs a reason` | add `blocked_reason` |
| `403 … may not delete` | by design (tasks, board items, boards); tell the person |
| `403 … only a person votes` | by design: agents do not vote |
| `409 … archived` | the board is archived; ask the person to restore it |
| `413 request too large` | a file over 15 MB, or more than 40 MB in one request |
