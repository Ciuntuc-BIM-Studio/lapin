/**
 * Direct modelling's new solids (docs/plan-direct-3d-modelling.md, in-app idea #297): what Ctrl + Push/Pull and DME
 * (Direct Modeling Extrude, BricsCAD's) ask the engine for, and the phase a new solid is created in, chosen in the
 * distance's chip (decision 3220). The tools themselves are in index.tsx.
 */

/** A phase as phases.settings lists it. */
export interface PhaseRow { id: string; name: string }

/** The chip's phase choice: none (the project's default, as any element drawn), then each phase of the project. */
export function phaseChoices(phases: readonly PhaseRow[] | null | undefined): { value: string; label: string }[] {
  return [{ value: '', label: 'No phase' }, ...(phases ?? []).map((p) => ({ value: p.id, label: p.name }))];
}

/** The phase last chosen, kept while the app runs, when the project still has it; else none. */
let lastPhase = '';
export function rememberedPhase(phases: readonly PhaseRow[] | null | undefined): string {
  return phases?.some((p) => p.id === lastPhase) ? lastPhase : '';
}
export function rememberPhase(phase: string | undefined): void { lastPhase = phase ?? ''; }

/** studio.extrudeNew's arguments for a face picked (the region of it round the pick, where sketched lines split it). */
export function extrudeFaceArgs(pick: { id: string; point: number[]; normal: number[] }, distance: number, phase?: string): Record<string, unknown> {
  return { id: pick.id, point: pick.point, normal: pick.normal, distance, ...(phase ? { phase } : {}) };
}
/** A closed region of 2D outlines, as studio.regionAt answers it. */
export interface RegionDto { outline: number[][]; holes: number[][][]; normal: number[]; viewId: string; storeyId?: string | null; area: number }

/** studio.extrudeNew's arguments for a closed region of 2D outlines. */
export function extrudeRegionArgs(r: RegionDto, distance: number, phase?: string): Record<string, unknown> {
  return { outline: r.outline, holes: r.holes, normal: r.normal, distance, ...(r.storeyId ? { storeyId: r.storeyId } : {}), ...(phase ? { phase } : {}) };
}
