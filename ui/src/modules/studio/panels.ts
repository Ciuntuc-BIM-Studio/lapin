/**
 * Panels from a part's driving body (decisions 3180–3184, docs/plan-studio-furniture-panels.md; forum topics 491, 493): the rules the
 * panel tools and the panel's form follow, kept apart from the interface so they are tested. The engine makes the panel
 * (`studio.addPartPanel`), finds the face a click's ray meets (`studio.drivingFaceAt`) and changes a panel (`studio.updatePartBody`).
 */

import type { Vec3 } from '../../viewport/camera';

/** How a panel tool picks its face and what it sets: Panel from face its thickness; vertical, horizontal, frontal their shift. */
export type PanelTool = 'face' | 'vertical' | 'horizontal' | 'frontal';

/** A driving body's face as the engine names it, in the world for a placed part. */
export interface DrivingFace { body: string; key: string; label: string; normal: number[]; local: number[]; outline: number[][]; centre: number[] }

/** Which faces each tool takes: the axis of the part they are square to (none: any). */
export const PANEL_FACING: Record<PanelTool, 'x' | 'y' | 'z' | undefined> = { face: undefined, vertical: 'x', horizontal: 'z', frontal: 'y' };

export const PANEL_TOOLS: { tool: PanelTool; id: string; label: string; hint: string }[] = [
  { tool: 'face', id: 'studio.panelFromFace', label: 'Panel from face', hint: 'Click a face of the driving body, then drag or type the thickness' },
  { tool: 'vertical', id: 'studio.panelVertical', label: 'Vertical panel', hint: 'Click the left or right face of the driving body, then drag or type how far in the panel stands' },
  { tool: 'horizontal', id: 'studio.panelHorizontal', label: 'Horizontal panel', hint: 'Click the bottom or top face of the driving body, then drag or type how far in the panel stands' },
  { tool: 'frontal', id: 'studio.panelFrontal', label: 'Frontal panel', hint: 'Click the front or back face of the driving body, then drag or type how far in the panel stands' },
];

/** The default thickness of a panel (m), as the engine has it. */
export const PANEL_THICKNESS = 0.018;

export const PANEL_ALIGNS: { value: string; label: string }[] = [
  { value: 'inside', label: 'Inside the face' }, { value: 'centre', label: 'Centred on the face' }, { value: 'outside', label: 'Outside the face' },
];

export const PANEL_SIDES = ['left', 'right', 'front', 'back', 'bottom', 'top'] as const;
export type PanelSide = (typeof PANEL_SIDES)[number];
export const SIDE_LABEL: Record<PanelSide, string> = { left: 'Left', right: 'Right', front: 'Front', back: 'Back', bottom: 'Bottom', top: 'Top' };

const v3 = (a: number[]): Vec3 => ({ x: a[0], y: a[1], z: a[2] });

/** Into the body: the face's normal turned round. */
export const inward = (f: DrivingFace): Vec3 => ({ x: -f.normal[0], y: -f.normal[1], z: -f.normal[2] });

/** The face's outline as the drag previews it. */
export const outlineOf = (f: DrivingFace): Vec3[] => f.outline.map(v3);

/**
 * The arguments of `studio.addPartPanel` from a drag: Panel from face takes the distance as its thickness (into the body when
 * positive, outside the face when negative; `centre` centres it on the face whatever the sign); the other tools take it as the
 * shift in from the face, the thickness left to the engine (the part's T, else 18 mm).
 */
export function panelArgs(tool: PanelTool, partId: string, face: DrivingFace, distance: number, option?: string): Record<string, unknown> {
  const base = { partId, face: face.key, from: face.body };
  if (tool === 'face') {
    const thickness = Math.abs(distance);
    const align = option === 'centre' ? 'centre' : distance < 0 ? 'outside' : 'inside';
    return { ...base, thickness, align };
  }
  return { ...base, shift: distance, align: 'inside' };
}

/** What is wrong with a face for a tool, or null. */
export function faceProblem(tool: PanelTool, face: DrivingFace | null): string | null {
  if (!face) {
    return tool === 'vertical' ? 'Click the left or right face of the driving body.'
      : tool === 'horizontal' ? 'Click the bottom or top face of the driving body.'
        : tool === 'frontal' ? 'Click the front or back face of the driving body.' : 'Click a face of the driving body (its blue outline).';
  }
  return null;
}

/** A panel as the browser lists it (`body` on its step). */
export interface PanelInfo {
  name?: string; face?: string; from?: string; thickness?: number | string; align?: string; shift?: number | string;
  limits?: string[]; insets?: Partial<Record<PanelSide, number | string>>; material?: string; when?: number | string;
  /** The panels it meets in a mitre (decision 3187) and the edge that leads its grain (decision 3188). */
  mitres?: string[]; grainEdge?: string;
}

