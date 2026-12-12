/**
 * The furniture types' groups (Seating, Beds, Storage…) fold in the Furniture types dialog (in-app idea #293); which are
 * folded is kept for the session, so the dialog opens as it was left.
 */

const KEY = 'lapin.furniture.foldedGroups';

export function readFolded(storage: Pick<Storage, 'getItem'> | null | undefined): Set<string> {
  try {
    const v = JSON.parse(storage?.getItem(KEY) ?? '[]');
    return new Set(Array.isArray(v) ? v.filter((x): x is string => typeof x === 'string') : []);
  } catch { return new Set(); }
}

export function writeFolded(storage: Pick<Storage, 'setItem'> | null | undefined, folded: ReadonlySet<string>): void {
  try { storage?.setItem(KEY, JSON.stringify([...folded])); } catch { /* a convenience only */ }
}

/** The set with one group folded or unfolded. */
export function toggleGroup(folded: ReadonlySet<string>, group: string): Set<string> {
  const next = new Set(folded);
  if (!next.delete(group)) next.add(group);
  return next;
}

const session = (): Storage | null => { try { return typeof sessionStorage === 'undefined' ? null : sessionStorage; } catch { return null; } };
export const loadFolded = (): Set<string> => readFolded(session());
export const saveFolded = (folded: ReadonlySet<string>): void => writeFolded(session(), folded);
