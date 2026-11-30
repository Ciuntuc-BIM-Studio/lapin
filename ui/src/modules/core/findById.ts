/**
 * Find by GlobalId (issue #160): ids pasted from a checker's report or another program, found in the project, selected and
 * shown. Pure parts: reading the ids, telling known from unknown, and the views to look in when none of the elements is in
 * the view in front (the element's own plan first, then 3D, then the other levels' plans).
 */

import type { NodeDto } from '../../engine/protocol';
import { planViewIdOf } from '../../viewport/storeyPlan';

/** The ids in a text: one a line, or after commas, semicolons or spaces; quotes dropped, each once. */
export function parseGlobalIds(text: string): string[] {
  const ids = text.split(/[\s,;]+/).map((s) => s.replace(/^["'`]+|["'`]+$/g, '')).filter(Boolean);
  return [...new Set(ids)];
}

const NOT_ELEMENT = new Set(['IfcProject', 'IfcSite', 'IfcBuilding', 'IfcBuildingStorey']);

/** The ids that are elements of the project (in the order asked), and those that are not. */
export function resolveIds(ids: string[], nodes: ReadonlyMap<string, NodeDto>): { found: string[]; unknown: string[] } {
  const found: string[] = [];
  const unknown: string[] = [];
  for (const id of ids) {
    const n = nodes.get(id);
    (n && !NOT_ELEMENT.has(n.type) ? found : unknown).push(id);
  }
  return { found, unknown };
}

export type ViewChoice = { kind: 'plan'; storeyId: string; viewId: string } | { kind: '3d'; viewId: string };

/** The views to ask, in order: the plan of the storey of the first element found, the 3D view, the plans of the other storeys by elevation. */
export function candidateViews(nodes: ReadonlyMap<string, NodeDto>, found: string[], view3d: string): ViewChoice[] {
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey')
    .sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0));
  const own = found.map((id) => nodes.get(id)?.storeyId).find((s): s is string => !!s);
  const plan = (storeyId: string): ViewChoice => ({ kind: 'plan', storeyId, viewId: planViewIdOf(nodes, storeyId, null) });
  const ordered: ViewChoice[] = [];
  if (own) ordered.push(plan(own));
  ordered.push({ kind: '3d', viewId: view3d });
  for (const s of storeys) if (s.id !== own) ordered.push(plan(s.id));
  return ordered;
}
