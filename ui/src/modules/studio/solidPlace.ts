/**
 * 3D commands from the same lines, in every place (docs/plan-unified-modelling.md §4.4, stage U5, decision 3803): EXTRUDE, REVOLVE,
 * SWEEP, LOFT and the boolean words ask the same in the model and in the Parts editor, and the place decides what is made. In the
 * model they make Studio solids, as before; in the Parts editor (a placed part in its edit mode) bodies of the part: a profile
 * picked on the part's open sketch is sent as it is (the engine writes the sketch back and adds the body, one undo step); with no
 * sketch open the part's sketch is named by a keyword. New, Join, Cut and Intersect are keywords there (default New).
 * SWEEP's path may be edges of other elements clicked in 3D (`Edges`), live by default, `Copy` a 3D path of its own.
 * This file holds the rules; index.tsx the steps.
 */

/** Where a 3D command runs: the model, or a part edited in place (its open sketch's board, when one is). */
export type SolidPlace = { kind: 'model' } | { kind: 'part'; partId: string; boardViewId: string | null };

export function solidPlace(editedPart: string | null, boardViewId: string | null): SolidPlace {
  return editedPart ? { kind: 'part', partId: editedPart, boardViewId } : { kind: 'model' };
}

export type BodyModeWord = 'new' | 'join' | 'cut' | 'intersect';

/** The mode keywords in the Parts editor: New, Join, Cut, Intersect (Inventor's, and Rhino's boolean words' meanings). */
export const MODE_KEYWORDS: Record<string, BodyModeWord> = { NEW: 'new', J: 'join', CUT: 'cut', INT: 'intersect' };

/** The mode as the prompt shows it. */
export const modeLabel = (m: BodyModeWord): string => ({ new: 'New', join: 'Join', cut: 'Cut', intersect: 'Intersect' })[m];

/** The keywords' part of a prompt in the Parts editor: `New/Join/Cut/Intersect: Cut`. */
export const modePrompt = (m: BodyModeWord): string => `New/Join/Cut/INTersect: ${modeLabel(m)}`;

/** A keyword for a sketch of the part: its id upper case, letters and digits only (`s2` → `S2`, `base` → `BASE`). */
export const sketchWord = (id: string): string => id.toUpperCase().replace(/[^A-Z0-9]/g, '') || 'S';

/** The part's sketches as keywords (those left out excepted), each word to its id; a word taken twice keeps the first. */
export function sketchKeywords(sketches: readonly { id: string; name?: string | null }[], leaveOut: readonly string[] = []): Record<string, string> {
  const out: Record<string, string> = {};
  for (const s of sketches) {
    if (leaveOut.includes(s.id)) continue;
    const w = sketchWord(s.id);
    if (!(w in out) && !(w in MODE_KEYWORDS)) out[w] = s.id;
  }
  return out;
}

/** The sketches listed in a prompt: `S2: Front/S3`. */
export function sketchList(sketches: readonly { id: string; name?: string | null }[], words: Record<string, string>): string {
  return Object.entries(words).map(([w, id]) => { const n = sketches.find((s) => s.id === id)?.name; return n ? `${w}: ${n}` : w; }).join('/');
}

/**
 * What a 3D command sends in the place it runs: the model's arguments as they are; in the Parts editor the mode (and, with no
 * sketch open, the part and its sketch). The class words and Cut (of the selected elements) are the model's only.
 */
export function placeArgs(place: SolidPlace, base: Record<string, unknown>, o: { mode?: BodyModeWord; sketchId?: string | null } = {}): Record<string, unknown> {
  if (place.kind === 'model') return base;
  const { class: _cls, cut: _cut, ...rest } = base;
  const args: Record<string, unknown> = { ...rest };
  if (o.mode && o.mode !== 'new') args.mode = o.mode;
  if (o.sketchId) { args.partId = place.partId; args.sketchId = o.sketchId; delete args.profileId; }
  return args;
}

/** An edge clicked in 3D for SWEEP's Edges: the element and the point and normal of the face it was clicked on. */
export interface EdgeClick { id: string; point: { x: number; y: number; z: number }; normal: { x: number; y: number; z: number } }

/**
 * How SWEEP's Edges puts the profile on the path (forum topic 613): a ready-made profile instead of a drafted one (`library`: a
 * project profile's `{profileId}` or a steel section's `{section}`), where a drafted one goes (`at`: as drawn, slid along the path,
 * square at its start; none: the engine chooses), and its turn (°), mirror and move across and up.
 */
export interface EdgeSweepPlacing { library?: Record<string, unknown> | null; at?: 'drawn' | 'slid' | 'square' | null; turn?: number; mirror?: boolean; across?: number; up?: number }

/** `studio.sweep`'s arguments along edges clicked: live (`pathRef`), or a 3D path of its own (`copy`). */
export function edgeSweepArgs(profileId: string | null, edges: readonly EdgeClick[], copy: boolean, o: EdgeSweepPlacing = {}): Record<string, unknown> {
  const j = (p: { x: number; y: number; z: number }) => [p.x, p.y, p.z];
  return {
    ...(o.library ? { profile: o.library } : { profileId }),
    pathRef: edges.map((e) => ({ id: e.id, point: j(e.point), normal: j(e.normal) })), ...(copy ? { copy: true } : {}),
    ...(o.at && !o.library ? { profileAt: o.at } : {}), ...(o.turn ? { profileTurn: o.turn } : {}), ...(o.mirror ? { profileMirror: true } : {}),
    ...(o.across ? { profileShiftX: o.across } : {}), ...(o.up ? { profileShiftY: o.up } : {}),
  };
}

/** A body of the part in a selection: `partId#part:Name`. */
export const bodySelection = (partId: string, name: string): string => `${partId}#part:${name}`;

/** The bodies of the part edited among the selected ids, by name, in the order selected. */
export function selectedBodies(selected: readonly string[], partId: string): string[] {
  const p = `${partId}#part:`;
  return selected.filter((s) => s.startsWith(p) && s.length > p.length).map((s) => s.slice(p.length));
}

/**
 * The boolean words in the Parts editor: the target (the body named first, or the one before the tool) and its tools; null when
 * the bodies named are not enough. `names` lists the part's bodies in their order.
 */
export function partBooleanArgs(partId: string, bodies: readonly string[], names: readonly string[], op: 'union' | 'subtract' | 'intersect'): { target: string; tools: string[]; op: string } | null {
  if (!bodies.length) return null;
  let [target, ...tools] = bodies;
  if (!tools.length) {
    const i = names.findIndex((n) => n.toLowerCase() === target!.toLowerCase());
    if (i <= 0) return null;
    tools = [target!];
    target = names[i - 1]!;
  }
  return { target: bodySelection(partId, target!), tools: tools.map((t) => bodySelection(partId, t)), op };
}
