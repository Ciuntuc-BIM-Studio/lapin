/**
 * A dialog pinned as a panel (audit P23): the dialogs whose task is "see the effect while I tune it" (Visibility / Graphics,
 * Materials) can leave the modal layer and live as a tab of the Properties dock, their changes applying as made, as they
 * already do. One dialog is pinned at a time; opening the same dialog from anywhere (a menu, "Open in Materials…") takes it
 * back to the modal, so there is never a copy of it on the screen twice. What the dialog remembers is its own.
 */

import { create } from 'zustand';
import { showPropsTab, usePanels } from './panels';
import { useUi } from './store';

/** The dialogs that may be pinned (their ids in `useUi.dialog`). */
export const PINNABLE = ['visibility', 'materials'] as const;
export type PinnableDialog = (typeof PINNABLE)[number];
/** The tab's name. */
export const PINNED_NAME: Record<PinnableDialog, string> = { visibility: 'Visibility / Graphics', materials: 'Materials' };
export const isPinnable = (id: string | null | undefined): id is PinnableDialog => !!id && (PINNABLE as readonly string[]).includes(id);

/** The width the dock gets when a dialog is pinned into it (the user's own width, when wider, stays). */
export const PINNED_MIN_WIDTH = 420;

interface PinnedState { id: PinnableDialog | null }
export const usePinned = create<PinnedState>(() => ({ id: null }));

/** Turns the open dialog into the dock's pinned tab. */
export function pinDialog(id: PinnableDialog): void {
  usePinned.setState({ id });
  if (useUi.getState().dialog === id) useUi.setState({ dialog: null });
  const panels = usePanels.getState();
  if (panels.propsWidth < PINNED_MIN_WIDTH) usePanels.setState({ propsWidth: PINNED_MIN_WIDTH });
  showPropsTab('pinned');
}

/** Takes the pinned dialog off the dock; `reopen` shows it as the modal dialog again. */
export function unpinDialog(reopen: boolean): void {
  const id = usePinned.getState().id;
  if (!id) return;
  usePinned.setState({ id: null });
  if (usePanels.getState().propsTab === 'pinned') showPropsTab('properties');
  if (reopen) useUi.setState({ dialog: id });
}

// The same dialog asked for while pinned (a menu, a link from a field): it comes up as the modal one, the pin goes.
useUi.subscribe((s) => {
  const id = usePinned.getState().id;
  if (id && s.dialog === id) {
    usePinned.setState({ id: null });
    if (usePanels.getState().propsTab === 'pinned') usePanels.setState({ propsTab: 'properties' });
  }
});
