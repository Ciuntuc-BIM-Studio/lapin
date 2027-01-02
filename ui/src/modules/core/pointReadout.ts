/**
 * Measure's Point mode (forum topic 664, decision 5261): a click on a corner, an edge point or a midpoint in the 3D view
 * writes that point's coordinates beside it: X and Y in the system the status line uses (Preferences → Coordinates), Z from
 * ±0.00, Z from the storey it stands on, and the altitude when the project is tied to the sea. The numbers are copied for
 * pasting (X Y Z in the project's unit). This file is the arithmetic and the words; measure.ts holds the tool.
 */

import { formatLength, formatLevel, levelUnit, unit, unitLabel, type Unit } from '../../engine/unitsStore';
import { basePoint, toFrame, toMap, ucsOf, type LocationDto } from '../../app/location';
import type { CoordSystem } from '../../app/prefs';

export interface ProbePoint { x: number; y: number; z: number }
/** The datum as `elevationReadout` has it: the model height of ±0.00, and the altitude of model height 0. */
export interface ProbeDatum { zero: number; altitude: number }
export interface ProbeStorey { name: string; elevation: number }

/** One written line: its label (translated where it is drawn) and its value. */
export interface ProbeLine { label: string; value: string }
export interface Readout { lines: ProbeLine[]; /** The Z alone, for the copy when only Z is shown. */ copyZ: string; /** What a copy puts on the clipboard: X Y Z, tab-separated, in the project's unit. */ copy: string; system: CoordSystem }

/** The storey a height stands on: the highest one at or under it (a hand's width spare), else the lowest. */
export function storeyUnder(z: number, storeys: readonly ProbeStorey[]): ProbeStorey | null {
  let best: ProbeStorey | null = null, lowest: ProbeStorey | null = null;
  for (const s of storeys) {
    if (!lowest || s.elevation < lowest.elevation) lowest = s;
    if (s.elevation <= z + 0.005 && (!best || s.elevation > best.elevation)) best = s;
  }
  return best ?? lowest;
}

const signed = (m: number, u: Unit): string => {
  const text = formatLength(Math.abs(m), u);
  return `${m < -0.0005 ? '−' : m > 0.0005 ? '+' : ''}${text}`;
};

/** The point as it is written: its labelled lines and the text to copy. `u` is the project's unit. */
export function pointReadout(p: ProbePoint, loc: LocationDto, system: CoordSystem, datum: ProbeDatum, storeys: readonly ProbeStorey[], u: Unit = unit()): Readout {
  const lines: ProbeLine[] = [];
  const b = basePoint(loc), ucs = ucsOf(loc);
  const rel = p.z - datum.zero;
  let copyX: string, copyY: string;
  if (system === 'survey') {
    const m = toMap(loc, p);
    lines.push({ label: 'E', value: m.e.toFixed(3) }, { label: 'N', value: m.n.toFixed(3) });
    copyX = m.e.toFixed(3); copyY = m.n.toFixed(3);
  } else {
    const q = system === 'project' ? { x: p.x - b.x, y: p.y - b.y } : system === 'ucs' && ucs ? toFrame(ucs, p) : p;
    copyX = formatLength(q.x, u); copyY = formatLength(q.y, u);
    lines.push({ label: 'X', value: `${copyX} ${unitLabel(u)}`.trim() }, { label: 'Y', value: `${copyY} ${unitLabel(u)}`.trim() });
  }
  // Levels are written as the status line writes them (+2.75, ±0.00), in the level unit; the storey's offset in the project's unit.
  lines.push({ label: 'Z (from ±0.00)', value: formatLevel(rel, levelUnit(), true) });
  const on = storeyUnder(p.z, storeys);
  if (on) lines.push({ label: 'On storey', value: `${on.name}: ${signed(p.z - on.elevation, u)} ${unitLabel(u)}`.trim() });
  if (Math.abs(datum.altitude) > 1e-9) lines.push({ label: 'Altitude', value: `${formatLevel(p.z + datum.altitude, levelUnit())}` });
  return { lines, copy: [copyX, copyY, formatLength(rel, u)].join('\t'), copyZ: formatLength(rel, u), system };
}

/** The lines that are heights: Z from ±0.00, the storey's offset, the altitude. */
const Z_LABELS: ReadonlySet<string> = new Set(['Z (from ±0.00)', 'On storey', 'Altitude']);
export const isZLine = (label: string): boolean => Z_LABELS.has(label);

export interface ShownLine extends ProbeLine { /** Z from ±0.00 is bold when X and Y are shown beside it, so the height stands out (forum topic 664). */ bold: boolean }
/**
 * What is drawn beside a point, hovered or clicked: all the lines (Z from ±0.00 bold), or with `zOnly` just the heights
 * (Z from ±0.00 first) and a copy of Z alone.
 */
export function shownReadout(ro: Readout, zOnly: boolean): { lines: ShownLine[]; copy: string } {
  const lines = (zOnly ? ro.lines.filter((l) => isZLine(l.label)) : ro.lines).map((l) => ({ ...l, bold: l.label === 'Z (from ±0.00)' }));
  return { lines, copy: zOnly ? ro.copyZ : ro.copy };
}
