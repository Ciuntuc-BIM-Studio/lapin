/**
 * Picking one body of a part in 3D while it is edited in the Parts editor (in-app idea #327): the engine keys each body's mesh
 * `part:<name>` (a cutter `cutter:<name>`, a driving body `driving:<name>`), a click reports the key, and the body is selected on
 * its own as `partId#key`, as a stair's railing is (the 3D view lights just that body). The part stays the primary selection, so
 * the Parameters stay where they are. A second click on the same body goes back to the whole part.
 */

const BODY_PREFIXES = ['part:', 'cutter:', 'driving:'];

/** Whether a mesh key is a body of a part. */
export const isBodyKey = (key: string | undefined | null): key is string => !!key && BODY_PREFIXES.some((p) => key.startsWith(p) && key.length > p.length);

/** The body's name in its key. */
export const bodyNameOfKey = (key: string): string => key.slice(key.indexOf(':') + 1);

/** The selection id of a body: its part, `#`, its key. */
export const bodyId = (partId: string, key: string): string => `${partId}#${key}`;

/** The key of the body of `partId` among the selected ids, or null. */
export function selectedBodyKey(selected: readonly string[], partId: string | null): string | null {
  if (!partId) return null;
  const hit = selected.find((s) => s.startsWith(`${partId}#`) && isBodyKey(s.slice(partId.length + 1)));
  return hit ? hit.slice(partId.length + 1) : null;
}

/** The mesh key of a body of this mode (the browser's row): a cutter and a driving body have their own prefixes. */
export const bodyKeyOf = (mode: string | undefined, name: string): string => `${mode === 'cutter' ? 'cutter' : mode === 'driving' ? 'driving' : 'part'}:${name}`;

/**
 * The selection after a click in 3D on `nodeId`, at the mesh keyed `part`, while `partId` is edited: that body alone, or the part
 * again when it was the body selected; null when the click is not on one of the part's bodies (the ordinary pick goes on).
 */
export function pickBodySelection(partId: string | null, nodeId: string | null, part: string | undefined, selected: readonly string[]): string[] | null {
  if (!partId || nodeId !== partId || !isBodyKey(part)) return null;
  return selectedBodyKey(selected, partId) === part ? [partId] : [bodyId(partId, part)];
}
