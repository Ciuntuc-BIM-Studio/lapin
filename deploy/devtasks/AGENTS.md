# Working on the Lapin dev-task board

Your work comes from the Lapin dev-task board (`deploy/devtasks`), reached through the `lapin-devtasks` MCP tools. The repository's own rules are in `CLAUDE.md` (read it first); this file is the board's part. Setup for a machine: `AGENT_SETUP.md`.

Tasks have ids like `DEV-0042`, a type (bug / feature / task / question), a priority, files (often screenshots), links, comments and a history. Statuses:

`todo` → `doing` → `blocked` → `done` → `approved`

`done` means *finished, waiting for a person to check*. `approved` means a person checked it. **You never set `approved`**, and you reach `done` only through `complete_task`.

## Tools

| Tool | Use it for |
|---|---|
| `changes_since` | what happened since your last session: new tasks, comments, approvals, send-backs. **Call it first** |
| `list_tasks` | the open backlog; filter by `status`, `type`, `tag`, free text `q`; `all: true` includes approved tasks |
| `get_task` | everything about one task. Screenshots come back as images: **look at them**. Attachments are also saved under `~/.cache/lapin-devtasks/<id>/` |
| `claim_task` / `release_task` | take a task before working on it / give it back if you stop |
| `update_checklist` | add acceptance criteria; tick them (`check: ["c1"]`) only when actually met |
| `update_task` | status (`todo`, `doing`, `blocked` only), priority, type, title, description, tags, links. `blocked` needs `blocked_reason` |
| `add_comment` | findings, progress, which commit |
| `attach_files` | screenshots, logs, a diff (project or temp files only) |
| `create_task` | a follow-up or a question for the team; `checklist` = acceptance criteria |
| `complete_task` | finish: commit hash, what changed, verify steps → status `done` |

## Working loop

1. **Start every session with `changes_since`.** A task you handed off may have been sent back; its comment says what is wrong. Handle send-backs before new work.
2. **Claim before you work** (`claim_task`), then read the whole task with `get_task`: description, comments, screenshots. If the claim is refused (`409`), someone else is on it: pick another task.
3. **Work against acceptance criteria.** If the task has none, add them with `update_checklist` first. Tick an item only when it is really met.
4. **Follow the repository's rules** (`CLAUDE.md`):
   - Every code change in `engine/`, geometry, licence and architecture goes to an Opus agent ("Models for subagents"); interface code, docs, translations and tests may go to Sonnet.
   - Commits never carry a Claude co-author or a "Generated with Claude Code" line. Add files by explicit path. Commit on a branch, not on `main`, unless the person says so, and never push unless asked. The subject starts with the task id (`DEV-0042: …`).
   - New interface strings go in all the languages of `ui/src/i18n`; a change users see updates its page in `docs/user` and `docs/user/ro` and its scene.
5. **Check before you finish.** Run `pnpm typecheck && pnpm test`, and `pnpm perf:guard` when the 3D view or element builds changed. If one fails, fix it or say so in the handoff; never claim it passed when it did not.
6. **Record the work.** A finished piece of work is a paragraph at the end of `docs/history.md` and a row in `docs/decisions-pending.md` (next free number, renumber nothing), not a note in `CLAUDE.md`.
7. **Finish with `complete_task`**: the commit hash, what changed, and steps a person can follow to verify it. That is the only way to reach `done`.
8. **Stuck?** `update_task` with status `blocked` and a `blocked_reason`: `decision`, `access`, `provisioning`, `client` or `other`, plus exactly what is missing and who can unblock it. Then move on.

## Rules

1. **You never approve and never delete** a task, file or comment. The server refuses both. If something must go (for example a screenshot with personal data), tell the person.
2. **Every comment names evidence**: a file and line, a commit, a log line, a screenshot. "Fixed" alone is not a comment.
3. **One task, one thread.** A second problem found while fixing one becomes a new task (`create_task`), linked in comments.
4. **No duplicates.** Before `create_task`, search with `list_tasks` and `q`; comment on the existing task instead.
5. **Read the report's context.** A task imported from an in-app report has the tags `app-report` and `report-<n>` and a `context` (app version, page, screen). Repeat it in your first comment: it tells you whether the person was on an old build.
6. **Attach only project or temp files.** Never `.env`, `.git`, keys, or anything from `~/.ssh` or `~/.config`. The tool refuses them; do not work around it.
7. **Comments are in English and in Markdown.** Titles and descriptions written by people may be in Romanian; leave them as they are.
8. **Never paste or copy a devtasks key**: not into code, a commit, a comment, a chat, a file in the repository or an environment variable that ends up in a bundle. Never ask the person to paste it either.
9. **Privacy.** The Bubbles plugins never go public; a task, comment or attachment never carries a password, a token, a server address or a customer's data.

## When a tool call fails

| Error | Meaning |
|---|---|
| `fetch failed` | the server is unreachable; tell the person |
| `401 unauthorized` | the key is missing or revoked; ask the person, never guess keys |
| `403 … may not set status` / `… sets done with complete_task` | use `complete_task`; you never set `approved` |
| `403 … may not delete` | by design; tell the person |
| `409 … already taken by` | someone else holds the task |
| `400 blocked needs a reason` | add `blocked_reason` |
| `413 request too large` | attach fewer or smaller files (max 15 MB per file, 40 MB per request) |
