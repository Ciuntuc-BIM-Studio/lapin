/**
 * How a saved 3D view's drawing shows its faces on sheets and in the PDF (in-app question #236, decision 1197): its edges alone
 * (the default, as before), each face its material's colour, or the same shaded by the face's turn from the light. The engine
 * draws it (`view.setSurfaces3d`), so the sheet, its PDF and DXF print what the drawing shows.
 */

import type { VisualStyle } from '../app/visualStyle';

export type Surfaces3d = 'lines' | 'colours' | 'shaded';

export const SURFACES_3D: readonly [Surfaces3d, string][] = [['lines', 'Lines only'], ['colours', 'Material colours'], ['shaded', 'Shaded colours']];

export const SURFACES_3D_HELP = 'How the view draws on sheets and in the PDF: its edges alone, each face filled with its material\'s colour, or the same shaded as the faces turn from the light';

/** A 3D view's surfaces as its node says (lines when it says none). */
export function surfacesOf(props: Record<string, unknown> | undefined): Surfaces3d {
  const s = props?.surfaces;
  return s === 'colours' || s === 'shaded' ? s : 'lines';
}

/** What a 3D view saved from the 3D takes, as it is shown: shaded (with or without edges) in colour, X-ray and wireframe as lines. */
export function surfacesForStyle(style: VisualStyle): Surfaces3d {
  return style === 'shaded' || style === 'edges' || style === 'hidden' ? 'shaded' : 'lines';
}
