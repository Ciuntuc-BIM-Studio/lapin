/**
 * The tool column's own icons (docs/plan-archicad-interface.md, A6), drawn from scratch for Lapin and MIT like the rest of the
 * code: a 24-unit grid, strokes of 1.5, the weight of Lapin's other icons (`icons/index.tsx`), in `currentColor` (one colour, the accent when a tool is on), round caps and joins, kept to
 * what still reads at 16 px (no stroke closer than 3 units to another; a dashed line is drawn as separate dashes of 4 with gaps of 3, not with a dash pattern, so the gaps survive the small size). They show the element or the action as a plain symbol
 * and copy no other program's pictures. The shapes live in `column.json`; a tool without one keeps the icon its ribbon button has
 * (lucide's or Lapin's other own), so the set grows one tool at a time.
 */

import { createElement, forwardRef } from 'react';
import shapes from './column.json';
import type { Icon, IconProps } from './index';

export type ColumnIconName = keyof typeof shapes;
type Node = [string, Record<string, string | number>];

export const COLUMN_ICON_NAMES = Object.keys(shapes) as ColumnIconName[];

/** The tools that have a drawn icon, by tool id (the ids of the ribbon's tools; a split tool answers as the tool it shows). */
export const COLUMN_TOOL_ICONS: Readonly<Record<string, ColumnIconName>> = {
  'architecture.wall': 'wall', 'architecture.wallTools': 'wall', 'structure.wall': 'wall',
  'architecture.opening': 'door', 'architecture.door': 'door',
  'architecture.window': 'window',
  'architecture.slab': 'slab',
  'structure.column': 'column', 'structure.columnTools': 'column',
  'structure.beam': 'beam',
  'architecture.roof': 'roof', 'architecture.roofTools': 'roof',
  'architecture.stair': 'stair',
  'architecture.room': 'room',
  'drafting.dimension': 'dimension',
  'drafting.text': 'text',
  'cad.line': 'line', 'cad.pline': 'polyline', 'cad.rect': 'rectangle', 'cad.circle': 'circle',
  'drafting.hatchTools': 'hatch', 'drafting.hatch': 'hatch',
  'view.section': 'section', 'view.elevations': 'elevation', 'view.3d': 'view3d',
  'modify.move': 'move', 'cad.move': 'move', 'modify.copy': 'copy', 'cad.copy': 'copy',
  'modify.rotate': 'rotate', 'cad.rotate': 'rotate', 'modify.mirror': 'mirror', 'cad.mirror': 'mirror',
  'modify.trimExtend': 'trim', 'cad.trim': 'trim', 'modify.offset': 'offset', 'cad.offset': 'offset',
};

/** A tool that puts several things (the Opening tool's kinds) shows the icon of the one it puts now: `toolId:mode` (the tool's `mode()`). */
export const COLUMN_MODE_ICONS: Readonly<Record<string, ColumnIconName>> = { 'architecture.opening:window': 'window' };

const made = new Map<string, Icon>();

/** One of the column's icons as a component, by its name. */
export function columnIcon(name: ColumnIconName): Icon {
  let i = made.get(name);
  if (!i) {
    const nodes = shapes[name] as Node[];
    const C = forwardRef<SVGSVGElement, IconProps>(({ size = 24, strokeWidth = 1.5, color = 'currentColor', className, ...rest }, ref) => (
      <svg ref={ref} xmlns="http://www.w3.org/2000/svg" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke={color} strokeWidth={strokeWidth}
        strokeLinecap="round" strokeLinejoin="round" className={className ? `lapin-icon column-icon ${className}` : 'lapin-icon column-icon'} aria-hidden="true" data-column-icon={name} {...rest}>
        {nodes.map(([tag, attrs], k) => createElement(tag, { key: k, ...attrs }))}
      </svg>
    ));
    C.displayName = `ColumnIcon(${name})`;
    made.set(name, (i = C));
  }
  return i;
}

/** The icon the column draws for a tool: its own drawing when it has one, else the tool's icon (the fallback). */
export function columnToolIcon(toolId: string, fallback: Icon, mode?: string): Icon {
  const name = (mode ? COLUMN_MODE_ICONS[`${toolId}:${mode}`] : undefined) ?? COLUMN_TOOL_ICONS[toolId];
  return name ? columnIcon(name) : fallback;
}
