/**
 * schedule.mjs — dates, people and privacy on a dev task (2026-11-03).
 *
 * The user's request: tasks "like the ones in the app" — a due date and a
 * calendar, several tags and several people, a repeat with a chosen period,
 * a reminder, and tasks of one's own that nobody else sees.
 *
 *   due        `{ date: 'YYYY-MM-DD', time?: 'HH:MM' }` — the server's time zone (TZ, default Europe/Bucharest)
 *   repeat     `{ every: 1–365, unit: day|week|month|year }` — when the task is
 *              finished (done or approved) the next one is created, due one
 *              period after the previous due date; nothing piles up while a
 *              task is still open
 *   reminder   `{ before: 0–365, unit: minutes|hours|days }` — one notification
 *              per due date, sent by the server's own timer
 *   people     `[{ id, name }]` — who the task concerns; ids are what the
 *              service already knows people by: `key:<label>` or an e-mail
 *   private    only its owner sees it — in the UI, the API and the MCP. Claude
 *              acting with someone's key is that person, so it sees their own
 *              private tasks and no one else's.
 *
 * Pure: no files, no clock of its own.
 */

export const REPEAT_UNITS = ['day', 'week', 'month', 'year'];
export const REMINDER_UNITS = ['minutes', 'hours', 'days'];
export const MAX_PEOPLE = 20;

const DATE_RE = /^\d{4}-\d{2}-\d{2}$/;
const TIME_RE = /^([01]\d|2[0-3]):[0-5]\d$/;

class ScheduleError extends Error {
  constructor(message) { super(message); this.status = 400; }
}
const bad = (m) => new ScheduleError(m);

function realDate(s) {
  if (!DATE_RE.test(s)) return false;
  const [y, m, d] = s.split('-').map(Number);
  const dt = new Date(Date.UTC(y, m - 1, d));
  return dt.getUTCFullYear() === y && dt.getUTCMonth() === m - 1 && dt.getUTCDate() === d;
}

/** `null` clears it. */
export function cleanDue(v) {
  if (v == null || v === '' || (typeof v === 'object' && !v.date)) return null;
  const date = typeof v === 'string' ? v : v.date;
  const time = typeof v === 'string' ? '' : (v.time ?? '');
  if (!realDate(String(date))) throw bad('due.date must be YYYY-MM-DD');
  if (time && !TIME_RE.test(String(time))) throw bad('due.time must be HH:MM');
  return time ? { date, time } : { date };
}

export function cleanRepeat(v) {
  if (v == null || v === '' || v === false) return null;
  if (typeof v !== 'object') throw bad('repeat must be { every, unit }');
  const every = Number(v.every ?? 1);
  if (!Number.isInteger(every) || every < 1 || every > 365) throw bad('repeat.every must be 1–365');
  if (!REPEAT_UNITS.includes(v.unit)) throw bad(`repeat.unit must be one of ${REPEAT_UNITS.join(', ')}`);
  return { every, unit: v.unit };
}

export function cleanReminder(v) {
  if (v == null || v === '' || v === false) return null;
  if (typeof v !== 'object') throw bad('reminder must be { before, unit }');
  const before = Number(v.before ?? 0);
  if (!Number.isInteger(before) || before < 0 || before > 365) throw bad('reminder.before must be 0–365');
  if (!REMINDER_UNITS.includes(v.unit)) throw bad(`reminder.unit must be one of ${REMINDER_UNITS.join(', ')}`);
  return { before, unit: v.unit };
}

/** `[{ id, name }]` or `['key:owner', …]` — deduplicated by id. */
export function cleanPeople(v) {
  if (v == null) return [];
  if (!Array.isArray(v)) throw bad('people must be an array');
  if (v.length > MAX_PEOPLE) throw bad(`at most ${MAX_PEOPLE} people`);
  const out = new Map();
  for (const [i, p] of v.entries()) {
    const id = String(typeof p === 'string' ? p : p?.id ?? '').trim().toLowerCase();
    if (!id || id.length > 200) throw bad(`people[${i}] needs an id`);
    const name = String(typeof p === 'string' ? '' : p?.name ?? '').trim().slice(0, 100) || id.replace(/^key:/, '');
    if (!out.has(id)) out.set(id, { id, name });
  }
  return [...out.values()];
}

// ── Who is who ───────────────────────────────────────────────────────────────

