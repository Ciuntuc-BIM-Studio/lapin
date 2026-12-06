/**
 * Escalators and moving walkways (GitHub issue #4, docs/plan-escalators.md): the catalogue's styles (the engine's
 * `transport.escalatorStyles`), what the tool puts down, its outline as the cursor moves, its grips and its profile drawn
 * as SVG. The same IfcTransportElement as the elevators, told apart by its predefined type (ESCALATOR, MOVINGWALKWAY).
 */

import { create } from 'zustand';
import type { NodeDto } from '../../engine/protocol';
import type { Grip, Vec2 } from '../../platform/module';
import type { ElevatorStyle } from './elevator';

export type EscalatorStyle = ElevatorStyle;

/** Whether a transport element is an escalator or a moving walkway (else an elevator). */
export function isConveyor(node: NodeDto): boolean {
  const p = node.props.predefinedType;
  return p === 'ESCALATOR' || p === 'MOVINGWALKWAY' || node.props.conveyor === 'escalator' || node.props.conveyor === 'walkway';
}

/** What the tool puts down: a style of the catalogue. */
export const useEscalatorPrefs = create<{ style: string }>(() => ({ style: 'escalator-1000' }));

/** The engine's sizes (Escalators.cs, indicative): a landing plate, a flat step, the curve into the incline; the width beside the steps. */
const PLATE = 1.0, STEP = 0.4, CURVE = 0.6, SIDES = 0.6;

/** Its overall length and width in plan: a horizontal walkway as long as drawn, else its two ends and the incline up to `rise`. */
export function escalatorSize(values: Record<string, unknown>, rise: number, drawn: number): { length: number; width: number } {
  const walkway = values.conveyor === 'walkway';
  const width = Number((walkway ? values.palletWidth : values.stepWidth) ?? 1) + SIDES;
  const incl = Number(values.inclination ?? (walkway ? 0 : 30));
  if (walkway && incl < 0.5) return { length: Math.max(2, drawn), width };
  const ends = PLATE + Number(values.flatSteps ?? 2) * STEP + CURVE;
  const span = rise > 0 ? rise / Math.tan((incl * Math.PI) / 180) : 0;
  return { length: 2 * ends + span, width };
}

/** The style in a few words: its width, inclination and speed. */
export function escalatorAbout(values: Record<string, unknown>): string {
  const walkway = values.conveyor === 'walkway';
  const w = Math.round(Number((walkway ? values.palletWidth : values.stepWidth) ?? 1) * 1000);
  return `${w} mm · ${Number(values.inclination ?? 0)}° · ${Number(values.speed ?? 0.5)} m/s`;
}

/** Its outline from its lower end `a` the way of `b`: a rectangle of its length and width. */
export function escalatorOutline(a: Vec2, b: Vec2, length: number, width: number): Vec2[] {
  const d = Math.hypot(b.x - a.x, b.y - a.y);
  const [ux, uy] = d > 1e-9 ? [(b.x - a.x) / d, (b.y - a.y) / d] : [1, 0];
  const [nx, ny] = [-uy, ux];
  const h = width / 2;
  return [
    { x: a.x - nx * h, y: a.y - ny * h }, { x: a.x + ux * length - nx * h, y: a.y + uy * length - ny * h },
    { x: a.x + ux * length + nx * h, y: a.y + uy * length + ny * h }, { x: a.x + nx * h, y: a.y + ny * h },
  ];
}

/** Its grips: its lower end to move it, a handle beyond it along its length to turn it. */
export function escalatorGrips(node: NodeDto, reach = 2): Grip[] {
  const p = node.props.at;
  if (!Array.isArray(p) || p.length < 2) return [];
  const at: Vec2 = { x: Number(p[0]), y: Number(p[1]) };
  const rotation = Number(node.props.rotation ?? 0);
  const rad = (rotation * Math.PI) / 180;
  const handle = { x: at.x + Math.cos(rad) * reach, y: at.y + Math.sin(rad) * reach };
  return [
    { key: 'at', kind: 'move', at, title: 'Move', step: (to) => ({ command: 'element.transform', args: { ids: [node.id], op: 'move', by: [to.x - at.x, to.y - at.y] } }) },
    {
      key: 'rotate', kind: 'rotate', at: handle, title: 'Turn',
      step: (to) => {
        const facing = (Math.atan2(to.y - at.y, to.x - at.x) * 180) / Math.PI;
        const angle = Math.round((((facing - rotation) % 360) + 540) % 360 - 180);
        return angle ? { command: 'element.transform', args: { ids: [node.id], op: 'rotate', center: [at.x, at.y], angle } } : null;
      },
    },
  ];
}

/** Its profile along its length, as the engine draws it (x along, z up, metres). */
export interface EscalatorPreview {
  problem?: string | null;
  summary?: [string, string][];
  checks?: string[];
  indicative?: boolean;
  profile?: { length: number; rise: number; pit: number; handrail: number; steps: number[]; truss: number[]; balustrade: number[] };
}

/** A flat list of x, z as an SVG path, z up. */
export function profilePath(points: number[], closed: boolean): string {
  const pts: string[] = [];
  for (let k = 0; k + 1 < points.length; k += 2) pts.push(`${k ? 'L' : 'M'}${points[k].toFixed(3)} ${(-points[k + 1]).toFixed(3)}`);
  return pts.join(' ') + (closed && pts.length ? ' Z' : '');
}
