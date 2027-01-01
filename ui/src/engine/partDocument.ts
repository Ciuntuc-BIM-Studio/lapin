/**
 * The part document a window is bound to (docs/plan-parts-editor-window.md §2.1, §4.1): the Parts editor window is this interface
 * started with `?document=part:<n>`, its connection bound to that document (`session.bind`, sent by session.ts before the model is
 * read), so it reads and edits the part's model, never the project's. Null for the project's windows. Kept apart, with no imports, so
 * the session and the Studio module both read it.
 */

/** The part window's URL keys: the document, and the part's placed object, type and storey in it (what the editor opens on). */
export interface PartWindowUrl { document: string; instanceId: string | null; typeId: string | null; storeyId: string | null }

/** The part document named by a URL's search, or null. */
export function partWindowFromUrl(search: string): PartWindowUrl | null {
  const q = new URLSearchParams(search);
  const document = q.get('document');
  if (!document || !/^part:\d+$/.test(document)) return null;
  return { document, instanceId: q.get('instance'), typeId: q.get('type'), storeyId: q.get('storey') };
}

/** This window's (read once). */
export const thisPartWindow: PartWindowUrl | null = typeof window === 'undefined' ? null : partWindowFromUrl(window.location.search);

/** The part document this window is bound to, or null in the project's windows. */
export const boundDocument = (): string | null => thisPartWindow?.document ?? null;
