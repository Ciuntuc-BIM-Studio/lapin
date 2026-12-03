/**
 * A room stamp's lines as the Room tag dialog edits them (report #215): each line's text (a field or a text of one's own)
 * with the scales it shows at and its DXF layer, read from and written to the room tag type's template and `lines`
 * (the engine's Standards.TemplateLines and TagLine).
 */

/** A line's options as the tag type stores them: shown from 1:from to 1:to (each end open when missing), its DXF layer. */
export interface TagLineDto { from?: number | null; to?: number | null; layer?: string | null }

export interface StampLine { text: string; from: number | null; to: number | null; layer: string }

/** A template's lines ("|" parts them) as written: a bar inside a field (`{= area | 0.0}`) is not a line's end. */
export function templateLines(template: string): string[] {
  const out: string[] = [];
  let depth = 0;
  let start = 0;
  for (let i = 0; i < template.length; i++) {
    const ch = template[i];
    if (ch === '{') depth++;
    else if (ch === '}' && depth > 0) depth--;
    else if (ch === '|' && depth === 0) { out.push(template.slice(start, i)); start = i + 1; }
  }
  out.push(template.slice(start));
  return out;
}

const scale = (v: unknown): number | null => (typeof v === 'number' && Number.isFinite(v) && v >= 1 ? Math.round(v) : null);

/** The type's lines with their options, blank lines left out with theirs. */
export function readLines(template: string, options?: (TagLineDto | null)[] | null): StampLine[] {
  return templateLines(template)
    .map((text, i) => {
      const o = options?.[i] ?? null;
      return { text: text.trim(), from: scale(o?.from), to: scale(o?.to), layer: typeof o?.layer === 'string' ? o.layer.trim() : '' };
    })
    .filter((l) => l.text.length > 0);
}

/** What the tag type stores for the lines: its template and its options, null when no line has any. */
export function writeLines(lines: StampLine[]): { template: string; lines: (TagLineDto | null)[] | null } {
  const kept = lines.filter((l) => l.text.trim().length > 0);
  const options = kept.map((l) => {
    const o: TagLineDto = {};
    if (l.from != null) o.from = l.from;
    if (l.to != null) o.to = l.to;
    if (l.layer.trim()) o.layer = l.layer.trim();
    return Object.keys(o).length ? o : null;
  });
  return { template: kept.map((l) => l.text.trim()).join('|'), lines: options.some((o) => o) ? options : null };
}

/** Whether a line shows at 1:`s`, as the engine's TagLine.Shows decides. */
export const showsAt = (l: StampLine, s: number) => (l.from == null || s >= l.from) && (l.to == null || s <= l.to);

/** The layer a line goes to when its type puts each line on its own (the engine's Rooms.LineLayer): ROOM-TAG-NUMBER, ROOM-TAG-LINE3. */
export function autoLayer(text: string, index: number): string {
  const m = /^\{([A-Za-z][A-Za-z0-9_.]*)\}$/.exec(text.trim());
  return `ROOM-TAG-${m ? m[1]!.replace(/[^A-Za-z0-9]/g, '-').toUpperCase() : `LINE${index + 1}`}`;
}
