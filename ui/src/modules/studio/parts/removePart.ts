/**
 * Delete a part from the project (forum topic 451, item 4), from the Library's card or the Parts dialog: one nothing uses goes
 * after a confirmation; one in use (objects of it, or a device type drawn with it) asks for another part to take its place,
 * then goes, one undo step. Purge unused parts takes out every part nothing uses at once.
 */

import { notify } from '../../../app/store';
import type { NodeDto } from '../../../engine/protocol';
import { execute, useSession } from '../../../engine/session';
import { ask } from '../../../shell/AskBox';
import { confirmAction, phrase } from '../../../shell/prompts';

/** Whether a value holds `id` as one of its strings (the engine's own test of what names a part). */
const names = (v: unknown, id: string): boolean =>
  typeof v === 'string' ? v === id : Array.isArray(v) ? v.some((x) => names(x, id)) : !!v && typeof v === 'object' && Object.values(v).some((x) => names(x, id));

/** What else names a part by its id (a device type drawn with it, another part's definition): the first, or null. */
export function namedBy(nodes: ReadonlyMap<string, NodeDto>, id: string): NodeDto | null {
  for (const n of nodes.values()) if (n.id !== id && names(n.props, id)) return n;
  return null;
}

/** Delete a part, asking first; in use, asking which part takes its place. True when it went. */
export async function removePart(part: { id: string; name: string; uses: number }, others: readonly { id: string; name: string }[]): Promise<boolean> {
  const by = namedBy(useSession.getState().nodes, part.id);
  if (part.uses === 0 && !by) {
    if (!(await confirmAction('Delete the part „{name}”? Undo brings it back.', { name: part.name }))) return false;
    await execute('studio.deletePart', { id: part.id });
    return !useSession.getState().error;
  }
  const choices = others.filter((o) => o.id !== part.id).map((o) => ({ value: o.id, label: o.name }));
  const why = part.uses > 0 ? phrase('{n} objects are of „{name}”.', { n: part.uses, name: part.name }) : phrase('„{name}” is used by „{by}”.', { name: part.name, by: by?.name ?? '' });
  if (choices.length === 0) { notify(`${why} ${phrase('Make or add another part to take its place first.')}`); return false; }
  const r = await ask(phrase('Delete the part „{name}”', { name: part.name }), [{ key: 'into', label: phrase('Another part takes its place'), value: choices[0].value, choices }], { message: why });
  if (!r) return false;
  await execute('studio.deletePart', { id: part.id, replaceWith: String(r.into) });
  return !useSession.getState().error;
}

/** Purge unused parts: every part no object is of and nothing names, at once (one undo step). */
export async function purgeParts(count: number): Promise<void> {
  if (count === 0) { notify(phrase('Every part is in use: nothing to purge.')); return; }
  if (!(await confirmAction('Delete the {n} parts nothing uses? Undo brings them back.', { n: count }))) return;
  const r = await execute('studio.purgeParts', {}) as { removed?: string[] } | null;
  const n = r?.removed?.length ?? 0;
  if (!useSession.getState().error) notify(n === 1 ? phrase('One part deleted: {names}.', { names: r!.removed!.join(', ') }) : phrase('{n} parts deleted: {names}.', { n, names: (r?.removed ?? []).join(', ') }));
}

/** How many parts a purge would take out, as the interface knows them (the engine decides). */
export const unusedParts = (parts: readonly { id: string; uses: number }[], nodes: ReadonlyMap<string, NodeDto>): number =>
  parts.filter((p) => p.uses === 0 && !namedBy(nodes, p.id)).length;
