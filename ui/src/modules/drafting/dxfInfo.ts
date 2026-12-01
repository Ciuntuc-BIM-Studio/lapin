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
