/**
 * The scan's assistant tools (assistant.ts) wired to this window: the engine's queries (their errors kept, for the model to
 * read), the session's model, the selection's and the section box's boxes as zones, the ghosts, Stop. The desktop's only:
 * index.tsx leaves it out of the web build, as the assistant is.
 */

import { engine, useSession } from '../../engine/session';
import { selectionBounds, toWorld, useSectionBox } from '../../viewport/sectionBox';
import type { AssistantToolSet } from '../../assistant/contract';
import { refreshPreviews, stopDetect } from './detect';
import { hasCloud, selectedElements } from './scan';
import { scanToolSet, type ScanEnv } from './assistant';
import { liveVisionDeps } from './visionEnv';

/** The section box as a box of the world's axes: its corners turned, then their bounds. */
function sectionBoxWorld(): number[] | null {
  const b = useSectionBox.getState().box;
  if (!b) return null;
  const xs: number[] = [], ys: number[] = [];
  for (const x of [b.min[0], b.max[0]]) for (const y of [b.min[1], b.max[1]]) { const p = toWorld(b, [x, y, 0]); xs.push(p.x); ys.push(p.y); }
  return [Math.min(...xs), Math.min(...ys), b.min[2], Math.max(...xs), Math.max(...ys), b.max[2]];
}

export const liveScanEnv = (): ScanEnv => ({
  ask: <T,>(name: string, args: Record<string, unknown>) => engine.call<T>('doc.query', { name, args }),
  model: () => { const s = useSession.getState(); return { nodes: s.nodes, relations: s.relations }; },
  selection: selectedElements,
  selectionBox: () => {
    const { render, meshes } = useSession.getState();
    const b = selectionBounds(selectedElements(), render, 0, meshes);
    return b ? [...b.min, ...b.max] : null;
  },
  sectionBox: sectionBoxWorld,
  ghosts: refreshPreviews,
  cancel: stopDetect,
  // Stage S5: the vision model of the assistant's settings, read at each call (none: scan_look not offered).
  vision: liveVisionDeps,
});

let set: AssistantToolSet | null = null;

/** The tools, once a point cloud is linked (none before: nothing to detect in). */
export function scanAssistant(): AssistantToolSet | null {
  if (!hasCloud()) return null;
  return (set ??= scanToolSet(liveScanEnv()));
}
