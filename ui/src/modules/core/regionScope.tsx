/**
 * Tools kept to a plan region (forum topic 635, decisions 4735, 4780–4784, docs/plan-plan-regions.md §6 E2): Room (by a click, or
 * filling the region), Room dimensions, Exterior dimensions and Tag by category work only inside a region's outline, as the
 * region draws it (its own cut, or the other storey it shows). The engine does the bounding (`region` on each command); this is
 * where the interface chooses the region: the "Within region" choice of the Room tool's bar and of Tag by category (offered only
 * when the plan has regions, the selected region first), and a region selected for Room dimensions and Exterior dimensions. What these tools make are the plan's annotations as ever.
 */

import { useEffect } from 'react';
import { create } from 'zustand';
import { useUi } from '../../app/store';
import { activeStorey, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { ownPlanOf } from '../../viewport/storeyPlan';
import { isPlanRegion } from './planRegionKind';

/** The region the bars chose ("Within region"): null for the whole plan. */
export const useRegionScope = create<{ region: string | null }>(() => ({ region: null }));

/** The plan in front, as the plan view has it: its own view, else the level's default plan. */
export function planInFront(): string | null {
  const ui = useUi.getState();
  if (ui.view !== 'plan') return null;
  const storey = activeStorey();
  if (!storey) return null;
  return ownPlanOf(useSession.getState().nodes, storey.id, ui.planViewId) ?? `plan:${storey.id}`;
}

/** A plan's regions, in the order they were drawn. */
export function regionsOf(nodes: ReadonlyMap<string, NodeDto>, viewId: string | null): NodeDto[] {
  if (!viewId) return [];
  return [...nodes.values()].filter((n) => isPlanRegion(n) && n.props.viewId === viewId);
}

/** A region of the plan selected now: Room dimensions and Exterior dimensions keep to it, as they keep to selected rooms or walls. */
export function selectedRegion(viewId: string | null = planInFront()): string | null {
  const regions = regionsOf(useSession.getState().nodes, viewId);
  return useUi.getState().selected.find((id) => regions.some((r) => r.id === id)) ?? null;
}

/** The region the bars chose, when it is still one of the plan's: the Room tool keeps to it. */
export function chosenRegion(viewId: string | null = planInFront()): string | null {
  const chosen = useRegionScope.getState().region;
  return chosen && regionsOf(useSession.getState().nodes, viewId).some((r) => r.id === chosen) ? chosen : null;
}

/** `{ region }` for a command when there is one, else nothing. */
export const regionArg = (region: string | null): { region?: string } => (region ? { region } : {});

/**
 * "Within region": the whole plan or one of its regions, shown only when the plan has regions. A plan region selected when the
 * bar opens is chosen.
 */
export function RegionScopeSelect({ viewId }: { viewId?: string | null }) {
  const nodes = useSession((s) => s.nodes);
  const selected = useUi((s) => s.selected);
  const plan = viewId === undefined ? planInFront() : viewId;
  const regions = regionsOf(nodes, plan);
  const region = useRegionScope((s) => s.region);
  // When the bar opens: the region selected, else the whole plan; the choice is the user's after that.
  useEffect(() => {
    useRegionScope.setState({ region: selected.find((id) => regions.some((r) => r.id === id)) ?? null });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);
  if (regions.length === 0) return null;
  const value = region && regions.some((r) => r.id === region) ? region : '';
  return (
    <label className="cad-toggle" title="Keep the tool to a plan region's outline: it works only inside it, on what the region draws (its own cut, or the other level it shows)">
      <span>Within region</span>
      <select className="cad-layer on" data-testid="region-scope" value={value} onChange={(e) => useRegionScope.setState({ region: e.target.value || null })}>
        <option value="">the whole plan</option>
        {regions.map((r) => <option key={r.id} value={r.id}>{r.name}</option>)}
      </select>
    </label>
  );
}
