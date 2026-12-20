/**
 * Prompts that write a space layout (docs/plan-space-layout.md §1.7, decision 3587, stage 4): for a brief ("a P+1E house for
 * 4, three bedrooms upstairs, living to the south") the notebook's prompt cell answers with a `# %% [layout]` cell (axes,
 * programme, requirements, a first cut tree per storey) and a code cell that builds it. What the model is told (the grammar,
 * compact, and two worked examples whose checks all pass), when, and how its layout is checked by the engine's parser before
 * it stays (one repair round, as the code validator's). The brief check (stage 6 follow-up): the model first summarises the
 * brief as `brief …` lines (it reads the language; a few counts are also read from the text and correct it), the lines go at
 * the top of the layout cell, where the person sees and edits them, and the engine checks the layout against them; a layout
 * that ignores its brief gets one repair round told what the brief asked and what the layout has.
 */

import { splitAnswer } from './notebook';
import type { LayoutDiagnostic } from './layout';
import { briefCounts, checkCounts, layoutChecks, type LayoutCheck, type LayoutReadChecked } from '../architecture/spaceLayout/checks';

/** Words that make a prompt a layout's (EN and RO): a house, a floor plan, bedrooms, a P+1E, a layout (never a storey alone: columns on the ground floor are code). */
const LAYOUT_WORDS = /(?<!\p{L})(house|home|villa|cottage|bungalow|apartment|floor ?plan|layout|bedrooms?|cas[aă]|vil[aă]|locuin[țt][aă]|apartament\p{L}*|compartiment\p{L}*|dormito\p{L}*)(?!\p{L})|\bP\s*\+\s*\d*\s*E\b/iu;
/** A prompt about the checks of a layout above: "fix the failing checks", "repară verificările". */
const CHECK_WORDS = /(?<!\p{L})(checks?|requirements?|needs?|failing|verific\p{L}*|cerin[țt]\p{L}*)(?!\p{L})/iu;

