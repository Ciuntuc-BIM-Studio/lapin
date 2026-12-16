/**
 * app.mjs — HTTP routes of the dev-task service (see store.mjs for what it is).
 *
 * ── Who may do what ─────────────────────────────────────────────────────────
 *
 *   API key (`Bearer dtk_…`)   everything. One key PER PERSON, each with a
 *                              label (DEVTASKS_API_KEYS=label:dtk_…,…), plus the
 *                              owner's (DEVTASKS_API_KEY), so the history says
 *                              whose agent or browser did what, and one person
 *                              can be removed without rotating everyone's key.
 *                              Keys live in the server's env file and on the
 *                              machines that use them — never in the repo.
 *   X-Devtasks-Actor: claude   an AI agent acting with that key. It may claim,
 *                              comment, tick the checklist and hand off (done),
 *                              but never approve, send back or delete.
 *
 * ── Uploaded files are hostile ──────────────────────────────────────────────
 *
 * They are served from the same origin as the UI, which holds the API key in
 * localStorage. An uploaded .html or .svg opened inline would run script with
 * that key in reach. So every file response carries `CSP: sandbox` and
 * `nosniff`, and anything that is not a raster image, PDF, video or plain
 * text is sent as a download, never rendered.
 *
 * Lives apart from server.mjs so it can be tested: importing that one listens.
 */
import crypto from 'node:crypto';
import { StoreError, STATUSES, TYPES, PRIORITIES, CLOSED_STATUSES, normalizeStatus } from './store.mjs';
import { canSee, personOf, REPEAT_UNITS, REMINDER_UNITS } from './schedule.mjs';
import { BOARD_ID_RE, MAX_PATCH_BYTES } from './boards.mjs';

export const MAX_BODY_BYTES = 40 * 1024 * 1024;

const INLINE_SAFE = /^(image\/(png|jpeg|gif|webp|heic)|application\/pdf|video\/(mp4|quicktime)|text\/plain)$/;

function send(res, status, body, headers = {}) {
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store', ...headers });
  res.end(status === 204 ? undefined : JSON.stringify(body));
}

/**
 * The JSON object of the request body. Over the limit → 413 that the client
 * actually receives: the body is drained to the end first, because answering
 * while the client is still sending makes Node close the socket on it, and the
 * client sees a connection reset instead of an answer.
 */
function readBody(req, limit = MAX_BODY_BYTES) {
  return new Promise((resolve, reject) => {
    const chunks = [];
    let size = 0;
    let tooLarge = Number(req.headers['content-length']) > limit;
    req.on('data', (c) => {
      if (tooLarge) return;
      size += c.length;
      if (size > limit) {
        tooLarge = true;
        chunks.length = 0;
        return;
      }
      chunks.push(c);
    });
    req.on('end', () => {
      if (tooLarge) return reject(new StoreError(413, 'request too large'));
      if (size === 0) return resolve({});
      let body;
      try { body = JSON.parse(Buffer.concat(chunks).toString('utf8')); }
      catch { return reject(new StoreError(400, 'body is not JSON')); }
      if (!body || typeof body !== 'object' || Array.isArray(body)) {
        return reject(new StoreError(400, 'body must be a JSON object'));
      }
      resolve(body);
    });
    req.on('error', reject);
  });
}

/** Discard a body we will not read, then run `fn` — same reason as above. */
function drain(req) {
  return new Promise((resolve) => { req.on('end', resolve); req.on('error', resolve); req.resume(); });
}

/**
 * `label:dtk_…,label:dtk_…` → keys with their labels. A bare key is the owner's.
 */
export function parseApiKeys(single, multi) {
  const out = [];
  if (single) out.push({ label: 'owner', key: single.trim() });
  for (const part of String(multi || '').split(',')) {
    const i = part.indexOf(':');
    if (i <= 0) continue;
    const label = part.slice(0, i).trim().toLowerCase().replace(/[^a-z0-9._-]/g, '');
    const key = part.slice(i + 1).trim();
    if (label && key.startsWith('dtk_') && key.length >= 24) out.push({ label, key });
  }
  return out;
}

/** Constant-time comparison that does not leak the key's length either. */
function sameSecret(a, b) {
  const ha = crypto.createHash('sha256').update(String(a)).digest();
  const hb = crypto.createHash('sha256').update(String(b)).digest();
  return crypto.timingSafeEqual(ha, hb);
}

