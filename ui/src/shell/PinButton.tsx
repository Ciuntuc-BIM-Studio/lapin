/**
 * "Pin as panel" (audit P23): the button in the head of a dialog that may live in the Properties dock (the tab that shows the
 * pinned dialog is PinnedPanel.tsx, apart so that the dialogs importing this button do not import the modules). The dialog is the same component, drawn inside `.dialog-pinned` (theme.css makes its backdrop and
 * box fill the tab); its changes apply as made, so nothing else is needed to keep it live.
 */

import { createContext, useContext } from 'react';
import { PanelRightClose, PanelRightOpen } from 'lucide-react';
import { isPinnable, pinDialog, unpinDialog } from '../app/pinned';

export const InPanel = createContext(false);

/** The button of a dialog's head: pins it into the dock, or (in the dock) opens it as a dialog again. Nothing for a dialog that cannot be pinned. */
export function PinButton({ id }: { id: string }) {
  const inPanel = useContext(InPanel);
  if (!isPinnable(id)) return null;
  return inPanel
    ? <button type="button" className="icon" data-action="dialog-unpin" title="Open as a dialog" aria-label="Open as a dialog" onClick={() => unpinDialog(true)}><PanelRightClose size={14} /></button>
    : <button type="button" className="icon" data-action="dialog-pin" title="Pin as a panel beside the properties, changes apply as you make them" aria-label="Pin as panel" onClick={() => pinDialog(id)}><PanelRightOpen size={14} /></button>;
}

