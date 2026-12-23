/**
 * A sheet's print colours (forum topic 611, decisions 4360–4369), as Revit's print setting: Colour (as drawn), Greyscale (every
 * colour its grey by luminance) and Black lines (coloured lines and texts black, fills grey). The engine draws the sheet in them,
 * so the screen, Print, the PDF and the DXF show the same; chosen on the sheet, on a view placed on it, as the project's default
 * for sheets that choose none, and in Manage → Publish… for one export.
 */

import { execute } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';

export type PrintColour = 'colour' | 'greyscale' | 'blackLines';

/** The modes with their names in the interface, in order. */
export const PRINT_COLOURS: [PrintColour, string][] = [['colour', 'Colour'], ['greyscale', 'Greyscale'], ['blackLines', 'Black lines']];

const isMode = (v: unknown): v is PrintColour => v === 'colour' || v === 'greyscale' || v === 'blackLines';

/** A mode's name in the interface. */
export const printColourLabel = (m: PrintColour) => PRINT_COLOURS.find(([k]) => k === m)![1];

/** The project's mode for the sheets that choose none (Colour when it says none). */
export const projectPrintColour = (nodes: Map<string, NodeDto>): PrintColour => {
  for (const n of nodes.values()) if (n.type === 'IfcProject') return isMode(n.props.sheetColorMode) ? n.props.sheetColorMode : 'colour';
  return 'colour';
};

/** A sheet's own mode ('' when it keeps the project's). */
export const sheetPrintColour = (sheet: NodeDto): PrintColour | '' => (isMode(sheet.props.colorMode) ? sheet.props.colorMode : '');

/** A sheet's mode set ('' gives it back the project's); with a viewport, that view's on it ('' gives it back the sheet's). One undo step. */
export const setPrintColour = (sheetId: string, mode: PrintColour | '', viewportId?: string) =>
  execute('sheet.colorMode', { id: sheetId, colorMode: mode || null, ...(viewportId ? { viewportId } : {}) });

/** The project's mode for every sheet that chooses none. One undo step. */
export const setProjectPrintColour = (mode: PrintColour) => execute('sheet.colorMode', { project: true, colorMode: mode });

/** A placed view's right-click entries: as the sheet, or a mode of its own, the one it has ticked. */
export function viewportColourItems(sheetId: string, viewportId: string, own: string | null | undefined) {
  const current = isMode(own) ? own : '';
  const items: [PrintColour | '', string][] = [['', 'Print colours: as the sheet'], ['colour', 'Print colours: Colour'], ['greyscale', 'Print colours: Greyscale'], ['blackLines', 'Print colours: Black lines']];
  return items.map(([k, label]) => ({ label, checked: current === k, onSelect: () => void setPrintColour(sheetId, k, viewportId) }));
}
