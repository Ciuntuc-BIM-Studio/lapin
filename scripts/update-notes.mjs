// The notes an update manifest carries, kept short. Every installed build shows them in
// its update window, whose size follows its text and which cannot be moved: builds
// before 0.1.2322 show them whole, so a long list hid the Install button on a small
// screen (report 195; ui/src/app/updates.ts cuts them in the builds after). The notes
// stay within what those builds' window cuts to (10 lines, 700 characters), so the
// newer builds show them whole too: at most 8 lines of text, an ellipsis when more
// follows, and a line pointing to the full notes when there is a page for them.
export const MANIFEST_LINES = 8;
export const MANIFEST_CHARS = 560;
const LINE_CHARS = 120;

/** `text` cut for an update manifest; `more` (a URL or a phrase) ends the notes when they were cut. */
export function manifestNotes(text, more = null) {
  const lines = String(text ?? '').replace(/\r\n?/g, '\n').trim().split('\n').map((l) => l.trimEnd());
  const out = [];
  let used = 0;
  let cut = false;
  for (const raw of lines) {
    if (!raw && (!out.length || !out[out.length - 1])) continue; // no blank runs, none at the start
    const line = raw.length > LINE_CHARS ? `${raw.slice(0, LINE_CHARS - 1).replace(/\s+\S*$/, '')}…` : raw;
    if (out.length >= MANIFEST_LINES || used + line.length > MANIFEST_CHARS) { cut = true; break; }
    out.push(line);
    used += line.length + 1;
  }
  while (out.length && !out[out.length - 1]) out.pop();
  if (!cut) return out.join('\n');
  return [...out, '…', ...(more ? [`All changes: ${more}`] : [])].join('\n');
}
