/**
 * The Quad on sheets (in-app report #296, decision 4180): the commands of a view placed on a sheet (open it, pin or unpin it, take it
 * off the sheet) and of the sheet with its title block (draw on it, its title block, export its PDF). Their ids and labels are the
 * editor's rows (quadSets.ts `VIEWPORT_ROWS`, `SHEET_ROWS`); the actions are here. Annotations drawn on a sheet's paper are elements
 * (IfcAnnotation) and take the element's Quad, by their kind (quadSets.ts `quadClass`).
 */

import { useUi } from '../app/store';
import { execute } from '../engine/session';
import { exportFile } from '../engine/files';
import { openPlaced } from '../viewport/sheetOpen';
import { offerSheetReturn } from '../viewport/sheetReturn';
import { openPaper } from '../viewport/paperView';
import { titleBlocksDialog } from '../modules/core/titleBlocks/TitleBlocksDialog';
import { BLANK } from '../modules/core/titleBlocks/titleBlocks';
import { SHEET_ROWS, VIEWPORT_ROWS, type BuiltInRow } from './quadSets';
import type { QuadCommand, QuadContext } from './quad';

const row = (rows: readonly BuiltInRow[], id: string): BuiltInRow => rows.find((r) => r.id === id)!;

/** The sheet's or its placed view's own commands for the Quad; none for anything else. */
export function sheetEdits(ctx: QuadContext): QuadCommand[] {
  const editable = ctx.node.editable;
  const place = ctx.place;
  if (place?.kind === 'viewport') {
    const view = ctx.nodes.get(place.viewId);
    const cmd = (id: string, run: () => void, disabled = false, label?: string): QuadCommand => ({ id, label: label ?? row(VIEWPORT_ROWS, id).label, run, disabled });
    return [
      cmd('quad.vp.open', () => {
        const to = openPlaced(place.viewId, view);
        if (to) { useUi.setState(to); offerSheetReturn(place.sheetId, to); }
      }, !openPlaced(place.viewId, view)),
      cmd('quad.vp.pin', () => void execute('sheet.updateViewport', { id: place.sheetId, viewportId: place.viewportId, pinned: !place.pinned }), !editable, place.pinned ? 'Unpin' : 'Pin to the sheet'),
      cmd('quad.vp.remove', () => void execute('sheet.removeViewport', { id: place.sheetId, viewportId: place.viewportId }), !editable),
    ];
  }
  if (ctx.node.type !== 'LapinSheet') return [];
  const sheet = ctx.node;
  const cmd = (id: string, run: () => void, disabled = false): QuadCommand => ({ id, label: row(SHEET_ROWS, id).label, run, disabled });
  return [
    cmd('quad.sheet.annotate', () => useUi.setState(openPaper(sheet.id)), !editable),
    cmd('quad.sheet.titleBlock', () => {
      const own = typeof sheet.props.titleBlockId === 'string' ? sheet.props.titleBlockId : '';
      titleBlocksDialog.open = own && own !== BLANK ? own : null;
      useUi.setState({ dialog: 'titleBlocks' });
    }),
    cmd('quad.sheet.pdf', () => {
      const base = `${sheet.props.number ?? ''} ${sheet.name}`.trim();
      void exportFile('export.pdf', { sheets: [sheet.id] }, `${base}.pdf`, 'pdf');
    }),
  ];
}