/**
 * The person behind a request. Claude working with someone's key is that
 * person (`claude-code:ana` → `key:ana`), so "my private tasks" means
 * the same thing in the UI and in the MCP.
 */
export function personOf(who) {
  const e = String(who?.email ?? '').toLowerCase();
  if (e.startsWith('claude-code:')) return `key:${e.slice('claude-code:'.length)}`;
  return e;
}

/** A private task is its owner's alone; everything else is the team's. */
export function canSee(task, viewer) {
  if (!task?.private) return true;
  return !!viewer && task.owner === viewer;
}

// ── Dates ────────────────────────────────────────────────────────────────────

const pad = (n) => String(n).padStart(2, '0');

/** One repeat period after `date` (YYYY-MM-DD). The 31st of a month lands on the month's last day. */
export function addPeriod(date, repeat) {
  const [y, m, d] = date.split('-').map(Number);
  const n = repeat.every;
  if (repeat.unit === 'day' || repeat.unit === 'week') {
    const dt = new Date(Date.UTC(y, m - 1, d + n * (repeat.unit === 'week' ? 7 : 1)));
    return `${dt.getUTCFullYear()}-${pad(dt.getUTCMonth() + 1)}-${pad(dt.getUTCDate())}`;
  }
  const months = repeat.unit === 'year' ? 12 * n : n;
  const total = (m - 1) + months;
  const ny = y + Math.floor(total / 12);
  const nm = total % 12;
  const last = new Date(Date.UTC(ny, nm + 1, 0)).getUTCDate();
  return `${ny}-${pad(nm + 1)}-${pad(Math.min(d, last))}`;
}

/**
 * The next due date of a repeating task finished on `today`: one period after
 * its due date — and if that is already past (a task finished late), the first
 * period that is not, so a weekly task finished three weeks late does not come
 * back three weeks overdue. Without a due date: one period after today.
 */
export function nextDue(due, repeat, today) {
  let date = addPeriod(due?.date ?? today, repeat);
  for (let i = 0; date < today && i < 1000; i++) date = addPeriod(date, repeat);
  return due?.time ? { date, time: due.time } : { date };
}

/** The zone due dates are read in: the TZ environment variable, else Bucharest. */
export const TIME_ZONE = process.env.TZ || 'Europe/Bucharest';

/** Minutes the zone is ahead of UTC at a given instant (e.g. 120 in winter, 180 in summer for Bucharest). */
export function zoneOffsetMinutes(instant, timeZone = TIME_ZONE) {
  const parts = Object.fromEntries(new Intl.DateTimeFormat('en-US', {
    timeZone, hourCycle: 'h23', year: 'numeric', month: '2-digit', day: '2-digit',
    hour: '2-digit', minute: '2-digit', second: '2-digit',
  }).formatToParts(instant).map((p) => [p.type, p.value]));
  const asUtc = Date.UTC(+parts.year, +parts.month - 1, +parts.day, +parts.hour, +parts.minute, +parts.second);
  return Math.round((asUtc - instant.getTime()) / 60_000);
}

/** A wall-clock time in the zone → the UTC instant. */
export function zonedInstant(date, time, timeZone = TIME_ZONE) {
  const [y, m, d] = date.split('-').map(Number);
  const [hh, mm] = time.split(':').map(Number);
  const guess = Date.UTC(y, m - 1, d, hh, mm);
  const off = zoneOffsetMinutes(new Date(guess), timeZone);
  return new Date(guess - off * 60_000);
}

/**
 * When to remind: the due date's wall-clock time in the zone (08:00 when the
 * task has no time) minus the reminder's lead.
 */
export function reminderAt(due, reminder, timeZone = TIME_ZONE) {
  if (!due?.date || !reminder) return null;
  const unitMs = { minutes: 60_000, hours: 3_600_000, days: 86_400_000 }[reminder.unit];
  return new Date(zonedInstant(due.date, due.time ?? '08:00', timeZone).getTime() - reminder.before * unitMs);
}

/** Today in the zone, YYYY-MM-DD. */
export function zonedToday(now = new Date(), timeZone = TIME_ZONE) {
  return new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(now);
}

/** The key one reminder is sent for — a new due date (next repeat, moved date) earns a new reminder. */
export const dueKey = (due) => (due?.date ? `${due.date}${due.time ? `T${due.time}` : ''}` : '');
