# Lapin Dev Tasks

A small backlog board (with a whiteboard for brainstorming) for the developer and for AI agents (Claude Code, Codex): bugs, features, tasks and questions, each with a checklist, files, links, comments and a history. A Node 22 service with **no dependencies**, tasks kept as plain files, one web page, and an MCP connector for the agents. It is Lapin's own dev tool; it is not part of the app and the app never talks to it.

Statuses: `todo` → `doing` → `blocked` → `done` → `approved`. `done` means finished and waiting for a person; `approved` is a person's decision. An agent can move a task up to `done` (only through a handoff: commit, what changed, how to verify), claim and release, comment, tick the checklist and create tasks. It can never approve, send back or delete; the server refuses those, not only the connector.

| File | What it is |
|---|---|
| `server.mjs` | the HTTP service (`node server.mjs`) |
| `app.mjs` | the routes, the keys, who may do what |
| `store.mjs` | the tasks as files: `tasks/DEV-0042/task.json` and `files/` beside it; one write chain, temp file and rename |
| `boards.mjs` | the whiteboards as files: `boards/B-001.json`; patch operations, revisions, changes since, presence (in memory) |
| `schedule.mjs` | due dates, repeats, reminders, people, private tasks (pure) |
| `notify.mjs` | optional: a blocked, done or reminder event posted to an ntfy topic or a JSON webhook |
| `ui.html` | the task board and the whiteboard tab (one page, no libraries) |
| `mcp.mjs` | the agents' connector (stdio MCP), run on the developer's machine |
| `import-reports.mjs` | optional: the app's open reports as tasks (below) |
| `devtasks.test.mjs` | the tests: `node --test deploy/devtasks/devtasks.test.mjs` |
| `deploy.sh`, `docker-compose.example.yml`, `.env.example` | putting it on the server |
| `AGENTS.md`, `AGENT_SETUP.md`, `.mcp.json.example` | how an agent works on the board and how it is connected |

## Run it on this computer

```sh
export DEVTASKS_DATA_DIR="$(mktemp -d)"
export DEVTASKS_API_KEY="dtk_$(openssl rand -hex 24)"        # the owner's key: dtk_ and 24+ characters in all
node deploy/devtasks/server.mjs                            # http://127.0.0.1:3003
```

Open the address and paste the key; it stays in the browser's local storage. `curl -H "Authorization: Bearer $DEVTASKS_API_KEY" http://127.0.0.1:3003/api/tasks` lists the tasks.

## Settings

All from the environment (on the server, in `devtasks.env`):

| Variable | Default | |
|---|---|---|
| `DEVTASKS_API_KEY` | none: the service will not start | the owner's key, `dtk_…`, 24 characters or more, **secret** |
| `DEVTASKS_API_KEYS` | none | one more key per person: `ana:dtk_…,bo:dtk_…` (labels are lower case letters, digits, `._-`), **secret** |
| `PORT`, `HOST` | `3003`, `127.0.0.1` | the container sets `HOST=0.0.0.0`; docker publishes the port on the server's loopback only |
| `DEVTASKS_DATA_DIR` | `./devtasks-data` | the container: `/data` |
| `TZ` | `Europe/Bucharest` | the zone due dates and reminders are read in |
| `DEVTASKS_NOTIFY_URL`, `DEVTASKS_NOTIFY_KIND` (`ntfy` or `json`), `DEVTASKS_NOTIFY_EMAIL`, `DEVTASKS_PUBLIC_URL`, `DEVTASKS_NOTIFY_PEOPLE` | none | optional notifications (`notify.mjs`); without a URL nothing is sent |

## Keys and people

There is no sign-in other than the `dtk_` keys. Each key has a label and the history says whose browser or agent did what; one person can be removed without changing everybody's key. The owner's key is `DEVTASKS_API_KEY`; a person's key is minted on the server and copied to that person's machine only:

```sh
deploy/devtasks/deploy.sh --new-key ana        # lands in ~/.config/lapin-devtasks/keys/ana, never printed
deploy/devtasks/deploy.sh --revoke-key ana
```

An agent adds the header `X-Devtasks-Actor: claude` (`mcp.mjs` does), and with it the agent's limits apply to that key. Uploaded files are served sandboxed (`CSP: sandbox`, `nosniff`), and only images, PDFs, videos and plain text are shown inline; the rest is a download.

## Whiteboard

The **Whiteboard** tab beside the task board is a Miro-like canvas for brainstorming, shared by everyone with a key (and by agents, through the MCP tools). An infinite canvas with sticky notes, text, rectangles and ellipses, connector arrows that follow their items, a freehand pen and frames (a named area that moves its contents), with undo/redo, copy/paste, votes, export, and a link to the task board. Press `?` on the board for the shortcuts. It works on a laptop and on a tablet (one finger pans on empty canvas, two fingers zoom; the toolbar moves to the bottom on a phone). The canvas stays light in dark mode, so what is exported looks the same.

**Tasks.** On a note, "→ Task" makes a task with the note's text (title: its first line; tag `whiteboard`; context `board` and `item`), links them both ways, and the note shows the task's status from then on. The task has an "Open on the whiteboard" button. A *task card* shows a task live (its title and status): the 🔗 tool, `K`, pasting a task id (`DEV-0042`) on the board, or dropping one onto it.

**Votes** are one per person on a note, text or card (click the dot count, or 👍 in the bar over the selection); an agent cannot vote. **Export** from the bar: PNG, SVG (both draw the whole board) and JSON (the items, to keep or to process).

