/**
 * Prompts that write a space layout (docs/plan-space-layout.md §1.7, decision 3587, stage 4): for a brief ("a P+1E house for
 * 4, three bedrooms upstairs, living to the south") the notebook's prompt cell answers with a `# %% [layout]` cell (axes,
 * programme, requirements, a first cut tree per storey) and a code cell that builds it. What the model is told (the grammar,
 * compact, and one worked example whose checks all pass), when, and how its layout is checked by the engine's parser before
 * it stays (one repair round, as the code validator's).
 */

import { splitAnswer } from './notebook';
import type { LayoutDiagnostic } from './layout';
import { checkCounts, layoutChecks, type LayoutReadChecked } from '../architecture/spaceLayout/checks';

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
a or b may be a function word for all such spaces (bedroom, bath) or outside
P: y@2 [ x@B [living, kitchen], x@B [hall, stair] ]    a storey's cut tree: P ground floor, E first floor, E2 the next
P edge kitchen|living: open  the side between two spaces gets a role: open (no wall), glazed, partition, structural
Cut tree rules: x@B,C [a, b, c] cuts its part with vertical lines at x=B and x=C into parts west to east; y@2 [a, b] cuts with a horizontal line into parts south to north. Always one position fewer than parts. A position is an axis name (B, 2), metres from 0 (5.40; write 2.0 for 2 m when 2 is an axis) or +1.50 from the part's start. A part is a space id, a nested cut in brackets, or . for nothing. Every storey's tree covers the same axes; the stair and the hall by it are in the same place on every storey (same id); give every bedroom a side on the hall.`;

/** A worked example: a P+1E house for 3, every check of it met (engine/tests SpaceLayoutChecksTests reads it). */
export const LAYOUT_EXAMPLE = `x: A=0, B=+4.50, C=+3.90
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

/** The build cell that follows the example. */
export const LAYOUT_BUILD = `built = build(house, {"types": {"shell": 0.38, "structural": 0.25, "partition": 0.10}, "slab": 0.20})
print(built["counts"], built["roomArea"])`;

/** What the context pack adds for a layout's prompt: the grammar and the worked example as an answer. */
export function layoutGuideBlock(): string {
  return `${LAYOUT_GRAMMAR}

Example answer for "a P+1E house for 3, two bedrooms upstairs, a study, living to the west" (axes 8.40 × 8.40 m; a 1.20 m hall along axis B with the stair at its end; adapt the axes, rooms and needs to the brief):
# %% [layout] id="house"
${LAYOUT_EXAMPLE}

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
    let read: LayoutReadChecked | null = null;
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
  if (above && !LAYOUT_WORDS.test(prompt)) {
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
