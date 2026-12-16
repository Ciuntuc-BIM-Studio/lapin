/**
 * After a double click on a view placed on a sheet opened that view (in-app idea #308): a small notice, not modal, with Back to sheet
 * (the sheet it came from) and Stay here. It goes by itself when the user moves to another view.
 */

import { useEffect } from 'react';
import { useSession } from '../engine/session';
import { useUi } from '../app/store';
import { backToSheet, clearSheetReturn, stillThere, useSheetReturn } from '../viewport/sheetReturn';

export function BackToSheetNotice() {
  const back = useSheetReturn((s) => s.back);
  const ui = useUi();
  const sheet = useSession((s) => (back ? s.nodes.get(back.sheetId) : undefined));
  const here = !!back && !!sheet && stillThere(back, ui);
  // The offer ends with the view it was made for (or when the sheet is gone).
  useEffect(() => { if (back && !here) clearSheetReturn(); }, [back, here]);
  if (!back || !here) return null;
  const label = `${String(sheet?.props.number ?? '')} ${sheet?.name ?? ''}`.trim();
  return (
    <div className="notice notice-status notice-back-sheet" role="status" data-testid="back-to-sheet">
      <span data-no-i18n>{label}</span>
      <button type="button" className="btn small" data-action="back-to-sheet" onClick={() => { useUi.setState(backToSheet(back)); clearSheetReturn(); }}>Back to sheet</button>
      <button type="button" className="btn small" data-action="stay-here" onClick={clearSheetReturn}>Stay here</button>
    </div>
  );
}