/**
 * @param {{
 *   store: ReturnType<import('./store.mjs').createStore>,
 *   boards?: ReturnType<import('./boards.mjs').createBoards> | null,
 *   apiKey: string,
 *   apiKeys?: { label: string, key: string }[],
 *   uiHtml?: string,
 *   notify?: ((task: object, event?: object) => Promise<void>) | null,
 * }} cfg
 */
export function createDevtasksHandler({ store, boards = null, apiKey, apiKeys = [], uiHtml = '', notify = null }) {
  if (!apiKey || apiKey.length < 24) throw new Error('DEVTASKS_API_KEY must be set (24+ characters)');
  const keys = [{ label: 'owner', key: apiKey }, ...apiKeys.filter((k) => k.label !== 'owner')];
  /** Who a task can name: everyone with a key (`key:<label>`). */
  const knownPeople = keys.map((k) => ({
    id: `key:${k.label}`,
    name: k.label === 'owner' ? 'Owner' : k.label.charAt(0).toUpperCase() + k.label.slice(1),
  }));

  /** @returns {{ email: string, name: string, actor: 'human'|'claude' } | null} */
  function whoIs(req) {
    const m = /^Bearer\s+(.+)$/i.exec(req.headers.authorization || '');
    if (!m) return null;
    const token = m[1].trim();
    if (!token.startsWith('dtk_')) return null;
    const hit = keys.find((k) => sameSecret(token, k.key));
    if (!hit) return null;
    const agent = req.headers['x-devtasks-actor'] === 'claude';
    const who = hit.label === 'owner' ? 'Owner' : hit.label;
    // Display name only (e.g. "Codex"): identity, claims and rights stay on the key.
    const agentHdr = String(req.headers['x-devtasks-agent'] || '').trim();
    const agentName = /^[A-Za-z0-9][A-Za-z0-9 ._-]{0,31}$/.test(agentHdr) ? agentHdr : 'Claude Code';
    return agent
      ? { email: `claude-code:${hit.label}`, name: hit.label === 'owner' ? agentName : `${agentName} (${who})`, actor: 'claude' }
      : { email: `key:${hit.label}`, name: who, actor: 'human' };
  }

  /**
   * The live state of every task a board refers to, as this viewer may see it:
   * notes and cards show the task's status without the client asking for each.
   */
  async function tasksOn(boardId, who) {
    const out = {};
    for (const id of await boards.taskIds(boardId)) {
      try {
        const t = await store.get(id);
        out[id] = canSee(t, personOf(who))
          ? { id, title: t.title, status: t.status, priority: t.priority }
          : { id, hidden: true };
      } catch { out[id] = { id, missing: true }; }
    }
    return out;
  }

  /** A task's first line, as the title of a task made from a note. */
  const titleOf = (text) => {
    const line = String(text).split('\n').map((l) => l.trim()).find(Boolean) ?? '';
    return line.length > 120 ? `${line.slice(0, 117)}…` : line;
  };

  /** The /api/boards routes. Returns false when the path is not one of them. */
  async function handleBoards(req, res, p, url, who) {
    if (!boards) return false;
    const m = /^\/api\/boards(?:\/(B-\d{3,6})(?:\/(patch|changes|history)|\/items\/([a-z0-9]{6,20})\/(task))?)?$/.exec(p);
    if (!m) return false;
    const [, id, sub, itemId, itemSub] = m;
    const agent = who.actor === 'claude';
    const person = personOf(who);
    if (!id) {
      if (req.method === 'GET') return send(res, 200, await boards.list({ archived: url.searchParams.get('archived') === '1' })), true;
      if (req.method === 'POST') return send(res, 201, await boards.create(await readBody(req), who)), true;
      return false;
    }
    if (!BOARD_ID_RE.test(id)) return false;
    if (!sub && !itemSub) {
      if (req.method === 'GET') {
        const b = await boards.get(id);
        return send(res, 200, { ...b, tasks: await tasksOn(id, who), presence: boards.touch(id, person, who.name, { touch: false }) }), true;
      }
      if (req.method === 'PATCH') {
        return send(res, 200, await boards.updateMeta(id, await readBody(req), who, { archive: !agent })), true;
      }
      if (req.method === 'DELETE') {
        if (agent) return send(res, 403, { error: 'Claude may not delete boards' }), true;
        await boards.remove(id);
        return send(res, 204, {}), true;
      }
      return false;
    }
    if (sub === 'patch' && req.method === 'POST') {
      const body = await readBody(req, MAX_PATCH_BYTES);
      return send(res, 200, await boards.patch(id, body.ops, who, { delete: !agent, vote: !agent, person })), true;
    }
    if (sub === 'changes' && req.method === 'GET') {
      const r = await boards.changes(id, url.searchParams.get('since') ?? '0');
      const num = (k) => (url.searchParams.has(k) ? Number(url.searchParams.get(k)) : NaN);
      const others = boards.touch(id, person, who.name, { editing: url.searchParams.get('editing'), cx: num('cx'), cy: num('cy'), touch: url.searchParams.get('quiet') !== '1' });
      return send(res, 200, { ...r, tasks: await tasksOn(id, who), presence: others }), true;
    }
    if (sub === 'history' && req.method === 'GET') {
      return send(res, 200, await boards.history(id, Math.min(300, Number(url.searchParams.get('limit')) || 100))), true;
    }
    if (itemSub === 'task' && req.method === 'POST') {
      const body = await readBody(req);
      const { board, item } = await boards.item(id, itemId);
      if (item.taskId) return send(res, 409, { error: `already linked to ${item.taskId}` }), true;
      const text = item.kind === 'card' ? '' : String(item.text || '').trim();
      if (!text) return send(res, 400, { error: 'this item has no text to make a task from' }), true;
      const task = await store.create({
        title: titleOf(text),
        description: `${text}\n\n_From the whiteboard "${board.name}" (${board.id}), item ${item.id}._`,
        type: body.type, priority: body.priority, tags: ['whiteboard'],
        context: { board: board.id, item: item.id },
      }, who, agent ? 'claude' : 'manual');
      const linked = await boards.linkTask(id, itemId, task.id, who);
      return send(res, 201, { task, item: linked }), true;
    }
    return false;
  }

  return async function handle(req, res) {
    const url = new URL(req.url, 'http://local');
    const p = url.pathname.replace(/\/+$/, '') || '/';
    try {
      if (req.method === 'GET' && (p === '/' || p === '/index.html')) {
        res.writeHead(200, {
          'Content-Type': 'text/html; charset=utf-8',
          'Cache-Control': 'no-store',
          'X-Frame-Options': 'DENY',
          'Referrer-Policy': 'no-referrer',
          // Nothing leaves this origin.
          'Content-Security-Policy': "default-src 'self'; img-src 'self' blob: data:; media-src 'self' blob:; "
            + "style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; frame-src blob:; "
            + "connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'",
        });
        res.end(uiHtml);
        return;
      }
      if (req.method === 'GET' && p === '/api/health') return send(res, 200, { ok: true });
      const who = whoIs(req);
      if (!who) return send(res, 401, { error: 'unauthorized' });

      if (req.method === 'GET' && p === '/api/meta') {
        return send(res, 200, {
          statuses: STATUSES, types: TYPES, priorities: PRIORITIES, you: who.name, email: who.email, actor: who.actor,
          me: personOf(who), people: knownPeople, repeatUnits: REPEAT_UNITS, reminderUnits: REMINDER_UNITS,
          tags: await store.allTags(personOf(who)),
        });
      }
      if (await handleBoards(req, res, p, url, who)) return;
      if (req.method === 'GET' && p === '/api/changes') {
        return send(res, 200, await store.changes(url.searchParams.get('since') || undefined, 500, personOf(who)));
      }
      if (p === '/api/tasks') {
        if (req.method === 'GET') {
          return send(res, 200, await store.list({
            status: url.searchParams.get('status') || undefined,
            type: url.searchParams.get('type') || undefined,
            q: url.searchParams.get('q') || undefined,
            includeClosed: url.searchParams.get('all') === '1',
            tag: url.searchParams.get('tag') || undefined,
            person: url.searchParams.get('person') || undefined,
            viewer: personOf(who),
          }));
        }
        if (req.method === 'POST') {
          const body = await readBody(req);
          // A person's key may mark a task as coming from the app (import-reports.mjs does).
          const source = who.actor === 'claude' ? 'claude' : body.source === 'app' ? 'app' : 'manual';
          const t = await store.create(body, who, source);
          return send(res, 201, t);
        }
      }

      const m = /^\/api\/tasks\/(DEV-\d{4,6})(?:\/(comments|files|claim|release|checklist|handoff|review)(?:\/(.+))?)?$/.exec(p);
      if (m) {
        const [, id, sub, rest] = m;
        // Someone else's private task does not exist for this caller — 404, not
        // 403, so its id does not even confirm that there is something there.
        if (!canSee(await store.get(id), personOf(who))) return send(res, 404, { error: 'no such task' });
        if (!sub && req.method === 'GET') return send(res, 200, await store.get(id));
        if (!sub && req.method === 'PATCH') {
          const patch = await readBody(req);
          // Approving is the human's call after checking. The MCP refuses it too,
          // but a rule that lives only in the client is a request, not a rule.
          const to = patch.status !== undefined ? normalizeStatus(patch.status) : undefined;
          if (who.actor === 'claude' && CLOSED_STATUSES.includes(to)) {
            return send(res, 403, { error: `Claude may not set status "${patch.status}" — a person approves tasks` });
          }
          // Done from Claude only with a handoff (commit, changes, how to verify).
          if (who.actor === 'claude' && to === 'done') {
            return send(res, 403, { error: 'Claude sets done with complete_task (POST /handoff: commit, changes, verify steps), not with a status change' });
          }
          const before = (await store.get(id)).status;
          const t = await store.update(id, patch, who);
          if (notify && t.status !== before && t.status === 'blocked') notify(t, { kind: 'blocked', by: who.name }).catch(() => {});
          return send(res, 200, t);
        }
        if (sub === 'claim' && req.method === 'POST') {
          const body = await readBody(req);
          // Taking over someone else's task is a person's call, not an agent's.
          return send(res, 200, await store.claim(id, who, { force: who.actor === 'human' && body.force === true }));
        }
        if (sub === 'release' && req.method === 'POST') {
          await drain(req);
          return send(res, 200, await store.release(id, who));
        }
        if (sub === 'checklist' && req.method === 'POST') {
          return send(res, 200, await store.checklist(id, await readBody(req), who));
        }
        if (sub === 'handoff' && req.method === 'POST') {
          const t = await store.handoff(id, await readBody(req), who);
          if (notify) notify(t, { kind: 'done', by: who.name }).catch(() => {});
          return send(res, 200, t);
        }
        if (sub === 'review' && req.method === 'POST') {
          if (who.actor === 'claude') return send(res, 403, { error: 'Claude may not review — a person approves or sends back' });
          return send(res, 200, await store.review(id, await readBody(req), who));
        }
        if (!sub && req.method === 'DELETE') {
          if (who.actor === 'claude') return send(res, 403, { error: 'Claude may not delete tasks' });
          await store.remove(id);
          return send(res, 204, {});
        }
        if (sub === 'comments' && !rest && req.method === 'POST') {
          return send(res, 201, await store.addComment(id, (await readBody(req)).text, who));
        }
        if (sub === 'comments' && rest && req.method === 'DELETE') {
          await store.removeComment(id, rest, who);
          return send(res, 204, {});
        }
        if (sub === 'files' && !rest && req.method === 'POST') {
          return send(res, 201, await store.addFiles(id, (await readBody(req)).files, who));
        }
        if (sub === 'files' && rest && req.method === 'DELETE') {
          await store.removeFile(id, decodeURIComponent(rest), who);
          return send(res, 204, {});
        }
        if (sub === 'files' && rest && req.method === 'GET') {
          const { meta, bytes } = await store.readFile(id, decodeURIComponent(rest));
          const inline = INLINE_SAFE.test(meta.mime);
          res.writeHead(200, {
            'Content-Type': inline ? meta.mime : 'application/octet-stream',
            'Content-Length': bytes.length,
            'Content-Disposition': `${inline ? 'inline' : 'attachment'}; filename*=UTF-8''${encodeURIComponent(meta.name)}`,
            'Content-Security-Policy': 'sandbox',
            'X-Content-Type-Options': 'nosniff',
            'Cache-Control': 'private, max-age=3600',
          });
          res.end(bytes);
          return;
        }
      }
      return send(res, 404, { error: 'not found' });
    } catch (err) {
      if (err instanceof StoreError) {
        return send(res, err.status, { error: err.message });
      }
      console.error('[devtasks]', err);
      return send(res, 500, { error: 'internal error' });
    }
  };
}
