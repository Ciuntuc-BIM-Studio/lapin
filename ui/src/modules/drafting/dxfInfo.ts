/**
 * What a DXF holds, asked of the engine before the import dialog shows its
 * choices. Its answer or why it has none, never neither (forum topic 217: a
 * file the engine refused, or one it read for longer than the usual wait, left
 * the dialog on "Reading the file…" for good, the error dropped). A big drawing
 * may take minutes: it is waited for as long as an import is.
 */

import { LONG_TIMEOUT_MS } from '../../engine/client';
import { engine } from '../../engine/session';

/** The file as the dialog has it: by path (the desktop) or its bytes in base64 (the browser). */
export interface DxfSource { name: string; path?: string; data?: string }

/** The engine's answer, or the sentence the dialog shows instead. */
export type DxfInfoOutcome<T> = { info: T } | { problem: string; detail?: string };

export const NO_ANSWER = 'Lapin could not read this DXF file.';

/** How many surface entities the summary counted (its `counts`): 3D faces, and meshes (polyface, polygon, MESH). */
export function surfaceCounts(counts: Record<string, number>): { faces3d: number; meshes: number } {
  return { faces3d: counts.faces3d ?? 0, meshes: counts.meshes ?? 0 };
}

/** Where the 3D surfaces go (decision 960): references in the model, or each layer's a terrain. */
export type SurfacesTo = 'proxy' | 'terrain';

/** What the import asks for: a terrain only when the edition has terrains (civil) and the DXF is not linked (a terrain is the project's own). */
export function surfacesTo(chosen: SurfacesTo, link: boolean, civil: boolean): SurfacesTo {
  return chosen === 'terrain' && civil && !link ? 'terrain' : 'proxy';
}

/** A terrain the import made: its id, its layer, its points, the triangles offered and those kept as its TIN. */
export interface DxfTerrain { id: string; name: string; layer: string; points: number; triangles: number; kept: number }

/** The import's summary of the terrains made, or '' when none: how many, and how much of the file's triangulation they kept. */
export function terrainSummary(terrains: DxfTerrain[] | undefined): string {
  if (!terrains?.length) return '';
  const kept = terrains.reduce((n, t) => n + t.kept, 0);
  const offered = terrains.reduce((n, t) => n + t.triangles, 0);
  return `${terrains.length} ${terrains.length === 1 ? 'terrain' : 'terrains'} from 3D surfaces (${kept} of ${offered} triangles kept as the TIN)`;
}

export async function readDxfInfo<T>(file: DxfSource, viewId: string): Promise<DxfInfoOutcome<T>> {
  try {
    const info = await engine.call<T | null>('doc.query', { name: 'drafting.dxfInfo', args: { ...file, viewId } }, { timeoutMs: LONG_TIMEOUT_MS });
    return info ? { info } : { problem: NO_ANSWER };
  } catch (e) {
    // The engine's own sentence, shown under the general one (each translated on its own).
    const detail = e instanceof Error ? e.message : String(e);
    return detail ? { problem: NO_ANSWER, detail } : { problem: NO_ANSWER };
  }
}

/** The units the summary gives (decision 998, stage 3): what the import takes, whether it guessed, and what $INSUNITS says (null: unitless). */
export interface DxfUnitsInfo { factor: number; name: string; guessed: boolean; insunits?: number; declared?: string | null }

/**
 * What the Units list's first choice says: what the file's $INSUNITS says, or that it says nothing (unitless), and the unit the
 * import takes when it guessed from the drawing's size. A phrase with `{n}` to translate, and what fills it.
 */
export function unitsReading(u: DxfUnitsInfo): { phrase: string; args: string[] } {
  const declared = u.declared === undefined ? (u.guessed ? null : u.name) : u.declared;
  if (declared == null) return { phrase: 'unitless ($INSUNITS 0): guessed {0}', args: [u.name] };
  if (u.guessed && declared !== u.name) return { phrase: 'the file says {0}, its size reads as {1}', args: [declared, u.name] };
  return { phrase: 'the file says {0}', args: [declared] };
}

/** Metres per drawing unit for a choice of the Units list ('auto': what the summary takes). */
export function unitFactor(choice: string, u: { factor: number }): number {
  return ({ mm: 0.001, cm: 0.01, m: 1, in: 0.0254, ft: 0.3048 } as Record<string, number>)[choice] ?? u.factor;
}

/** The drawing's size in metres in the units chosen, so a wrong unit shows before importing ("12.4 × 8.1 m"); null without extents. */
export function sizeInMetres(extents: { min: number[]; max: number[] } | null, factor: number, round: (n: number) => string): string | null {
  if (!extents) return null;
  return `${round((extents.max[0] - extents.min[0]) * factor)} × ${round((extents.max[1] - extents.min[1]) * factor)} m`;
}

/**
 * What the engine recognised of a DXF Lapin wrote (forum topic 361, decision 1523): its profile and layer map (from its comment, or
 * the map whose layers it holds), the conversions its layers imply, the project's elements it holds by GlobalId (nothing in the
 * model is changed by them), how many are another project's, and its blocks matched to the project's types.
 */
export interface LapinDxfInfo {
  byLapin: boolean; profile: string | null; profileId: string | null; map: string | null; mapId: string | null;
  proposals: { layer: string; converter: string; category: string }[];
  elements: { id: string; name: string; class: string; entities: number }[];
  otherElements: number;
  types: { block: string; typeId: string; type: string; inserts: number }[];
}

/** The proposals as Convert layers… remembers them: each layer's converter, its options kept when it already had that converter. */
export function proposedLayers(l: LapinDxfInfo, recall: (layer: string) => { converter: string | null; options: Record<string, unknown> } | null): { layer: string; converter: string | null; options: Record<string, unknown> }[] {
  return l.proposals.map((p) => {
    const had = recall(p.layer);
    return { layer: p.layer, converter: p.converter, options: had?.converter === p.converter ? had.options : {} };
  });
}
