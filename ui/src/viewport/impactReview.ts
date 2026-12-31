/**
 * A change reviewed in 3D before it is made (forum topic 404, post 5, mxw): a level moved (its elevation or height typed in the
 * Levels section, or its mark dragged or moved in a section or an elevation) is first run by the engine on its copy of the model
 * (`doc.preview` with `impact`, Session.PreviewImpact: the command's own handler, the same rebuild the edit would take). What it
 * would do is shown in the 3D view over the rest in halftone: red what would be removed or left with a problem, green what would be
 * extended or made, amber what would change otherwise (shorter, its height or offset), what only goes with its level as it is.
 * Enter or Confirm makes the change (one undo step, the same command); Esc or Cancel leaves the model as it was.
 *
 * When: Preferences → General → Review level changes. `auto` (the default) holds the change for review only when it would remove
 * something or leave a problem, or reshape at least `REVIEW_FROM` elements; `always` whenever it touches anything; `off` never.
 * Built for any command: `holdForReview` takes a command and its args, and a reviewer decides which commands it holds
 * (`executeReviewers` in engine/session.ts); only level moves are held so far.
 */

import { create } from 'zustand';
import type { Look } from '../platform/looks';
import type { NodeDto } from '../engine/protocol';

export type ImpactChange = 'moved' | 'extended' | 'shortened' | 'changed' | 'added' | 'removed' | 'same';
export type Box3 = [[number, number, number], [number, number, number]];

/** One element as the engine answers it (Session.PreviewImpact). */
export interface ImpactElement { id: string; type: string; change: ImpactChange; before?: Box3; after?: Box3; problem?: string }
export interface Impact { elements: ImpactElement[]; counts?: Partial<Record<ImpactChange | 'problem', number>>; considered?: number }

/** The colour classes the review draws: red, green, amber; `moved` is drawn as it is. */
export type ImpactClass = 'removed' | 'grown' | 'changed' | 'moved';

export const IMPACT_COLOURS: Record<Exclude<ImpactClass, 'moved'>, string> = { removed: '#d64545', grown: '#2e9e5b', changed: '#e09a12' };

/** The class an element is drawn in: a problem is red whatever its box does. */
export function impactClass(e: ImpactElement): ImpactClass {
  if (e.problem || e.change === 'removed') return 'removed';
  if (e.change === 'extended' || e.change === 'added') return 'grown';
  if (e.change === 'moved') return 'moved';
  return 'changed';
}

export interface ImpactSummary { removed: number; grown: number; changed: number; moved: number }

export function impactSummary(impact: Impact): ImpactSummary {
  const s: ImpactSummary = { removed: 0, grown: 0, changed: 0, moved: 0 };
  for (const e of impact.elements) s[impactClass(e)]++;
  return s;
}

export type ReviewMode = 'auto' | 'always' | 'off';
export const REVIEW_MODES: readonly ReviewMode[] = ['auto', 'always', 'off'];
/** In `auto`, the number of elements reshaped (extended, shortened, changed, made) from which a change is held for review. */
export const REVIEW_FROM = 10;

/** Whether a change is held for review: never `off`; `always` when it touches anything; `auto` for a loss, a problem, or many reshaped. */
export function shouldReview(mode: ReviewMode, impact: Impact | null | undefined): boolean {
  if (mode === 'off' || !impact || impact.elements.length === 0) return false;
  if (mode === 'always') return true;
  const s = impactSummary(impact);
  return s.removed > 0 || s.grown + s.changed >= REVIEW_FROM;
}

/**
 * The looks the review puts on the 3D view: each element in its class's colour (what only moves with its level as it is), every
 * other element shown in halftone at `opacity`. `ids`: every element the view draws.
 */
export function impactLooks(impact: Impact, ids: Iterable<string>, opacity: number): Record<string, Look> {
  const byId = new Map(impact.elements.map((e) => [e.id, impactClass(e)]));
  const looks: Record<string, Look> = {};
  for (const id of ids) {
    const c = byId.get(id);
    if (c === undefined) looks[id] = { opacity };
    else if (c !== 'moved') looks[id] = { color: IMPACT_COLOURS[c] };
  }
  return looks;
}

/** The boxes drawn where the reviewed elements would stand: those whose shape changes or that are made, in their class's colour. */
export function impactBoxes(impact: Impact): { box: Box3; colour: string }[] {
  const out: { box: Box3; colour: string }[] = [];
  for (const e of impact.elements) {
    const c = impactClass(e);
    if (c === 'moved' || !e.after) continue;
    out.push({ box: e.after, colour: IMPACT_COLOURS[c] });
  }
  return out;
}

/** Whether a command moves a level: a storey's levels typed, or a storey moved (dragged or moved in a section or an elevation). */
export function isLevelMove(command: string, args: Record<string, unknown>, nodes: ReadonlyMap<string, NodeDto>): boolean {
  if (command === 'storey.update') return ['elevation', 'height', 'top'].some((k) => args[k] != null);
  // A level moved by its marker's number or a temporary distance (decision 4984).
  if (command === 'storey.moveLevel') return true;
  if (command !== 'element.transform' || (args.op ?? 'move') !== 'move') return false;
  const ids = Array.isArray(args.ids) ? args.ids : [];
  return ids.length > 0 && ids.some((id) => typeof id === 'string' && nodes.get(id)?.type === 'IfcBuildingStorey');
}

/** The review open: the command held, what it would do, and how the user's answer is given back. */
export interface Review { command: string; args: Record<string, unknown>; impact: Impact; answer: (go: boolean) => void }

export const useImpactReview = create<{ review: Review | null }>(() => ({ review: null }));

/** Holds a command for the user's review: true once confirmed, false when cancelled (or replaced by another review). */
export function holdForReview(command: string, args: Record<string, unknown>, impact: Impact): Promise<boolean> {
  useImpactReview.getState().review?.answer(false);
  return new Promise<boolean>((resolve) => {
    const answer = (go: boolean) => { if (useImpactReview.getState().review?.answer === answer) useImpactReview.setState({ review: null }); resolve(go); };
    useImpactReview.setState({ review: { command, args, impact, answer } });
  });
}
