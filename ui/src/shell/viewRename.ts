/**
 * Renaming a view, sheet or schedule from the project browser and from its tab (forum: "is there a way to rename the tabs and
 * views?"). The pure rules: which rows and tabs can be renamed, and what a typed name does. The command is element.rename.
 */

import type { NodeDto } from '../engine/protocol';
import type { BrowserItem } from './browserSets';

/** Whether a row can be renamed: it has an entity of its own (the default {3D} and a level's default plan have none), and the session is not read-only. */
export function canRenameItem(item: Pick<BrowserItem, 'node' | 'kind' | 'storeyId'>, readOnly: boolean): boolean {
  return !readOnly && renameTargetId(item) !== null;
}

/** What `element.rename` names for a row: the view itself, or, for a level's own plan (it has no node: its name is the level's), the level. */
export function renameTargetId(item: Pick<BrowserItem, 'node' | 'kind' | 'storeyId'> & { id?: string }): string | null {
  if (item.node) return item.node.id;
  return item.kind === 'plan' && item.storeyId ? item.storeyId : null;
}

/** Whether a tab's view can be renamed: its id names a node in the model. */
export function canRenameViewId(id: string | null, nodes: ReadonlyMap<string, NodeDto>, readOnly: boolean): id is string {
  return !readOnly && id !== null && nodes.has(id);
}

/** The name a typed text sets: trimmed; null when it is empty or the same as the old one (nothing is sent). */
export function renameCommit(oldName: string, typed: string): string | null {
  const name = typed.trim();
  return name === '' || name === oldName.trim() ? null : name;
}

/** A guest who joined to look cannot edit; an editor can (EngineDispatcher.AllowedRemote lets doc.execute through for editors). */
export function readOnlyRole(guest: boolean, role: 'owner' | 'editor' | 'viewer' | undefined): boolean {
  return guest && role !== 'editor' && role !== 'owner';
}
