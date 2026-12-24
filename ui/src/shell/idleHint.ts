/**
 * The hint bar with no tool running (audit P11): the keys that work on a selection or on the grip under the pointer, which
 * were only in a hover `title` (Tab picks one of shared grips, Alt moves one). `idleHint` says which keys to show now;
 * GripLayer tells the store which kind of grip the pointer is on.
 */

import { create } from 'zustand';

/** What the pointer is on among the grips: nothing, one element's grip, or a grip several elements share. */
export type GripHover = 'single' | 'shared' | null;

export const useGripHover = create<{ hover: GripHover }>(() => ({ hover: null }));

/** One keycap and what it does (the words are phrases, each in every language). */
export interface IdleKey { key: string; does: string }

export function idleHint(o: { tool: string | null; grip: GripHover; selected: number }): IdleKey[] | null {
  if (o.tool) return null;
  if (o.grip === 'shared') return [{ key: 'Tab', does: 'picks the next one' }, { key: 'Alt', does: 'moves this one alone' }, { key: 'Shift', does: 'constrains the move' }];
  if (o.grip === 'single') return [{ key: 'Shift', does: 'constrains the move' }, { key: 'Ctrl', does: 'copies while dragging' }, { key: 'Esc', does: 'cancels the drag' }];
  if (o.selected > 0) return [{ key: 'Delete', does: 'deletes the selection' }, { key: 'Esc', does: 'deselects' }, { key: 'Tab', does: 'held, lists what is under the pointer' }];
  return null;
}
