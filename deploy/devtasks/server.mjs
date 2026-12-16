/**
 * server.mjs — entry point of the dev-task service.
 *
 * A separate process on purpose: nothing in an internal backlog tool is worth
 * risking the other services for. Runs in its own container (see Dockerfile),
 * listening on 127.0.0.1 behind a Cloudflare tunnel.
 *
 * Env (from deploy/devtasks/.env on the server — all server-side):
 *   PORT               default 3003 (the container listens on HOST, default 127.0.0.1)
 *   HOST               default 127.0.0.1 (the container image sets 0.0.0.0; the
 *                      published port is bound to 127.0.0.1 by docker)
 *   DEVTASKS_DATA_DIR  default ./devtasks-data (the container: /data)
 *   DEVTASKS_API_KEY   `dtk_…`, 24+ chars — the owner's key (web UI, agents' MCP)
 *   DEVTASKS_API_KEYS  `label:dtk_…,label:dtk_…` — one more key per person
 *   TZ                 the zone due dates and reminders are read in (default Europe/Bucharest)
 *   DEVTASKS_NOTIFY_URL   where blocked / done / reminder events are announced (see notify.mjs)
 *   DEVTASKS_NOTIFY_KIND  'ntfy' | 'json' (default json)
 *   DEVTASKS_NOTIFY_EMAIL ntfy only: also forward the notification by mail
 *   DEVTASKS_PUBLIC_URL   the UI's public address, for the link in the notification
 *   DEVTASKS_NOTIFY_PEOPLE  per-person channels, `key:ana=https://ntfy.sh/…,key:bo=https://…`:
 *                         reminders reach each task's people there, and a private task's
 *                         events reach only its owner (see notify.mjs)
 */
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createStore } from './store.mjs';
import { createBoards } from './boards.mjs';
import { createDevtasksHandler, parseApiKeys } from './app.mjs';
import { createNotifier, parsePeopleTargets } from './notify.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const env = process.env;

const dataDir = env.DEVTASKS_DATA_DIR || path.join(process.cwd(), 'devtasks-data');
const store = createStore(dataDir);
await store.init();
const boards = createBoards(dataDir);
await boards.init();

const notify = createNotifier({
  url: env.DEVTASKS_NOTIFY_URL,
  kind: env.DEVTASKS_NOTIFY_KIND === 'ntfy' ? 'ntfy' : 'json',
  email: env.DEVTASKS_NOTIFY_EMAIL,
  publicUrl: env.DEVTASKS_PUBLIC_URL,
  people: parsePeopleTargets(env.DEVTASKS_NOTIFY_PEOPLE),
});
if (!notify) console.warn('[devtasks] DEVTASKS_NOTIFY_URL not set — nobody is told when a task is blocked or done');

const handler = createDevtasksHandler({
  store,
  boards,
  apiKey: env.DEVTASKS_API_KEY || '',
  apiKeys: parseApiKeys('', env.DEVTASKS_API_KEYS),
  uiHtml: fs.readFileSync(path.join(here, 'ui.html'), 'utf8'),
  notify,
});

const port = Number(env.PORT || 3003);
const host = env.HOST || '127.0.0.1';
http.createServer(handler).listen(port, host, () => {
  console.log(`[devtasks] listening on ${host}:${port}, data in ${dataDir}`);
});

// Reminders: every five minutes, the tasks whose reminder time has come are
// announced once each (store.dueReminders marks them). Without a channel the
// check does not run at all, so nothing is marked as reminded unseen — when a
// channel is configured later, the ones still due go out then.
if (notify) {
  const tick = async () => {
    try {
      for (const t of await store.dueReminders(new Date())) await notify(t, { kind: 'reminder' });
    } catch (err) {
      console.warn('[devtasks] reminder check failed:', err?.message || err);
    }
  };
  setInterval(tick, 5 * 60_000).unref();
  void tick();
}
