/** What a part's picture is kept by (docs/plan-parts-editor.md §4): the part and what its definition says, so the picture is drawn again only when the definition changed. */

/** A short hash of a text (FNV-1a), hex. */
export function hashText(text: string): string {
  let h = 0x811c9dc5;
  for (let i = 0; i < text.length; i++) { h ^= text.charCodeAt(i); h = Math.imul(h, 0x01000193); }
  return (h >>> 0).toString(16);
}

export const pictureKey = (id: string, def: unknown): string => `${id}:${hashText(JSON.stringify(def ?? null))}`;
