/**
 * The bridge's reply router (forum topic 666). A model of more than 20,000 nodes is sent by `doc.snapshot` in parts: the
 * first as `diff` events with `reset: true` (the first nodes, every relation, the project and the storeys), the tail as
 * the reply itself with `reset: false`. A client that drops the events sees only the tail. The router keeps the events that
 * arrive while a `doc.snapshot` call is pending and joins them with its reply, as python/lapinbim's `snapshot` does.
 */

/** The keys a snapshot's parts add up in. */
const PART_KEYS = ['nodes', 'relations', 'render', 'meshes'];

/**
 * The reply of a snapshot joined with the diff events that came before it: the last event with `reset: true` starts over,
 * later events and the reply append their nodes, relations, render and meshes; everything else is the reply's.
 */
export function joinSnapshot(events, reply) {
  const diffs = events.filter((d) => d && typeof d === 'object');
  let start = -1;
  diffs.forEach((d, i) => { if (d.reset) start = i; });
  if (start < 0) return reply;
  const chunks = [...diffs.slice(start), reply];
  const out = { ...reply, reset: true };
  for (const key of PART_KEYS) out[key] = chunks.flatMap((c) => c?.[key] ?? []);
  return out;
}

/** Routes the engine's frames (already decoded) to the calls waiting for them; `send(id, method, params)` writes to the socket. */
export function createRouter(send) {
  const pending = new Map();
  let next = 1;
  return {
    /** One call; with `full`, its result and the reply's warnings: {result, warnings}. */
    call(method, params = {}, full = false) {
      const id = next++;
      return new Promise((resolve, reject) => {
        pending.set(id, { resolve, reject, full, events: method === 'doc.snapshot' ? [] : null });
        send(id, method, params);
      });
    },
    onMessage(msg) {
      if (msg.event) {
        // The parts of a snapshot arrive as diffs before its reply; any other event is for the window.
        if (msg.event === 'diff') for (const p of pending.values()) p.events?.push(msg.data);
        return;
      }
      const p = pending.get(msg.id);
      if (!p) return;
      pending.delete(msg.id);
      // The engine's error contract (audit P16b): its stable code beside the text, which stays the message.
      if (msg.error) { p.reject(Object.assign(new Error(msg.error), msg.code ? { code: msg.code, focusIds: msg.focusIds ?? [] } : {})); return; }
      const result = p.events ? joinSnapshot(p.events, msg.result) : msg.result;
      // A reply's warnings (a save that could not carry something over, the recovery journal not written) to whoever asks.
      p.resolve(p.full ? { result, warnings: msg.warnings ?? [] } : result);
    },
    /** The socket closed: every call waiting fails. */
    closed() { for (const p of pending.values()) p.reject(new Error('The engine closed.')); pending.clear(); },
  };
}
