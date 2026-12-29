/**
 * The menus of the on-view controls (forum topic 551, docs/plan-viewport-pattern.md): the same Zoom menu in a plan, a section or
 * elevation and the 3D view, and the 3D view's one Display menu, which gathers what the ribbon splits over View → Render and
 * View → Graphics. Plain lists of entries over the commands that already exist: nothing here is a command of its own.
 */

import type { MenuItem } from '../shell/ContextMenu';
import type { VisualStyle } from '../app/visualStyle';
import { styleName } from '../app/visualStyle';
import type { RenderProfile } from './render3d';

/** What the Zoom menu may do in this view: the paper size is a drawing's own, and the selection needs one. */
export interface ZoomMenuState {
  paper: boolean;
  hasSelection: boolean;
}

/** The Zoom menu's entries; `run` starts the command of the id (the keys' own: ZE, ZS, ZOOM, ZI, ZO, ZP). */
export function zoomMenuItems(state: ZoomMenuState, run: (command: string) => void, paperSize: () => void): MenuItem[] {
  return [
    { label: 'Zoom to fit', shortcut: 'ZE', onSelect: () => run('app.zoomFit') },
    { label: 'Zoom to the selection', shortcut: 'ZS', disabled: !state.hasSelection, onSelect: () => run('app.zoomSelection') },
    { label: 'Zoom region', shortcut: 'ZOOM', onSelect: () => run('app.zoomRegion') },
    { label: 'Zoom in', shortcut: 'ZI', onSelect: () => run('app.zoomIn') },
    { label: 'Zoom out', shortcut: 'ZO', onSelect: () => run('app.zoomOut') },
    { label: 'Zoom before', shortcut: 'ZP', onSelect: () => run('app.zoomPrevious') },
    ...(state.paper ? [{ label: 'Paper size', shortcut: 'ZA', onSelect: paperSize }] : []),
  ];
}

export interface DisplayMenuState {
  visualStyle: VisualStyle;
  fog: boolean;
  profile: RenderProfile;
}

export interface DisplayMenuActions {
  setStyle: (style: Exclude<VisualStyle, 'xray'>) => void;
  toggleXray: () => void;
  toggleFog: () => void;
  open: (dialog: 'displayQuality' | 'sun') => void;
}

/** The profile's name in the Display menu. */
export const PROFILE_NAMES: Record<RenderProfile, string> = { drawing: 'Drawing', medium: 'Medium', realistic: 'Realistic', diagram: 'Diagram' };

/** The 3D view's Display menu: the visual style, X-ray and fog, then the dialogs that set the rest of how the view looks. */
export function displayMenuItems(state: DisplayMenuState, act: DisplayMenuActions): MenuItem[] {
  const style = (s: Exclude<VisualStyle, 'xray'>): MenuItem => ({ label: styleName(s).replace(/^./, (c) => c.toUpperCase()), checked: state.visualStyle === s, onSelect: () => act.setStyle(s) });
  return [
    { label: 'Visual style', heading: true, onSelect: () => {} },
    style('shaded'), style('edges'), style('hidden'), style('wireframe'),
    { label: 'X-ray', checked: state.visualStyle === 'xray', onSelect: act.toggleXray },
    { label: 'Fog', checked: state.fog, onSelect: act.toggleFog },
    { label: 'Look', heading: true, onSelect: () => {} },
    { label: 'Display quality…', hint: PROFILE_NAMES[state.profile], onSelect: () => act.open('displayQuality') },
    { label: 'Sky and landscape', onSelect: () => act.open('sun') },
    { label: 'Sun and shadows', onSelect: () => act.open('sun') },
  ];
}
