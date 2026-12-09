/**
 * The right-click menu of a running tool or command (in-app report #262): Cancel (the same as Esc) and Switch to
 * selection. Right-click still means Enter where a tool has points to finish (forum topic 373); this menu is
 * what it opens when there is nothing to finish yet, so the mouse alone can always leave a command.
 */

import { setTool, useUi } from '../../app/store';
import type { MenuItem } from '../../shell/ContextMenu';
import { cancel, useCad } from './session';

/** Whether a tool or a command is running, that is, whether this menu has something to leave. */
export function toolRunning(): boolean {
  return !!useUi.getState().tool || !!useCad.getState().step;
}

/** The entries for a running tool or command; none when nothing runs. */
export function toolMenuItems(): MenuItem[] {
  if (!toolRunning()) return [];
  return [
    {
      label: 'Cancel', shortcut: 'Esc',
      // The key itself, so each view's own Esc rule (a reference point, a held measure, the placed points) applies as it does from the keyboard.
      onSelect: () => { document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', code: 'Escape', bubbles: true, cancelable: true })); },
    },
    { label: 'Switch to selection', onSelect: () => { cancel(); setTool(null); } },
  ];
}
