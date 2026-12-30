/**
 * "Modify" in the selection's right-click menu (forum chat, Akani, 18.12.2026): the Modify bar's editing commands (Move, Copy,
 * Rotate, Mirror, Offset, Stretch, Scale, Array, Delete) one click from the cursor. Each starts the very tool the Modify bar
 * and the ribbon start (`activate`), and shows the tool's keys. Only those that apply to the selection and the view are listed.
 */

import { createElement } from 'react';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { activate, findTool } from '../platform/modules';
import { isEditableLine } from '../viewport/cad/session';
import type { MenuItem } from './ContextMenu';

/** The tools of the submenu, in its order. */
export const MODIFY_MENU_TOOLS = ['modify.move', 'modify.copy', 'modify.rotate', 'modify.mirror', 'modify.offset', 'modify.stretch', 'cad.scale', 'modify.array', 'modify.delete'] as const;

/** What a view and a selection offer: which of the menu's tools apply. Offset and Stretch work in a plan only; Offset also needs a line to offset. */
export interface ModifyFacts { view: string; editable: boolean; offsettable: boolean }

export function modifyToolsFor(f: ModifyFacts): string[] {
  if (!f.editable) return [];
  return MODIFY_MENU_TOOLS.filter((id) => {
    if (id === 'modify.offset') return f.view === 'plan' && f.offsettable;
    if (id === 'modify.stretch') return f.view === 'plan';
    return true;
  });
}

/** The ids of the Modify tools that apply to the selection now (the selection toolbar's fixed buttons ask this). */
export function currentModifyToolIds(): string[] {
  const { selected, view } = useUi.getState();
  if (!selected.length) return [];
  const nodes = useSession.getState().nodes;
  const editable = selected.every((id) => nodes.get(id)?.editable);
  const offsettable = selected.length === 1 && (isEditableLine(selected[0]) || nodes.get(selected[0])?.type === 'IfcAnnotation');
  return modifyToolsFor({ view, editable, offsettable });
}

/**
 * The Modify tools for the selection as flat menu entries, in their order (the submenu's, and the Modify tab's first group).
 * `keysOf` gives a command's keys as the shortcuts show them (app/commands' bindingText, passed in by selectionMenu so this file
 * stays out of the commands ↔ menus import cycle).
 */
export function modifyCommandItems(keysOf: (id: string) => string = () => ''): MenuItem[] {
  const { selected, view } = useUi.getState();
  if (!selected.length) return [];
  const nodes = useSession.getState().nodes;
  const sel = selected.map((id) => nodes.get(id)).filter((n) => !!n);
  const editable = sel.length > 0 && sel.every((n) => n!.editable);
  const offsettable = selected.length === 1 && (isEditableLine(selected[0]) || nodes.get(selected[0])?.type === 'IfcAnnotation');
  const items: MenuItem[] = [];
  for (const id of modifyToolsFor({ view, editable, offsettable })) {
    const tool = findTool(id);
    if (!tool) continue;
    const keys = keysOf(id).split(', ')[0] || tool.shortcut || '';
    items.push({ label: tool.label, shortcut: keys || undefined, icon: createElement(tool.icon, { size: 14, strokeWidth: 1.5 }), onSelect: () => activate(tool) });
  }
  return items;
}

/** The Modify submenu for the selection, or nothing. */
export function modifyItems(keysOf: (id: string) => string = () => ''): MenuItem[] {
  const sub = modifyCommandItems(keysOf);
  return sub.length ? [{ label: 'Modify', submenu: sub, onSelect: () => undefined }] : [];
}
