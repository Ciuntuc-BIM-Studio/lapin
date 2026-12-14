/**
 * notify.mjs — tell someone a 🐛 report arrived.
 *
 * Without this a tester's report lands on the server and nobody knows until
 * someone opens the UI. No mail client here (the service has zero
 * dependencies), so the notification is one HTTP POST to a URL:
 *
 *   kind=ntfy   plain text to an ntfy topic (push on the phone via the ntfy
 *               app; `email` adds a copy by mail — ntfy forwards it)
 *   kind=json   `{ title, text, url }` — Teams Workflows, Slack, Zapier, …
 *
 * Three events: a new 🐛 report (no event argument), a task set to `blocked`
 * (who/what it waits for), and a handoff to `done` (ready to approve). One
 * channel for all of them — the service knows no per-person addresses, so
 * "waiting on ana" is in the text, for whoever reads the channel.
 *
 * Fire-and-forget: a failed notification is logged and never fails the request.
 *
 * 2026-11-03: a fourth event, `reminder` — a task's reminder time has come —
 * and per-person channels (`people`: person id → URL, from
 * DEVTASKS_NOTIFY_PEOPLE). A reminder goes to the task's people and its owner
 * on their own channel, and to the shared channel too unless the task is
 * private. A PRIVATE task never reaches the shared channel for any event:
 * its owner's channel or nothing.
 */

/** `key:ana=https://ntfy.sh/a,bo@example.com=https://…` → Map. */
export function parsePeopleTargets(raw) {
  const out = new Map();
  for (const part of String(raw || '').split(',')) {
    const i = part.indexOf('=');
    if (i <= 0) continue;
    const id = part.slice(0, i).trim().toLowerCase();
    const target = part.slice(i + 1).trim();
    if (id && /^https?:\/\//.test(target)) out.set(id, target);
  }
  return out;
}

/**
 * @param {{ url?: string, kind?: 'ntfy'|'json', email?: string, publicUrl?: string, people?: Map<string, string>, fetchImpl?: typeof fetch }} cfg
 * @returns {((task: object, event?: { kind: string, by?: string }) => Promise<void>) | null}
 */
export function createNotifier({ url, kind = 'json', email, publicUrl = '', people = new Map(), fetchImpl = fetch }) {
  if (!url && people.size === 0) return null;
  /** Where one event about one task goes. */
  const targetsFor = (task, event) => {
    const out = new Set();
    if (url && !task.private) out.add(url);
    const ids = new Set();
    if (task.private && task.owner) ids.add(task.owner);
    if (event?.kind === 'reminder') {
      for (const p of task.people ?? []) ids.add(p.id);
      if (task.owner) ids.add(task.owner);
    }
    for (const id of ids) if (people.get(id)) out.add(people.get(id));
    return [...out];
  };
  return async function notify(task, event) {
    const ctx = task.context ?? {};
    const where = [ctx.platform, ctx.page, ctx.appVersion].filter(Boolean).join(' · ');
    const link = publicUrl ? `${publicUrl.replace(/\/$/, '')}/#${task.id}` : '';
    let title = `🐛 ${task.id}: ${task.title}`;
    let lines = [`From ${task.reporter?.name || '?'}`, where];
    let tag = 'bug';
    if (event?.kind === 'blocked') {
      const b = task.blocked ?? {};
      title = `⛔ ${task.id} blocked: ${task.title}`;
      lines = [`${b.kind ?? ''}: ${b.text ?? ''}`, b.waitingOn ? `Waiting on: ${b.waitingOn}` : '', `By ${event.by ?? '?'}`];
      tag = 'no_entry';
    } else if (event?.kind === 'reminder') {
      const due = task.due ? `${task.due.date}${task.due.time ? ` ${task.due.time}` : ''}` : '';
      title = `⏰ ${task.id} due ${due}: ${task.title}`;
      lines = [(task.people ?? []).map((p) => p.name).join(', '), task.repeat ? `Repeats every ${task.repeat.every} ${task.repeat.unit}` : ''];
      tag = 'alarm_clock';
    } else if (event?.kind === 'done') {
      title = `✅ ${task.id} ready to approve: ${task.title}`;
      lines = [`By ${event.by ?? '?'}`, task.handoff?.commit ? `Commit ${task.handoff.commit.slice(0, 7)}` : ''];
      tag = 'white_check_mark';
    }
    const text = [...lines, link].filter(Boolean).join('\n');
    for (const target of targetsFor(task, event)) {
      try {
        const resp = kind === 'ntfy'
          ? await fetchImpl(target, {
              method: 'POST',
              headers: {
                Title: title.replace(/[^\x20-\x7e]/g, '').trim() || task.id, // HTTP header: ASCII only
                Tags: tag,
                ...(link ? { Click: link } : {}),
                ...(email && target === url ? { Email: email } : {}),
              },
              body: `${task.title}\n${text}`,
            })
          : await fetchImpl(target, {
              method: 'POST',
              headers: { 'Content-Type': 'application/json' },
              body: JSON.stringify({ title, text, url: link }),
            });
        if (!resp.ok) console.warn(`[devtasks] notify ${task.id}: HTTP ${resp.status}`);
      } catch (err) {
        console.warn(`[devtasks] notify ${task.id} failed:`, err?.message || err);
      }
    }
  };
}
