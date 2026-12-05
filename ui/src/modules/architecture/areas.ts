/**
 * Area plans as the interface reads them (docs/plan-area-plans.md, decision 1192): the project's area schemes with their types,
 * what their areas use and total, their checks and area plans; an area's grips (its point when found from the walls, its
 * corners when drawn).
 */

import { useCallback, useEffect, useState } from 'react';
import { query, useSession } from '../../engine/session';
import type { Grip } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { curvedOutlineGrips, pt, toPairs } from '../../viewport/gripKit';
import { fromPairs } from '../../viewport/contour';

export type AreaCategory = 'counted' | 'exempt' | 'excluded';
export interface AreaType { name: string; category: AreaCategory; color?: string; hatch?: string; hatchScale?: number; hatchColor?: string }
export interface AreaCheck { name: string; formula: string }
export interface AreaScheme {
  id: string; name: string; gross: boolean; tag: string;
  types: AreaType[];
  checks: AreaCheck[];
  used: { type: string; count: number; area: number }[];
  totals: { counted: number; exempt: number; excluded: number; areas: number };
  results: { name: string; formula: string; holds: boolean | null; error?: string | null }[];
}
export interface AreaSchemes {
  schemes: AreaScheme[];
  categories: AreaCategory[];
  faces: string[];
  palette: string[];
  plans: { id: string; name: string; scheme: string; storeyId: string }[];
  storeys: { id: string; name: string }[];
  viewScheme: string | null;
  unit: string;
}

/** The project's area schemes, read again whenever the model changes. */
export function useAreaSchemes(viewId?: string | null): AreaSchemes | null {
  const nodes = useSession((s) => s.nodes);
  const [s, setS] = useState<AreaSchemes | null>(null);
  const ask = useCallback(() => query<AreaSchemes>('architecture.areaSchemes', viewId ? { viewId } : {}), [viewId]);
  useEffect(() => {
    let live = true;
    void ask().then((r) => { if (live && r) setS(r); });
    return () => { live = false; };
  }, [ask, nodes]);
  return s;
}

/** An area's grips: found from the walls, its point (dragged into another building, it finds that one); drawn, its corners and edges. */
export function areaGrips(node: NodeDto): Grip[] {
  const grips: Grip[] = [];
  const seed = pt(node.props.seed);
  if (node.props.auto && seed) grips.push({ key: 'seed', kind: 'centre', at: seed, title: 'The area\'s point: its outline is found round it from the walls', step: (to) => ({ command: 'architecture.updateArea', args: { id: node.id, x: to.x, y: to.y } }) });
  const stamp = pt(node.props.stampAt);
  if (stamp) grips.push({ key: 'stamp', kind: 'move', at: stamp, title: 'Move the tag', step: (to) => ({ command: 'architecture.updateArea', args: { id: node.id, stampX: to.x, stampY: to.y } }) });
  const corners = fromPairs(node.props.contour);
  if (!node.props.auto && corners.length >= 3) grips.push(...curvedOutlineGrips(node.id, corners, undefined, (pts) => ({ command: 'architecture.updateArea', args: { id: node.id, points: toPairs(pts) } })));
  return grips;
}