**Who may do what.** The same keys and roles as tasks. A person may do everything. An agent (`X-Devtasks-Actor: claude`) may create boards, rename them, add and change items and make tasks from notes, but never delete items or boards, archive, or vote: the server refuses those, not only the connector. Boards are archived (hidden, read-only, restorable), never deleted by the UI; `DELETE /api/boards/B-001` exists for a person's key, like deleting a task.

**Storage and concurrency.** One file per board, `<data>/boards/B-001.json` (items, a revision number, the last 300 history entries, the last 1000 deleted ids), written the same safe way as a task. A client never sends a whole board, only small operations, which the server applies to the current file one after another, so two people editing at once do not overwrite each other: the last writer wins *per item* (and an update only touches the fields it names). A patch is all or nothing. Limits: 5000 items per board, 200 boards, 200 operations and 4 MB per patch, 5000 characters per text (200 for a frame's name or a label), 4000 numbers per pen stroke, positions within ±1,000,000, colours `#rrggbb`.

| Route | |
|---|---|
| `GET /api/boards[?archived=1]`, `POST /api/boards {name}` | list, create |
| `GET /api/boards/B-001` | the board: `{id, name, archived, rev, items[], tasks{}, presence[]}` (`tasks`: the live status of every task a note or card refers to, as this key may see it) |
| `PATCH /api/boards/B-001 {name?, archived?}`, `DELETE` | rename (anyone), archive and delete (a person) |
| `POST /api/boards/B-001/patch {ops:[…]}` | `{op:'add', item, in?}`, `{op:'update', id, set}` (style keys merge, `null` removes one), `{op:'delete', id}`, `{op:'vote', id, on?}`, `{op:'front'\|'back', ids}`. Answers `{rev, items[], deleted[]}`: what the patch changed. An `add` without `x`/`y` is placed in free space (inside the frame named by `in`); a connector whose item is gone is removed with it; an update to an item deleted meanwhile is skipped |
| `GET /api/boards/B-001/changes?since=<rev>` | what changed after that revision: `{rev, full, items[], deleted[], tasks{}, presence[]}`; `full: true` (the whole board) when the client is older than the remembered deletions. The page polls every 3 seconds. `editing=<item id>&cx=&cy=` say what you are editing and where your pointer is, for the others' view (kept in memory for 12 seconds, never stored) |
| `GET /api/boards/B-001/history` | who changed what: one entry per patch |
| `POST /api/boards/B-001/items/<item>/task {type?, priority?}` | a task from a note |

Items: `{id, kind, x, y, w, h, z, text, style, author, createdAt, updatedAt, rev, editedBy, votes?, taskId?}`; kinds `note`, `text`, `rect`, `ellipse`, `frame`, `card` (`taskId`), `pen` (`pts`: x, y pairs as fractions of the item's box) and `connector` (`from`, `to`: `{item}` or `{x, y}`). Styles: `color`, `stroke`, `textColor`, `strokeWidth`, `fontSize`, `align`, `head` (`end`, `both`, `none`), `dash`, `bold`.

## Report intake (optional)

The app's "Report an issue" reports stay in the feedback service. `import-reports.mjs` copies the open ones to the board as tasks, once each:

```sh
DEVTASKS_URL=https://tasks.example node deploy/devtasks/import-reports.mjs            # over ssh, with DEPLOY_SERVER from .env
DEVTASKS_URL=… node deploy/devtasks/import-reports.mjs --from ./feedback-data          # a copy of the feedback data
node deploy/devtasks/import-reports.mjs --dry-run                                      # what it would create
```

Each report becomes a task with source `app`, the report's title and text, its screenshot, the tags `app-report` and `report-<n>`, and the report's number in the context; the type follows the report's kind (bug, idea → feature, question). A report whose `report-<n>` tag is on the board is skipped, so it can run again. It reads the feedback folder's files (it does not run `cli.mjs`, which would mark threads as read), and it never copies the sender's e-mail, the visitor hash or the reply thread. Answering the sender stays in `deploy/feedback/reports.sh`.

## On the server

Like `lapin-feedback` and `lapin-store`: the image is `node:22-alpine`, the files are copied to `/opt/lapin/devtasks` and mounted read-only, the data is `/opt/lapin/devtasks-data` (owned by uid 1000), the container listens on `127.0.0.1:3003` and the Cloudflare tunnel routes the board's hostname to it. The hostname is yours to choose and is never written in this repository.

1. `deploy/devtasks/.env` on this computer: `DEPLOY_SERVER=user@host` (see `.env.example`).
2. `deploy/devtasks/deploy.sh --init`: makes the folders and `devtasks.env` with an owner key generated on the server, and copies the key to `~/.config/lapin-devtasks/key`.
3. Add the service from `docker-compose.example.yml` to `/opt/lapin/docker-compose.yml`.
4. A tunnel route for the hostname to `http://127.0.0.1:3003` (Cloudflare, yours to do).
5. `deploy/devtasks/deploy.sh`: tests, copy, restart, health check.

An update is step 5 again. **Backup:** the whole state is the data folder; a nightly copy on the server, 14 days kept:

```sh
# /etc/cron.d/lapin-devtasks-backup (as root)
30 3 * * * root mkdir -p /var/backups/lapin-devtasks && tar czf /var/backups/lapin-devtasks/devtasks-$(date +\%F).tar.gz -C /opt/lapin devtasks-data && find /var/backups/lapin-devtasks -name 'devtasks-*.tar.gz' -mtime +14 -delete
```

A task can be read straight off the server: `cat /opt/lapin/devtasks-data/tasks/DEV-0042/task.json`, its screenshot beside it.
