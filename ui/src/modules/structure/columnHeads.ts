/**
 * A column type's capital and drop panel (decision 1019) as the structure types dialog edits them and as the engine takes them
 * (`capital: {shape, length, width, height}`, `dropPanel: {length, width, thickness}`, null for none). Only a rectangular,
 * round or polygonal section takes them; a round column's capital is round, its length the top's diameter.
 */

export type CapitalShape = 'none' | 'flared' | 'stepped';

export interface HeadDraft {
  capital: CapitalShape;
  capLength: number;
  capWidth: number;
  capHeight: number;
  drop: boolean;
  dropLength: number;
  dropWidth: number;
  dropThickness: number;
}

export const NO_HEAD: HeadDraft = { capital: 'none', capLength: 1.2, capWidth: 1.2, capHeight: 0.5, drop: false, dropLength: 2.4, dropWidth: 2.4, dropThickness: 0.25 };

const num = (v: unknown, fallback: number) => (typeof v === 'number' && Number.isFinite(v) && v > 0 ? v : fallback);

/** Whether a section's kind takes a head (the engine refuses a steel profile's). */
export const takesHead = (sectionKind: string | undefined): boolean => sectionKind === 'rectangle' || sectionKind === 'circle' || sectionKind === 'polygon';

/** A column type's head for the dialog (its props); the defaults where it has none. */
export function headDraftOf(props: Record<string, unknown>): HeadDraft {
  const c = props.capital as { shape?: string; length?: number; width?: number; height?: number } | undefined;
  const d = props.dropPanel as { length?: number; width?: number; thickness?: number } | undefined;
  const capOn = !!c && num(c.length, 0) > 0;
  const dropOn = !!d && num(d.length, 0) > 0;
  return {
    capital: capOn ? (c!.shape === 'stepped' ? 'stepped' : 'flared') : 'none',
    capLength: capOn ? num(c!.length, NO_HEAD.capLength) : NO_HEAD.capLength,
    capWidth: capOn ? num(c!.width, num(c!.length, NO_HEAD.capWidth)) : NO_HEAD.capWidth,
    capHeight: capOn ? num(c!.height, NO_HEAD.capHeight) : NO_HEAD.capHeight,
    drop: dropOn,
    dropLength: dropOn ? num(d!.length, NO_HEAD.dropLength) : NO_HEAD.dropLength,
    dropWidth: dropOn ? num(d!.width, num(d!.length, NO_HEAD.dropWidth)) : NO_HEAD.dropWidth,
    dropThickness: dropOn ? num(d!.thickness, NO_HEAD.dropThickness) : NO_HEAD.dropThickness,
  };
}

/** What createColumnType / updateType are sent for the head: each part, or null for none (a round capital without its width). */
export function headArgs(h: HeadDraft, sectionKind: string): { capital: Record<string, unknown> | null; dropPanel: Record<string, unknown> | null } {
  const capital = h.capital === 'none' ? null
    : { shape: h.capital, length: h.capLength, ...(sectionKind === 'circle' ? {} : { width: h.capWidth }), height: h.capHeight };
  const dropPanel = h.drop ? { length: h.dropLength, width: h.dropWidth, thickness: h.dropThickness } : null;
  return { capital, dropPanel };
}

/** A column type's head in a few words ("flared capital 1200 × 1200 · drop panel 2400 × 2400 × 250"); empty when it has none. */
export function describeHead(props: Record<string, unknown>, round: boolean, size: (m: number) => string): string {
  const h = headDraftOf(props);
  const parts: string[] = [];
  if (h.capital !== 'none') parts.push(`${h.capital} capital ${round ? `Ø${size(h.capLength)}` : `${size(h.capLength)} × ${size(h.capWidth)}`}`);
  if (h.drop) parts.push(`drop panel ${size(h.dropLength)} × ${size(h.dropWidth)} × ${size(h.dropThickness)}`);
  return parts.join(' · ');
}
