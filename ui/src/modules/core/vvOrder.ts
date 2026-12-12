/**
 * Visibility / Graphics: the categories A to Z when the user asks (in-app idea #294). The structure stays (a category's
 * subcategories stay under it, each list sorted on its own); names are compared as the interface shows them, in the
 * current language. The default order is the engine's, as before.
 */

const KEY = 'lapin.vv.alphabetical';

export function readAlphabetical(storage: Pick<Storage, 'getItem'> | null | undefined): boolean {
  try { return storage?.getItem(KEY) === '1'; } catch { return false; }
}

export function writeAlphabetical(storage: Pick<Storage, 'setItem'> | null | undefined, on: boolean): void {
  try { storage?.setItem(KEY, on ? '1' : '0'); } catch { /* a convenience only */ }
}

/** The list sorted by the shown name in the language (accents and case ignored); the list as it is when off. */
export function inOrder<T>(list: readonly T[], shownName: (item: T) => string, lang: string, alphabetical: boolean): T[] {
  if (!alphabetical) return [...list];
  return [...list].sort((a, b) => shownName(a).localeCompare(shownName(b), lang, { sensitivity: 'base' }));
}
