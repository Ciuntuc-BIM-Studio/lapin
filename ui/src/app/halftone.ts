/**
 * The project's halftone (forum topic 392, decision 1218; the engine's Halftones.cs): how light what is drawn halftone is, 0
 * (darkest) to 100 (lightest), 50 being the grey Lapin always drew. Manage → Object styles → Hidden lines sets it; the engine draws
 * the views, sheets and 3D looks with it, and the interface fades what lies outside an edit scope in 3D by it (the 18 % a scope
 * always had at 50).
 */

import type { NodeDto } from '../engine/protocol';

export const DEFAULT_HALFTONE = 50;

/** The project's halftone brightness (50 when it has none). */
export function halftoneOf(nodes: ReadonlyMap<string, NodeDto>): number {
  for (const n of nodes.values()) {
    if (n.type !== 'IfcProject') continue;
    const b = (n.props.viewDefaults as { halftone?: unknown } | undefined)?.halftone;
    return typeof b === 'number' && Number.isFinite(b) ? Math.min(100, Math.max(0, b)) : DEFAULT_HALFTONE;
  }
  return DEFAULT_HALFTONE;
}

/** How opaque a halftone element is in 3D at a brightness, as the engine's: 0.6 at 0, 0.35 at 50, 0.12 at 100. */
export function halftoneOpacity(brightness: number): number {
  const b = Math.min(100, Math.max(0, brightness));
  return Math.round((b <= 50 ? 0.6 - (0.25 * b) / 50 : 0.35 - (0.23 * (b - 50)) / 50) * 10000) / 10000;
}

/** How opaque what lies outside an edit scope is in 3D: 0.18 at the default, lighter or darker with the halftone. */
export const scopeOpacity = (brightness: number): number => Math.round(((0.18 * halftoneOpacity(brightness)) / 0.35) * 1000) / 1000;

export const DEFAULT_SKETCH_COLOR = '#e6007e';

/** The colour a sketch board's own lines draw in: the project's (Manage → Object styles), else magenta. */
export function sketchColorOf(nodes: ReadonlyMap<string, NodeDto>): string {
  for (const n of nodes.values()) {
    if (n.type !== 'IfcProject') continue;
    const c = (n.props.viewDefaults as { sketchColor?: unknown } | undefined)?.sketchColor;
    return typeof c === 'string' && /^#[0-9a-f]{6}$/i.test(c) ? c.toLowerCase() : DEFAULT_SKETCH_COLOR;
  }
  return DEFAULT_SKETCH_COLOR;
}

/** Whether a draft is one of a sketch board's own lines (as the engine's Drafts.IsSketchLine): no colour of its own, drawn, not a construction line. */
export const isSketchLine = (d: NodeDto): boolean =>
  !d.props.color && (d.props.role == null || d.props.role === 'profile') && d.props.layer !== 'CONSTRUCTION';
