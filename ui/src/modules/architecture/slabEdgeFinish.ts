/**
 * A floor's edges finished as a facade is (forum topic 390, decision 1204): a balcony's front rendered and plastered like the
 * walls, its underside plastered. The floor's Edge finish section and the right-click Finish edges… open a dialog listing its
 * edges (`architecture.slabEdgeFinishes`); the edges ticked and the soffit are painted whole in one step
 * (`architecture.finishSlabEdges`) with a finish from the painter's palette: a wall type's exterior or interior finish, a
 * surface finish, a room finish's walls or ceiling, or one from the library. Parts of an edge stay the finish painter's.
 * What is here is pure (tested); SlabEdgeFinishDialog.tsx draws it.
 */

import { PaintRoller } from 'lucide-react';
import type { ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import type { PaletteEntry } from './finishPainter';

/** An edge (or the soffit) as the engine lists it. */
export interface FaceFinish { role: string; label: string; finish?: string; thickness?: number; zones: number }
/** A curved edge is one row (forum topic 370): `curved`, its chords' faces in `roles` (`role` the first); finishing it finishes them all. */
export interface EdgeRow extends FaceFinish { length: number; facing: [number, number]; from: [number, number]; to: [number, number]; curved?: boolean; roles?: string[] }
export interface SlabEdges { id: string; edges: EdgeRow[]; soffit?: FaceFinish }

export const EDGE_DIALOG = 'slabEdgeFinish';

/** Which way an edge faces, one of eight (x east, y north): its words in the dialog. */
export function facingWord([x, y]: [number, number]): string {
  const names = ['Faces east', 'Faces north-east', 'Faces north', 'Faces north-west', 'Faces west', 'Faces south-west', 'Faces south', 'Faces south-east'];
  const a = Math.atan2(y, x);
  return names[((Math.round(a / (Math.PI / 4)) % 8) + 8) % 8];
}

/** A palette entry as the command takes it: a type (with its part), or a library finish by its name. */
export function finishOf(e: PaletteEntry): Record<string, unknown> {
  if (e.library) return { library: e.name };
  return { finishType: e.typeId, ...(e.part ? { part: e.part } : {}) };
}

/** What the edges can take: wall types' finishes first, then the surface finishes, the room finishes' walls, the library. */
export function edgeChoices(palette: readonly PaletteEntry[]): PaletteEntry[] {
  const rank = (e: PaletteEntry) => (e.kind === 'wall' ? 0 : e.kind === 'surface' && !e.library ? 1 : e.kind === 'room' ? 2 : 3);
  return palette.filter((e) => !(e.kind === 'room' && e.part === 'floor')).slice().sort((a, b) => rank(a) - rank(b));
}

/** What the soffit can take: the ceilings' (a room finish's ceiling, the surface finishes for ceilings), then the rest. */
export function soffitChoices(palette: readonly PaletteEntry[]): PaletteEntry[] {
  const rank = (e: PaletteEntry) => (e.use === 'ceilings' ? 0 : e.kind === 'wall' ? 2 : e.use === 'floors' ? 3 : 1);
  return palette.filter((e) => !(e.kind === 'room' && e.part === 'floor')).slice().sort((a, b) => rank(a) - rank(b));
}

/** The finish chosen first for the edges: a wall type's exterior (as the facade), else the first. */
export const firstEdgeChoice = (choices: readonly PaletteEntry[]): PaletteEntry | null =>
  choices.find((e) => e.kind === 'wall' && e.part === 'exterior') ?? choices[0] ?? null;

/** The finish chosen first for the soffit: a ceiling's, else lime plaster, else the first. */
export const firstSoffitChoice = (choices: readonly PaletteEntry[]): PaletteEntry | null =>
  choices.find((e) => e.use === 'ceilings') ?? choices.find((e) => /plaster/i.test(e.name)) ?? choices[0] ?? null;

/** The command's arguments: the edges ticked painted with `edge`, the soffit with `soffit` when given; or both cleared. */
export function finishEdgesArgs(id: string, edges: readonly string[], edge: PaletteEntry | null, soffit: PaletteEntry | null | false, clear = false): Record<string, unknown> | null {
  if (!edges.length && !soffit) return null;
  if (clear) return { id, edges: [...edges], clear: true, ...(soffit ? { soffit: true } : {}) };
  if (!edge && edges.length) return null;
  return { id, edges: [...edges], ...(edge ? finishOf(edge) : {}), ...(soffit ? { soffit: finishOf(soffit) } : {}) };
}

/** The edges ticked when the dialog opens: the one the right-click was on (any chord of a curved one: its row; Soffit: none), else every edge. */
export function initialEdges(edges: readonly EdgeRow[], picked: string | null): string[] {
  if (picked === 'Soffit') return [];
  const row = picked ? edges.find((e) => e.role === picked || e.roles?.includes(picked)) : undefined;
  if (row) return [row.role];
  return edges.map((e) => e.role);
}

/** The floor selected alone, if it is one. */
export function selectedSlab(): string | null {
  const { selected } = useUi.getState();
  if (selected.length !== 1) return null;
  const n = useSession.getState().nodes.get(selected[0]);
  return n?.type === 'IfcSlab' && n.editable !== false ? n.id : null;
}

/** Finish edges…: the dialog for the floor selected. */
export const finishEdges: ToolDef = {
  id: 'architecture.finishEdges', label: 'Finish edges…', icon: PaintRoller,
  run: () => {
    if (!selectedSlab()) { notify('Select a floor first: its edges are finished from it.'); return; }
    useUi.setState({ dialog: EDGE_DIALOG });
  },
};
