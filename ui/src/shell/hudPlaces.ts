/**
 * The viewport's named places (docs/plan-ui-consistency.md, U4; forum topics 661 and 551): every control that floats over a view
 * stands in one of the edge docks of shell/OverlayDock.tsx (`<Docked at order>`), never over the middle, and the places are listed
 * here by what stands in them. `hudPlaces.test.ts` reads the source: a control that claims a (dock, order) not listed here fails,
 * and so does one that shares a place with another control unless the place says why (the tools of one mode at a time).
 * A control declares its place by `at` and `order`; this table is where the places are named and the sharing is explained.
 */

import type { DockSlot } from './OverlayDock';

export interface HudPlace {
  /** What stands there, in the words of the guide. */
  name: string;
  /** Several controls claim the place: why they never show at once (modes of the view, one tool at a time). */
  shared?: string;
}

const TOOL = 'the prompt of the one tool or edit mode that is on, which never runs with another';

/** `${dock}:${order}` → the place. Top: tl state card and Display, tf a floating bar, tb the view's toolbar (Zoom and Fit at its end), tc banners, tr orientation; bottom: bl, bc, br, above the command line. */
export const HUD_PLACES: Record<string, HudPlace> = {
  'tf:1': { name: 'The Parts editor bar' },
  'tl:1': { name: 'The state card: mode, level, view, snap' },
  'tl:2': { name: 'Display: in 3D visual style, X-ray, fog, white model, quality; in a plan, section or elevation what the view draws', shared: 'the 3D view and a 2D view are never in front together' },
  'tb:1': { name: 'The view\'s toolbar: underlay, scale, graphics', shared: 'a plan, a drawing and a sheet are never in front together' },
  'tb:2': { name: 'Zoom and Fit, top right beside the percentage' },
  'tc:0': { name: 'The hint under the toolbar' },
  'tc:1': { name: 'The edit scope\'s bar' },
  'tc:2': { name: 'The impact review bar' },
  'tc:3': { name: 'The tool\'s options bar (the bottom centre in a medium view)' },
  'tc:4': { name: 'The drill-down crumbs' },
  'tc:5': { name: 'The live box, the sketch bar, the SubD bar', shared: TOOL },
  'tc:8': { name: 'The part sketch bar' },
  'tc:9': { name: 'First steps' },
  'tr:1': { name: 'The cube' },
  'tr:2': { name: 'The key plan' },
  'bl:0': { name: 'The live box in a medium view' },
  'bl:1': { name: 'The performance card and the daylight card', shared: 'the daylight study replaces the performance card while it is on' },
  'bl:2': { name: 'Adjust the last operation' },
  'bl:3': { name: 'Missions' },
  'bl:4': { name: 'The cards of an analysis, a reference model, a simulation or a scan', shared: 'one mode of the 3D view at a time' },
  'bl:5': { name: 'The finish painter and Selection to task', shared: 'both are one tool\'s panel, never together' },
  'bl:6': { name: 'The sub-element pick bar (Select filter), a compact strip at the left edge' },
  'bl:10': { name: 'The notices of the window' },
  'bc:1': { name: 'The tool\'s hint' },
  'bc:2': { name: 'The 3D view\'s message' },
  'bc:3': { name: 'The prompt of a placing or sketching tool', shared: TOOL },
  'bc:4': { name: 'The sub-element edit prompts', shared: TOOL },
  'bc:5': { name: 'The build replay bar' },
  'bc:6': { name: 'The sharing bar' },
  'br:2': { name: 'The selection toolbar' },
  'br:3': { name: 'The 3D view\'s controls (the squeezable ones)' },
  'br:4': { name: 'The 3D view\'s speed and walk controls' },
};

/** Docks stand at the view's edges only: nothing is put over the middle. */
export const HUD_DOCKS: readonly DockSlot[] = ['tf', 'tl', 'tb', 'tc', 'tr', 'bl', 'bc', 'br'];

export const placeKey = (at: string, order: number): string => `${at}:${order}`;