/** The panel's form: every number as typed (a value or `=formula`). */
export interface PanelForm { name: string; thickness: string; align: string; shift: string; limits: string[]; insets: Record<PanelSide, string>; material: string; active: boolean; when: string; grainEdge: string }

const cell = (v: number | string | undefined, length: (m: number) => string): string =>
  v == null ? '' : typeof v === 'number' ? length(v) : `=${v}`;

export function panelForm(b: PanelInfo, length: (m: number) => string): PanelForm {
  const insets = Object.fromEntries(PANEL_SIDES.map((s) => [s, cell(b.insets?.[s], length)])) as Record<PanelSide, string>;
  const when = b.when == null ? '' : String(b.when);
  return {
    name: b.name ?? '', thickness: cell(b.thickness ?? PANEL_THICKNESS, length), align: b.align ?? 'inside', shift: cell(b.shift, length),
    limits: [...(b.limits ?? [])], insets, material: b.material ?? '', active: when !== '0', when: when === '0' || when === '1' ? '' : when,
    grainEdge: b.grainEdge ?? '',
  };
}

/** A typed value for the engine: `=formula` as its text, a length as metres, empty as null; undefined when it does not read. */
export function cellValue(text: string, parse: (t: string) => number | null): number | string | null | undefined {
  const t = text.trim();
  if (!t) return null;
  if (t.startsWith('=')) return t.slice(1).trim() || null;
  const v = parse(t);
  return v == null || !Number.isFinite(v) ? undefined : v;
}

/**
 * `studio.updatePartBody`'s arguments for what changed in the form, or a problem, or null when nothing did. Active off is the
 * body's condition 0 (left out of the part, its lists and IFC); on, its formula (or none).
 */
export function panelUpdate(partId: string, name: string, was: PanelForm, now: PanelForm, parse: (t: string) => number | null):
  { args: Record<string, unknown> } | { problem: string } | null {
  const args: Record<string, unknown> = { partId, name };
  for (const key of ['thickness', 'shift'] as const) {
    if (was[key] === now[key]) continue;
    const v = cellValue(now[key], parse);
    if (v === undefined) return { problem: key === 'thickness' ? 'The thickness is a length or =formula.' : 'The shift is a length or =formula.' };
    if (key === 'thickness' && (v === null || (typeof v === 'number' && v <= 0))) return { problem: 'A panel is thicker than nothing.' };
    args[key] = v;
  }
  if (was.align !== now.align) args.align = now.align;
  if (was.limits.join('\n') !== now.limits.join('\n')) args.limits = now.limits.length ? now.limits : null;
  if (PANEL_SIDES.some((s) => was.insets[s] !== now.insets[s])) {
    const insets: Record<string, number | string> = {};
    for (const s of PANEL_SIDES) {
      const v = cellValue(now.insets[s], parse);
      if (v === undefined) return { problem: 'An inset is a length or =formula.' };
      if (v !== null && v !== 0) insets[s] = v;
    }
    args.insets = Object.keys(insets).length ? insets : null;
  }
  if (was.material !== now.material) args.material = now.material.trim() || null;
  // The edge that leads its grain (decision 3188): a grain set as a word or a direction gives way to it.
  if (was.grainEdge !== now.grainEdge) { args.grainEdge = now.grainEdge || null; if (now.grainEdge) args.grain = null; }
  if (was.active !== now.active || was.when !== now.when) args.when = !now.active ? 0 : now.when.trim() || null;
  if (now.name.trim() && now.name.trim() !== name) args.newName = now.name.trim();
  return Object.keys(args).length > 2 ? { args } : null;
}

/** The panels a panel may stop at: the part's other panels. */
export const otherPanels = (bodies: { name?: string; op?: string }[], own: string): string[] =>
  bodies.filter((b) => b.op === 'panel' && b.name && b.name !== own).map((b) => b.name!);

/** `studio.partPanelJoint` for a mitre ticked or unticked in a panel's form (decision 3187): kept on both panels in one step. */
export const mitreRequest = (partId: string, own: string, other: string, on: boolean) => ({ partId, a: own, b: other, kind: on ? 'mitre' : 'none' });

/** `updatePartBody` for a grain edge picked with Panel grain in 3D (decision 3188): the panel under the cursor, the side of its edge. */
export const grainEdgeRequest = (partId: string, hit: { body: string; side: string }) => ({ partId, name: hit.body, grainEdge: hit.side, grain: null });
