/**
 * A drawing tool's geometry methods (forum topic 352, decision 1021): a wall's Line or Arc (3-point, centre, tangent, two
 * tangents and a point), a floor's Polygon, Rectangle, Circle or Inside walls, a polyline's Line or Arc. The tool's command-line
 * bar and the floating methods palette (shell/MethodPalette.tsx) both read and set them through this, so there is one list and
 * one state: the palette is another face of the bar, never a second set of rules.
 */

import type { ComponentType } from 'react';
import type { Icon } from '../icons';

/** One method: its id (the mode the tool keeps), its name, what it asks for, its icon and, when it has one, its key. */
export interface DrawMethod {
  id: string;
  label: string;
  hint: string;
  icon: Icon;
  key?: string;
}

/** The methods offered now and the ones on (a chosen shape, and a switch such as Arcs). */
export interface MethodState {
  items: readonly DrawMethod[];
  on: readonly string[];
}

export interface DrawMethods {
  /** The methods now, as a React hook: whoever shows them draws again when they change. */
  use: () => MethodState;
  /** The same, outside React. */
  get: () => MethodState;
  /** A method chosen, as its button in the bar does. */
  choose: (id: string) => void;
}

/** The methods behind a shared bar component (the outline tools' shape bar), so tools giving that bar need not say them again. */
const ofBar = new WeakMap<ComponentType, DrawMethods>();

/** Says which methods a bar component shows. */
export function barMethods(bar: ComponentType, methods: DrawMethods): void {
  ofBar.set(bar, methods);
}

/** A tool's or a command's methods: its own, else its bar's; null when it has none (the palette then shows nothing). */
export function methodsOf(def: { methods?: DrawMethods; options?: ComponentType } | null | undefined): DrawMethods | null {
  if (!def) return null;
  return def.methods ?? (def.options ? ofBar.get(def.options) ?? null : null);
}

/** A method's tooltip: its name, what it asks for and its key, each translated by `tr`. */
export function methodTitle(m: DrawMethod, tr: (s: string) => string = (s) => s): string {
  return `${tr(m.label)}: ${tr(m.hint)}${m.key ? ` (${m.key})` : ''}`;
}
