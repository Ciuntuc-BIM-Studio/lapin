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
  /** The Diagram look is on with its white variant (the white model). */
  whiteModel?: boolean;
  /** The grid's axes in 3D: on the working storey's level, and the bubbles as spheres (forum topic 663). Absent: not offered. */
  gridAxes?: { atStorey: boolean; sphere: boolean };
}

export interface DisplayMenuActions {
  setStyle: (style: Exclude<VisualStyle, 'xray'>) => void;
  toggleXray: () => void;
  toggleFog: () => void;
  /** The white model: the Diagram profile with every element a light white-grey, or back to the profile it was over. */
  toggleWhite?: () => void;
  toggleGridAtStorey?: () => void;
  toggleGridSphere?: () => void;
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
    ...(act.toggleWhite ? [{ label: 'White model', checked: !!state.whiteModel, onSelect: act.toggleWhite }] : []),
    { label: 'Sky and landscape', onSelect: () => act.open('sun') },
    { label: 'Sun and shadows', onSelect: () => act.open('sun') },
    ...(state.gridAxes && act.toggleGridAtStorey && act.toggleGridSphere ? [
      { label: 'Grid axes', heading: true, onSelect: () => {} },
      { label: 'Axes at the working storey', checked: state.gridAxes.atStorey, onSelect: act.toggleGridAtStorey },
      { label: 'Axis bubbles as spheres', checked: state.gridAxes.sphere, onSelect: act.toggleGridSphere },
    ] : []),
    // Apart from the look: how hard this computer works for it (the render profile, resolution while moving, effects).
    { label: 'This computer', heading: true, onSelect: () => {} },
    { label: 'Display quality…', hint: PROFILE_NAMES[state.profile], onSelect: () => act.open('displayQuality') },
  ];
}

/** The dialogs a plan's, section's or elevation's Display menu opens. */
export type Display2dDialog = 'visibility' | 'viewRange' | 'viewSettings' | 'planStoreys' | 'objectStyles';

/**
 * The Display menu of a plan, a section or an elevation (docs/plan-ui-consistency.md, U5): the same place and name as the 3D view's, over
 * what the ribbon's Graphics group has (what is drawn, the view's range and style, the object styles). Entries that are a plan's only
 * (its range, the storeys shown) are not offered to a section or an elevation.
 */
export function display2dItems(state: { plan: boolean }, open: (dialog: Display2dDialog) => void): MenuItem[] {
  return [
    { label: 'Graphics', heading: true, onSelect: () => {} },
    { label: 'Visibility / Graphics…', shortcut: 'VV', onSelect: () => open('visibility') },
    ...(state.plan ? [{ label: 'View range…', onSelect: () => open('viewRange') }] : []),
    { label: 'View settings…', onSelect: () => open('viewSettings') },
    ...(state.plan ? [{ label: 'Storeys shown…', onSelect: () => open('planStoreys') }] : []),
    { label: 'Object styles…', onSelect: () => open('objectStyles') },
  ];
}
