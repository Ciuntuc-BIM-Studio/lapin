/**
 * A 3D mouse's buttons (docs/plan-3d-mouse.md S1): each one does what Preferences → Mouse → 3D mouse gives it, a view
 * action listed here (the standard views, framing, orthographic) or any command of Lapin's (the same ids the keyboard
 * shortcuts bind). Followed for the whole app from the first view shown, so a button works in plans and sheets too (framing,
 * commands); the view actions that turn the camera act on the 3D view when it is shown.
 */

import { commands, runCommand } from '../app/commands';
import { findTool } from '../platform/modules';
import { Redo2, Save, Undo2 } from 'lucide-react';
import { STANDARD, useCamera } from './camera';
import { pressed, resumeSpaceNav, setSpaceNavSettings, useSpaceNav } from './spaceNav';
import { zoomHost } from './zoom';
import { navigationClaimed, setNavigationActions, type NavigationAction } from './navProviders';
import { t } from '../i18n';

export interface SpaceAction { id: string; label: string; run: () => void }

const cameraApi = () => useCamera.getState().api;
const turnTo = (p: { azimuth: number; pitch: number }) => cameraApi()?.orbitTo(p);
const turnBy = (dAzimuth: number) => { const c = useCamera.getState(); cameraApi()?.orbitTo({ azimuth: c.azimuth + dAzimuth }); };

/** The view actions a button can have, beside the commands. */
export const SPACE_ACTIONS: SpaceAction[] = [
  // The active pane's fit (zoom.ts): a plan's beside a 3D view fits the plan; the 3D view's frames the model's main body.
  { id: 'space.fit', label: 'Fit: the whole model', run: () => { const h = zoomHost(); if (h) h.fitAll(); else cameraApi()?.fit(true); } },
  { id: 'space.fitSelection', label: 'Fit: the selection', run: () => runCommand('app.zoomSelection') },
  { id: 'space.planIso', label: 'Plan or isometric (turns between them)', run: () => turnTo(useCamera.getState().pitch < -1.4 ? STANDARD.SW : STANDARD.plan) },
  { id: 'space.top', label: 'View: top', run: () => turnTo(STANDARD.plan) },
  { id: 'space.front', label: 'View: front (from the south)', run: () => turnTo(STANDARD.S) },
  { id: 'space.back', label: 'View: back (from the north)', run: () => turnTo(STANDARD.N) },
  { id: 'space.left', label: 'View: left (from the west)', run: () => turnTo(STANDARD.W) },
  { id: 'space.right', label: 'View: right (from the east)', run: () => turnTo(STANDARD.E) },
  { id: 'space.isoSW', label: 'View: isometric south-west', run: () => turnTo(STANDARD.SW) },
  { id: 'space.isoSE', label: 'View: isometric south-east', run: () => turnTo(STANDARD.SE) },
  { id: 'space.isoNE', label: 'View: isometric north-east', run: () => turnTo(STANDARD.NE) },
  { id: 'space.isoNW', label: 'View: isometric north-west', run: () => turnTo(STANDARD.NW) },
  { id: 'space.turnLeft', label: 'Turn the view 90° left', run: () => turnBy(-Math.PI / 2) },
  { id: 'space.turnRight', label: 'Turn the view 90° right', run: () => turnBy(Math.PI / 2) },
  { id: 'space.ortho', label: 'Perspective or orthographic', run: () => cameraApi()?.setOrtho(!useCamera.getState().ortho) },
  { id: 'space.dominant', label: '3D mouse: one axis at a time on or off', run: () => setSpaceNavSettings({ dominant: !useSpaceNav.getState().settings.dominant }) },
  { id: 'space.escape', label: 'Escape (cancel, leave)', run: () => {
    const to = (document.activeElement as HTMLElement | null) ?? document.body;
    for (const type of ['keydown', 'keyup'] as const) to.dispatchEvent(new KeyboardEvent(type, { key: 'Escape', code: 'Escape', bubbles: true }));
  } },
];

/** What an action id is called (a view action's label, a command's name), for Preferences. */
export function actionLabel(id: string): string {
  return SPACE_ACTIONS.find((a) => a.id === id)?.label ?? commands().find((c) => c.id === id)?.label ?? id;
}

export function runSpaceAction(id: string): void {
  if (!id) return;
  const own = SPACE_ACTIONS.find((a) => a.id === id);
  if (own) own.run();
  else runCommand(id);
}

/** The icons the ribbon's quick bar shows for commands that are not tools (Ribbon.tsx). */
const BAR_ICONS: Record<string, NavigationAction['icon']> = { 'app.undo': Undo2, 'app.redo': Redo2, 'app.save': Save };

/**
 * What a navigation provider (SDK 1.6, navProviders.ts) offers on a device's buttons: the view actions above, then every
 * command by its category, each with the tool's icon when it is one.
 */
function actionList(): NavigationAction[] {
  const view = SPACE_ACTIONS.map((a) => ({ id: a.id, label: t(a.label), group: t('3D mouse: view') }));
  const rest = commands().filter((c) => !c.id.startsWith('space.'))
    .map((c) => ({ id: c.id, label: t(c.label), group: t(c.category), icon: findTool(c.id)?.icon ?? BAR_ICONS[c.id] }));
  return [...view, ...rest];
}
setNavigationActions({ list: actionList, run: runSpaceAction });

let started = false;

/** Follows the buttons for the whole app (once). */
export function startSpaceButtons(): void {
  if (started) return;
  started = true;
  let before = useSpaceNav.getState().buttons;
  useSpaceNav.subscribe((st) => {
    if (st.buttons === before) return;
    const down = pressed(before, st.buttons);
    before = st.buttons;
    // Not while Preferences learns a button: the press only says which one it is. Nor while a navigation provider
    // (navProviders.ts) has the device: its driver gives the buttons.
    if (document.querySelector('[data-space-learning]') || navigationClaimed()) return;
    for (const b of down) runSpaceAction(st.settings.buttons[b] ?? '');
  });
}

/** The 3D mouse for the whole app, from the first view shown (a plan, a drawing, a sheet or the 3D): its buttons, and a device the browser already allowed opened. */
export function startSpaceNav(): void {
  startSpaceButtons();
  void resumeSpaceNav();
}