/** Whether a prompt asks for a layout: its words, or its checks when a layout cell is above it (`contextAbove` holds it). */
export function isLayoutPrompt(prompt: string, contextAbove = ''): boolean {
  if (LAYOUT_WORDS.test(prompt)) return true;
  return /Space layout \(Python name/.test(contextAbove) && CHECK_WORDS.test(prompt);
}

/** What the system prompt adds for a layout's prompt. */
export const LAYOUT_SYSTEM_RULES = `- For a house's or a floor's rooms (a brief, a programme, a plan to fix), answer with a layout cell first: a line \`# %% [layout] id="house"\`, then the layout's lines as plain text in the grammar given (not Python, no quotes around them, no fences), then a line \`# %%\` and a short code cell that builds it: \`built = build(house, rules)\`.
- To fix a layout above, write the whole layout cell again with the same id (it replaces that cell), keeping its need lines.`;

/** The layout's grammar, compact (what a small model needs to write one that reads). */
export const LAYOUT_GRAMMAR = `Space layout grammar (a [layout] cell; one statement per line; # starts a comment):
x: A=0, B=+3.60, C=+4.20     the structure's axes across x, west to east, each +metres after the one before (bays 3.00 to 6.00 m)
y: 1=0, 2=+4.20, 3=+4.20     the axes across y, south to north (north is +y)
id = room Function 14 "Name" the programme, one line per space: kind room, stair or outdoor (terrace, balcony, loggia, porch); Function one of Living, Kitchen, Dining, Bedroom, Bath, WC, Circulation, Storage, Office, Technical; the number is its target net area in m²; ids are short words: living, kitchen, hall, wc, bed1, bath, stair
need a ~ b                   a and b share a side        need a ~ b: open   … with no wall between them
need a !~ b                  a and b share no side       need a door b      they share a side a door fits in (0.90 m)
need a facade S              a has an outside side facing S (N, E, S, W, NE, SE, SW, NW)
need a over b                a on the floor above is over b (bath over wc, stair over stair)
need a width 2.40 | need a area 12..16 | need a ratio 1.5     net sizes
brief E: 2 bedroom 13, bath, hall, stair   the brief, summarised: what storey E must hold (checked; keep these lines as given)
a or b may be a function word for all such spaces (bedroom, bath) or outside
P: y@2 [ x@B [living, kitchen], x@B [hall, stair] ]    a storey's cut tree: P ground floor, E first floor, E2 the next
P edge kitchen|living: open  the side between two spaces gets a role: open (no wall), glazed, partition, structural
P + bay: poly C,1  arc C+2,2  C,3   a space as a polygon (corners as positions; arc before a point bends the side through it), for slanted or curved rooms
frame: 60, 0, 23.5           where the grid lies in the project (origin x, y, angle in degrees), or frame: ucs
ground: P1                   the storey at the project's ±0.00; storeys written before it are basements
function soverom = Bedroom   a word of the user's language for a function (or stair, terrace), read on every line
Cut tree rules: x@B,C [a, b, c] cuts its part with vertical lines at x=B and x=C into parts west to east; y@2 [a, b] cuts with a horizontal line into parts south to north. Always one position fewer than parts. A position is an axis name (B, 2), metres from 0 (5.40; write 2.0 for 2 m when 2 is an axis) or +1.50 from the part's start. A part is a space id, a nested cut in brackets, or . for nothing. Every storey's tree covers the same axes; the stair and the hall by it are in the same place on every storey (same id); give every bedroom a side on the hall.`;

/** A worked example: a P+1E house for 3, every check of it met, its brief's too (engine/tests SpaceLayoutChecksTests reads it). */
export const LAYOUT_EXAMPLE = `brief P: living 18, kitchen 15, wc, office, hall, stair
brief E: 2 bedroom, bath, storage, hall, stair

x: A=0, B=+4.50, C=+3.90
y: 1=0, 2=+3.90, 3=+4.50

living  = room Living 18 "Living room"
kitchen = room Kitchen 15
hall    = room Circulation
wc      = room WC 5.5
study   = room Office 7
stair   = stair
bed1    = room Bedroom 18 "Parents"
bed2    = room Bedroom 15
bath    = room Bath 5.5
store   = room Storage

need kitchen ~ living: open
need living facade W
need hall ~ stair
need wc door hall
need bedroom door hall
need bedroom facade W
need bedroom !~ stair
need bath over wc
need hall width 1.00

P: x@B [ y@2 [kitchen, living], x@+1.20 [hall, y@2.40,5.40 [wc, study, stair]] ]
P edge kitchen|living: open
E: x@B [ y@2 [bed2, bed1], x@+1.20 [hall, y@2.40,5.40 [bath, store, stair]] ]`;

/** A second worked example, a different house (one storey, no stair), so that a small model copies neither's rooms. */
export const LAYOUT_EXAMPLE_2 = `brief P: living 22, kitchen 16, 2 bedroom, bath, hall

x: A=0, B=+5.40, C=+4.20
y: 1=0, 2=+4.20, 3=+4.80

living  = room Living 22
kitchen = room Kitchen 16
hall    = room Circulation
bed1    = room Bedroom 15
bed2    = room Bedroom 13
bath    = room Bath 7.5

need kitchen ~ living: open
need living facade S
need bedroom door hall
need bath door hall
need hall ~ living

P: y@2 [ x@B [living, kitchen], x@3.60,4.80 [bed1, hall, y@+1.80 [bath, bed2]] ]
P edge kitchen|living: open`;

/** The build cell that follows the example. */
export const LAYOUT_BUILD = `built = build(house, {"types": {"shell": 0.38, "structural": 0.25, "partition": 0.10}, "slab": 0.20})
print(built["counts"], built["roomArea"])`;

/** What the context pack adds for a layout's prompt: the grammar and the two worked examples as answers. */
export function layoutGuideBlock(): string {
  return `${LAYOUT_GRAMMAR}

Two examples show the form only: their rooms are theirs, not the task's. An answer's programme and cut trees hold exactly the rooms of the task's brief lines, on the storeys they name.

Example A, for "a P+1E house for 3, two bedrooms upstairs, a study and a store, living to the west" (axes 8.40 × 8.40 m; a 1.20 m hall along axis B with the stair at its end):
# %% [layout] id="house"
${LAYOUT_EXAMPLE}

# %%
${LAYOUT_BUILD}

Example B, for "a single-storey house: living and kitchen to the south, two bedrooms and a bathroom off a hall" (no stair on one storey):
# %% [layout] id="house"
${LAYOUT_EXAMPLE_2}

# %%
${LAYOUT_BUILD}`;
}

/** The layout cells of an answer: their place among its parts and their text. */
export function layoutParts(answer: string): { index: number; id?: string; source: string }[] {
  return splitAnswer(answer).flatMap((p, index) => (p.kind === 'layout' ? [{ index, id: p.id, source: p.source }] : []));
}

/** What the engine said of one layout cell of an answer. */
export interface LayoutVerdict { index: number; id?: string; errors: LayoutDiagnostic[]; read: LayoutReadChecked | null }

/** Each layout cell of an answer read by the engine (`check`: `architecture.readLayout`); a read that fails counts as an error. */
export async function checkLayoutParts(answer: string, check: (text: string) => Promise<LayoutReadChecked | null>): Promise<LayoutVerdict[]> {
  const out: LayoutVerdict[] = [];
  for (const p of layoutParts(answer)) {
    let read: LayoutReadChecked | null;
    try { read = await check(p.source); } catch (e) {
      out.push({ index: p.index, id: p.id, errors: [{ line: 0, col: 0, message: e instanceof Error ? e.message : String(e) }], read: null });
      continue;
    }
    out.push({ index: p.index, id: p.id, errors: read ? (read.ok ? [] : read.errors) : [{ line: 0, col: 0, message: 'The engine did not read the layout.' }], read });
  }
  return out;
}

/** The repair turn for an answer whose layout does not read: the answer, then each error with its line quoted, the grammar's rule again. */
export function formatLayoutRepairPrompt(answer: string, verdicts: readonly LayoutVerdict[]): string {
  const parts = layoutParts(answer);
  const errs = verdicts.filter((v) => v.errors.length).flatMap((v) => {
    const lines = (parts.find((p) => p.index === v.index)?.source ?? '').split('\n');
    return v.errors.map((e) => {
      const quoted = e.line > 0 && lines[e.line - 1]?.trim() ? `\n  ${lines[e.line - 1].trim()}` : '';
      return `- ${v.id ? `layout ${v.id}, ` : ''}line ${e.line}: ${e.message}${quoted}`;
    });
  });
  return `${LAYOUT_GRAMMAR}

Answer:
${answer}

Its layout cell does not read (line numbers count from the first line after its # %% [layout] marker):
${errs.join('\n')}
A cut x@… or y@… has exactly one position fewer than the parts in its brackets: y@2 [a, b], y@2.40,5.40 [a, b, c], x@B,C [a, b, c].

Write the whole answer again with these errors fixed: the same cells, the layout's lines plain text in the grammar above. Output only the answer.`;
}

/** The layout a prompt is about when it asks to fix checks: the name of the last layout cell above it (its summary's), if any. */
export function layoutAbove(contextAbove: string): string | null {
  const all = [...contextAbove.matchAll(/Space layout \(Python name `([^`]+)`/g)];
  return all.length ? all[all.length - 1][1] : null;
}

/** The line added to a layout prompt's task: answer with a layout cell; to fix one above, rewrite it whole with its id. */
export function layoutTaskHint(prompt: string, contextAbove: string): string {
  const above = layoutAbove(contextAbove);
  if (above && isFixPrompt(prompt, contextAbove)) {
    return `(Answer with the whole # %% [layout] id="${above}" cell rewritten in the grammar above so that its failing checks pass: change its cut trees, blocks or programme areas, keep its need lines. No Python except, after it, the code cell that builds it.)`;
  }
  return '(Answer with a # %% [layout] cell in the grammar above, then the code cell that builds it.)';
}

/** A line for the notebook: whether the answer's layouts read, and how many of their checks are met. */
export function layoutVerdictLine(verdicts: readonly LayoutVerdict[]): string | null {
  if (!verdicts.length) return null;
  const bad = verdicts.filter((v) => v.errors.length);
  if (bad.length) return `Layout written with ${bad.reduce((n, v) => n + v.errors.length, 0)} error(s): see the layout cell.`;
  const counts = verdicts.map((v) => checkCounts(layoutChecks(v.read)));
  const met = counts.reduce((n, c) => n + c.met, 0);
  const total = counts.reduce((n, c) => n + c.total, 0);
  return `Layout written: ${met} of ${total} checks met.`;
}

// ------------------------------------------------------------ the brief, summarised and checked (stage 6 follow-up)

/** The system prompt of the brief's summary: a few short lines, no layout. */
export const BRIEF_SYSTEM = `You summarise a house brief as brief lines for Lapin. Output only the lines, no other text, no fences.
One line per storey, lowest first: brief <storey>: <items>. Storeys: P the ground floor, E the first floor, E2 the second; a single-storey house has only P.
An item is [count] word [m²]; the word is one of living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, garage, stair, terrace, balcony, porch. A count only when more than 1 (3 bedroom); an area only when the brief states one.
Put each room on the storey the brief says it is on. A house of several storeys has a stair and a hall on every storey. A shower room is one bath (not a bath and a wc); a wc only when the brief names a toilet or WC; a study is an office.
List only what the brief asks for, plus the halls and the stair. If the brief names a roof, add a line: brief roof: hipped, gable, shed or flat.`;

/** The user turn of the brief's summary, with a short example of a different house. */
export function briefSummaryPrompt(brief: string): string {
  return `Example brief: "Two storeys: a 30 m² living room and the kitchen downstairs with a toilet; upstairs three bedrooms, a bathroom and a balcony; gable roof."
Its lines:
brief P: living 30, kitchen, wc, hall, stair
brief E: 3 bedroom, bath, hall, stair, balcony
brief roof: gable

Brief:
${brief.trim()}

Its lines:`;
}

const BRIEF_LINE = /^\s*(?:#\s*)?`?brief\s+("[^"]+"|[\p{L}\p{N}_.]+)\s*:\s*(.*?)`?\s*$/iu;

/** One item of a brief line as the text writes it: `[count] word [m²]`. */
export interface BriefLineItem { count: number; word: string; area?: number }

/** A brief line's items (the engine reads them the same: LayoutText.ParseBrief). */
export function briefItems(rest: string): BriefLineItem[] {
  return rest.split(',').map((x) => x.trim().replace(/[.;]+$/, '')).filter(Boolean).flatMap((t) => {
    const m = /^(?:(\d+)\s*[x×]?\s+)?([\p{L}_][\p{L}\p{N}_-]*)(?:\s*[x×]\s*(\d+))?(?:\s+(\d+(?:\.\d+)?)\s*(?:m2|m²|sqm)?)?$/iu.exec(t);
    if (!m) return [];
    // "bedroom 2" with no count before it is two bedrooms, not a 2 m² one: under 4, for a room never that small, a number is a count.
    if (!m[1] && !m[3] && m[4] && Number(m[4]) < 4 && Number.isInteger(Number(m[4])) && /^(bed|living|kitchen|dining|office|study)/i.test(m[2])) return [{ count: Number(m[4]) || 1, word: m[2].toLowerCase() }];
    return [{ count: Number(m[1] ?? m[3] ?? 1) || 1, word: m[2].toLowerCase(), ...(m[4] ? { area: Number(m[4]) } : {}) }];
  });
}

const itemText = (i: BriefLineItem) => `${i.count > 1 ? `${i.count} ` : ''}${i.word}${i.area ? ` ${i.area}` : ''}`;

/** The `brief …` lines of a model's answer (or a text), cleaned: one per storey (the first kept), the roof last; items the engine would not read left out. */
export function parseBriefLines(answer: string): string[] {
  const storeys: string[] = [];
  let roof: string | null = null;
  const seen = new Set<string>();
  for (const line of answer.split('\n')) {
    const m = BRIEF_LINE.exec(line);
    if (!m) continue;
    const name = m[1];
    if (/^roof$/i.test(name)) {
      const kind = /(hip|gable|shed|flat|none)/i.exec(m[2])?.[1].toLowerCase();
      if (kind && roof == null) roof = kind === 'hip' ? 'hipped' : kind;
      continue;
    }
    if (seen.has(name)) continue;
    const items = briefItems(m[2]);
    if (!items.length) continue;
    seen.add(name);
    storeys.push(`brief ${name}: ${items.map(itemText).join(', ')}`);
  }
  return roof ? [...storeys, `brief roof: ${roof}`] : storeys;
}

/** What the brief's text says plainly, read without a model: the number of storeys and of bedrooms (English and Romanian). */
export interface BriefHints {
  storeys?: number;
  bedrooms?: number;
  /** Whether the text names a stair (stair, staircase, scară). */
  stair?: boolean;
  /** Whether the text names a roof (roof, acoperiș): a summary's roof line without it is the model's own. */
  roof?: boolean;
  /** Whether the text names a WC (wc, toilet, toaletă): a summary's wc without it is the model's own (a shower room is a bath). */
  wc?: boolean;
}

const NUMBER_WORDS: Record<string, number> = {
  a: 1, an: 1, one: 1, single: 1, two: 2, three: 3, four: 4, five: 5, six: 6,
  un: 1, o: 1, unu: 1, una: 1, doua: 2, două: 2, doi: 2, trei: 3, patru: 4, cinci: 5, sase: 6, șase: 6, şase: 6,
};
const numberOf = (w: string): number | undefined => (/^\d+$/.test(w) ? Number(w) : NUMBER_WORDS[w.toLowerCase()]);

/** The storeys and bedrooms a brief states (P+1E, two-storey, parter și etaj; 3 bedrooms, trei dormitoare); what it does not state stays out. */
export function briefHints(text: string): BriefHints {
  const out: BriefHints = {};
  const t = text.replace(/\s+/g, ' ');
  const pe = /(?<![\p{L}\d])P\s*\+\s*(\d*)\s*E(?![\p{L}])/iu.exec(t);
  const sto = /(?<!\p{L})(\d|one|single|two|three|four|un|o|doua|două|trei)[- ]?(?:stor(?:e?y|eys|ies)|level|nivel(?:e|uri)?)(?!\p{L})/iu.exec(t);
  if (pe) out.storeys = 1 + (pe[1] ? Number(pe[1]) : 1);
  else if (sto && numberOf(sto[1])) out.storeys = numberOf(sto[1]);
  else if (/(?<!\p{L})bungalow(?!\p{L})/iu.test(t)
    || (/(?<!\p{L})(cas[aă] parter|doar parter|numai parter|pe un (singur )?nivel)(?!\p{L})/iu.test(t) && !/(?<!\p{L})(etaj\p{L}*|mansard\p{L}*)(?!\p{L})/iu.test(t))) out.storeys = 1;
  let beds = 0;
  let any = false;
  for (const m of t.matchAll(/(?<![\p{L}\d])(\d+|a|an|one|two|three|four|five|six|un|o|unu|doua|două|doi|trei|patru|cinci|sase|șase|şase)\s+(?:(?:double|single|master|small|large|mari?|mic[ăi]?)\s+)?(bed ?rooms?|dormito(?:r|are)(?:e|ul)?)(?!\p{L})/giu)) {
    const n = numberOf(m[1]);
    if (n) { beds += n; any = true; }
  }
  if (any) out.bedrooms = beds;
  out.stair = /(?<!\p{L})(stair\p{L}*|scar[aăi]\p{L}*)(?!\p{L})/iu.test(t);
  out.wc = /(?<!\p{L})(wc|toilets?|lavatory|cloakroom|toalet\p{L}*|grup sanitar)(?!\p{L})/iu.test(t);
  out.roof = /(?<!\p{L})(roof\p{L}*|acoperi\p{L}*|șarpant\p{L}*|sarpant\p{L}*)(?!\p{L})/iu.test(t);
  return out;
}

const isBedroom = (w: string) => /^(bed(room)?s?|dormito\p{L}*)$/iu.test(w);

/**
 * The model's brief lines corrected by what the text states plainly: the number of bedrooms (the line with most bedrooms, or
 * the top storey's, takes the difference), a stair and a hall on every storey of several, and a storey line added for a storey
 * the text names but the summary left out. Each correction is said in `notes`.
 */
export function reconcileBrief(lines: readonly string[], hints: BriefHints): { lines: string[]; notes: string[] } {
  const notes: string[] = [];
  // A roof the text never names is the model's own: left out.
  const roof = hints.roof === false ? undefined : lines.find((l) => /^brief roof:/i.test(l));
  const storeys = lines.filter((l) => !/^brief roof:/i.test(l)).map((l) => {
    const m = BRIEF_LINE.exec(l)!;
    return { name: m[1], items: briefItems(m[2]) };
  });
  if (hints.storeys && storeys.length && storeys.length < hints.storeys) {
    const names = ['P', 'E', 'E2', 'E3', 'E4'];
    for (let i = storeys.length; i < hints.storeys && i < names.length; i++) {
      if (storeys.some((s) => s.name === names[i])) continue;
      storeys.push({ name: names[i], items: [{ count: 1, word: 'hall' }] });
      notes.push(`The brief names ${hints.storeys} storeys: ${names[i]} added to its summary.`);
    }
  }
  if (hints.bedrooms != null && storeys.length) {
    const have = storeys.reduce((n, s) => n + s.items.filter((i) => isBedroom(i.word)).reduce((k, i) => k + i.count, 0), 0);
    if (have !== hints.bedrooms) {
      // The storey with most bedrooms takes the difference, the upper one on a tie (bedrooms are upstairs more often).
      const beds = (x: (typeof storeys)[number]) => x.items.filter((i) => isBedroom(i.word)).reduce((k, i) => k + i.count, 0);
      const target = storeys.reduce((best, x) => (beds(x) >= beds(best) ? x : best), storeys[0]);
      const item = target.items.find((i) => isBedroom(i.word));
      const delta = hints.bedrooms - have;
      if (item) {
        item.count += delta;
        if (item.count <= 0) target.items = target.items.filter((i) => i !== item);
      } else if (delta > 0) target.items.splice(0, 0, { count: delta, word: 'bedroom' });
      notes.push(`The brief says ${hints.bedrooms} bedroom${hints.bedrooms === 1 ? '' : 's'}; its summary had ${have}: corrected on ${target.name}.`);
    }
  }
  // One storey and no stair in the text: a stair in the summary is the model's own (copied from a P+1E habit).
  if (storeys.length === 1 && hints.stair === false) {
    const before = storeys[0].items.length;
    storeys[0].items = storeys[0].items.filter((i) => !/^stairs?$/i.test(i.word));
    if (storeys[0].items.length < before) notes.push('The brief has one storey and names no stair: the stair taken out of its summary.');
  }
  // A wc the text never names (a shower room summed up as "shower, wc"): the model's own, taken out.
  if (hints.wc === false) {
    for (const s of storeys) {
      const before = s.items.length;
      s.items = s.items.filter((i) => !/^(wc|toilets?)$/i.test(i.word));
      if (s.items.length < before) notes.push(`The brief names no WC: the wc taken out of its summary for ${s.name}.`);
    }
  }
  if (storeys.length > 1) {
    for (const s of storeys) {
      if (!s.items.some((i) => /^stairs?$/i.test(i.word))) s.items.push({ count: 1, word: 'stair' });
      if (!s.items.some((i) => /^(hall|circulation|corridor|landing|lobby|entry)$/i.test(i.word))) s.items.push({ count: 1, word: 'hall' });
    }
  }
  const out = storeys.map((s) => `brief ${s.name}: ${s.items.map(itemText).join(', ')}`);
  return { lines: roof ? [...out, roof] : out, notes };
}

/** The comment above the brief lines in a layout cell. */
export const BRIEF_COMMENT = '# The brief, summarised: each storey must hold this (checked; edit it and Run to check again)';

const isBriefLine = (l: string) => /^\s*(?:#\s*)?brief\s+(?!=)("[^"]+"|[\p{L}\p{N}_.]+)\s*:/iu.test(l) || l.trim() === BRIEF_COMMENT;

/** A layout's text with these brief lines at its top (in place of any it had). */
export function withBrief(source: string, lines: readonly string[]): string {
  const rest = source.split('\n').filter((l) => !isBriefLine(l));
  while (rest.length && !rest[0].trim()) rest.shift();
  return lines.length ? [BRIEF_COMMENT, ...lines, '', ...rest].join('\n') : rest.join('\n');
}

/** An answer whose every layout cell carries these brief lines at its top (the model's own brief lines replaced: the summary is the code's to keep). */
export function injectBrief(answer: string, lines: readonly string[]): string {
  if (!lines.length) return answer;
  const out: string[] = [];
  const src = answer.split('\n');
  for (let i = 0; i < src.length; i++) {
    const line = src[i];
    out.push(line);
    if (!/^#\s*%%\s*\[layout\]/i.test(line)) continue;
    // The layout cell's lines, up to the next marker.
    let j = i + 1;
    while (j < src.length && !/^#\s*%%/.test(src[j])) j++;
    const body = src.slice(i + 1, j);
    // Written back prefixed (`# ` on every line, as a notebook file holds a layout cell), so the brief's comment stays a comment.
    const prefixed = body.filter((l) => l.trim()).every((l) => /^#( |$)/.test(l)) && body.some((l) => l.trim());
    const plain = prefixed ? body.map((l) => l.replace(/^# ?/, '')) : body;
    const next = withBrief(plain.join('\n').replace(/\s+$/, ''), lines).split('\n');
    out.push(...next.map((l) => (l ? `# ${l}` : '#')), '');
    i = j - 1;
  }
  return out.join('\n');
}

/** The brief's checks that fail, over every layout cell of an answer. */
export function briefFailures(verdicts: readonly LayoutVerdict[]): LayoutCheck[] {
  return verdicts.flatMap((v) => layoutChecks(v.read).filter((c) => c.level === 'brief' && !c.ok));
}

/** What to do about a failing brief check, said to a small model in the words of the grammar. */
function briefFix(c: LayoutCheck): string {
  const storey = /^brief (\S+?):/.exec(c.need)?.[1];
  if (c.need.startsWith('brief storeys')) return 'give the layout exactly these storeys, each with its own cut tree';
  if (c.need === 'brief stair on every storey') return 'put the stair, and the hall beside it, in the same place in every storey\'s cut tree';
  if (c.need.endsWith(': nothing else')) return `take them out of the programme and of ${storey}'s cut tree, giving their part to a room the brief asks for`;
  if (/more than \d+ %\)/.test(c.why) && !/the layout has/.test(c.why)) return 'move a cut (its position in metres or the axes) so that the room is about that size';
  return `add or move rooms so that ${storey}'s cut tree holds exactly that (a room the brief puts on ${storey} is in ${storey}'s tree, never another storey's)`;
}

/** The repair turn for an answer whose layout reads but does not match its brief: what the brief asked, what the layout has, what to do. */
export function formatBriefRepairPrompt(answer: string, verdicts: readonly LayoutVerdict[], brief: readonly string[]): string {
  const failing = briefFailures(verdicts);
  return `${LAYOUT_GRAMMAR}

The brief, summarised (each storey must hold exactly this; these lines stay at the top of the layout cell):
${brief.join('\n')}

Answer:
${answer}

Its layout does not match the brief:
${failing.map((c) => `- ${c.need}: ${c.why}. Fix: ${briefFix(c)}.`).join('\n')}

Write the whole answer again so that every storey holds what its brief line asks: change the programme and the cut trees, keep the brief lines and the need lines, the same cells. Output only the answer.`;
}

/** Whether a layout prompt asks to fix the layout above (its checks) rather than write one for a brief. */
export function isFixPrompt(prompt: string, contextAbove: string): boolean {
  return !!layoutAbove(contextAbove) && !LAYOUT_WORDS.test(prompt);
}

/** The line added to the task: the brief's summary the layout must hold, to copy at the top of the layout cell. */
export function briefTaskLines(brief: readonly string[]): string {
  return `The brief, summarised as brief lines: the layout's programme and cut trees hold exactly these rooms, each on the storey its line names${brief.filter((l) => !/^brief roof:/i.test(l)).length > 1 ? ', with the stair in the same place on every storey' : ''}. In the programme a brief's word gives the function: living Living, kitchen Kitchen, dining Dining, bedroom Bedroom, bath (a shower room too) Bath, wc WC, hall Circulation, storage Storage, office Office; stair is \`= stair\`, a terrace \`= outdoor terrace\`. Put these lines unchanged at the top of the layout cell:
${brief.join('\n')}`;
}

/** A line for the notebook: how many of the brief's checks the answer's layouts meet (none when it has no brief lines). */
export function briefVerdictLine(verdicts: readonly LayoutVerdict[]): string | null {
  const counts = verdicts.map((v) => briefCounts(v.read));
  const total = counts.reduce((n, c) => n + c.total, 0);
  if (!total) return null;
  return `Brief checks: ${counts.reduce((n, c) => n + c.met, 0)} of ${total} met.`;
}

// ------------------------------------------------------------ a cut's positions counted (no model needed)

const num = (v: number) => String(Math.round(v * 100) / 100);

/**
 * A layout's cuts whose positions do not match their parts (`y@+1.80 [bath, wc, bed2]`: the commonest error a small model
 * makes, and one its repair round rarely fixes), counted again without a model: positions in metres are extended by their own
 * step (`+1.80` → `+1.80,+3.60`; `2.40,5.40` → `2.40,5.40,8.40`), extra ones dropped from the end; axis names and sums are left
 * alone. The engine reads the result before it stays; `fixed` counts the cuts changed.
 */
export function fixCutCounts(text: string): { text: string; fixed: number } {
  let fixed = 0;
  let out = '';
  let i = 0;
  const re = /([xy])@([^\s[\]]+)\s*\[/g;
  for (let m = re.exec(text); m; m = re.exec(text)) {
    const open = m.index + m[0].length - 1;
    // The parts at the top level of the brackets.
    let depth = 0;
    let parts = 1;
    let close = -1;
    for (let k = open; k < text.length; k++) {
      const c = text[k];
      if (c === '[') depth++;
      else if (c === ']') { depth--; if (depth === 0) { close = k; break; } }
      else if (c === ',' && depth === 1) parts++;
    }
    if (close < 0) break;
    const positions = m[2].split(',').filter(Boolean);
    const want = parts - 1;
    let next = positions;
    if (positions.length > want && want >= 1) next = positions.slice(0, want);
    else if (positions.length < want) {
      const rel = positions.every((p) => /^\+\d+(\.\d+)?$/.test(p));
      const abs = positions.every((p) => /^\d+(\.\d+)?$/.test(p) && p.includes('.'));
      const vals = positions.map((p) => Number(p.replace('+', '')));
      if (rel && vals.length) {
        const step = vals.length > 1 ? vals[vals.length - 1] - vals[vals.length - 2] : vals[0];
        next = [...positions];
        for (let k = vals.length; k < want; k++) next.push(`+${num(vals[vals.length - 1] + step * (k - vals.length + 1))}`);
      } else if (abs && vals.length > 1) {
        const step = vals[vals.length - 1] - vals[vals.length - 2];
        next = [...positions];
        for (let k = vals.length; k < want; k++) next.push(num(vals[vals.length - 1] + step * (k - vals.length + 1)));
      }
    }
    if (next !== positions && next.join(',') !== positions.join(',')) {
      out += text.slice(i, m.index) + `${m[1]}@${next.join(',')} `;
      i = open;
      fixed++;
    }
  }
  return { text: out + text.slice(i), fixed };
}

/** An answer whose layout cells (only those) have their cuts counted again (`fixCutCounts`), the cells' form kept. */
export function fixAnswerCuts(answer: string): { answer: string; fixed: number } {
  const lines = answer.split('\n');
  let fixed = 0;
  for (let i = 0; i < lines.length; i++) {
    if (!/^#\s*%%\s*\[layout\]/i.test(lines[i])) continue;
    let j = i + 1;
    while (j < lines.length && !/^#\s*%%/.test(lines[j])) j++;
    const r = fixCutCounts(lines.slice(i + 1, j).join('\n'));
    if (r.fixed) { lines.splice(i + 1, j - i - 1, ...r.text.split('\n')); fixed += r.fixed; }
    i = j - 1;
  }
  return { answer: lines.join('\n'), fixed };
}
