/** The Properties dock's tab for the pinned dialog (audit P23): the dialog's own component, drawn inside `.dialog-pinned`, its changes applying as made. */

import type { ComponentType } from 'react';
import { X } from 'lucide-react';
import { unpinDialog, usePinned, type PinnableDialog } from '../app/pinned';
import { dialog as moduleDialog } from '../platform/modules';
import { InPanel } from './PinButton';

/** The Properties dock's tab for the pinned dialog. */
export function PinnedPanel({ shell }: { shell?: Record<string, ComponentType> }) {
  const id = usePinned((s) => s.id) as PinnableDialog | null;
  const Dlg = id ? moduleDialog(id, shell) : null;
  if (!id || !Dlg) return <p className="muted small pinned-empty">Nothing is pinned. Use Pin as panel in the head of Materials or Visibility / Graphics.</p>;
  return (
    <div className="dialog-pinned" data-testid="pinned-panel" data-pinned={id}>
      <InPanel.Provider value><Dlg /></InPanel.Provider>
      <button type="button" className="icon pinned-close" data-action="dialog-unpin-close" title="Close" aria-label="Close the pinned panel" onClick={() => unpinDialog(false)}><X size={13} /></button>
    </div>
  );
}
