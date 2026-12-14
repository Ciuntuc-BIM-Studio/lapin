# Lapin Dev Tasks

A small backlog board for the developer and for AI agents (Claude Code, Codex): bugs, features, tasks and questions, each with a checklist, files, links, comments and a history. A Node 22 service with **no dependencies**, tasks kept as plain files, one web page, and an MCP connector for the agents. It is Lapin's own dev tool; it is not part of the app and the app never talks to it.

Statuses: `todo` → `doing` → `blocked` → `done` → `approved`. `done` means finished and waiting for a person; `approved` is a person's decision. An agent can move a task up to `done` (only through a handoff: commit, what changed, how to verify), claim and release, comment, tick the checklist and create tasks. It can never approve, send back or delete; the server refuses those, not only the connector.

| File | What it is |
|---|---|
| `server.mjs` | the HTTP service (`node server.mjs`) |
| `app.mjs` | the routes, the keys, who may do what |
| `store.mjs` | the tasks as files: `tasks/DEV-0042/task.json` and `files/` beside it; one write chain, temp file and rename |
| `schedule.mjs` | due dates, repeats, reminders, people, private tasks (pure) |
| `notify.mjs` | optional: a blocked, done or reminder event posted to an ntfy topic or a JSON webhook |
| `ui.html` | the board (one page, no libraries) |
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
