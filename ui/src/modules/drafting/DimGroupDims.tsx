/**
 * A selected dimension chain's temporary dimension in plan (forum topic 415, D3; dimGroups.ts): with one string of a group
 * selected, the distance from the reference (the face its first chain measures off) or from the chain before, just past the
 * chain's end. A click on the value types it: the chain moves to match, with the chains beyond it, the measured points staying
 * (`drafting.offsetDimensions`, one undo step).
 */

import { useEffect, useState } from 'react';
import type { PlanOverlayProps } from '../../platform/module';
import { useUi } from '../../app/store';
import { query, useSession } from '../../engine/session';
import { useGripDrag } from '../../viewport/gripDrag';
import { runSteps } from '../../viewport/grips';
import { Marks, type Shown } from '../../viewport/TempDimMarks';
import { t } from '../../i18n';
import { chainDim, offsetStep, type GroupAnswer } from './dimGroups';

export function DimGroupDims({ toScreen, scale }: PlanOverlayProps) {
  const tool = useUi((s) => s.tool);
  const selected = useUi((s) => s.selected);
  const nodes = useSession((s) => s.nodes);
  const drag = useGripDrag((s) => s.now);
  const one = !tool && selected.length === 1 ? nodes.get(selected[0]) : undefined;
  const grouped = one?.type === 'IfcAnnotation' && one.props.predefinedType === 'DIMENSION' && !one.props.dimKind && typeof one.props.dimGroup === 'string';
  const id = grouped ? one!.id : null;
  const [answer, setAnswer] = useState<{ id: string; g: GroupAnswer } | null>(null);
  useEffect(() => {
    if (!id) { setAnswer(null); return; }
    let live = true;
    void query<GroupAnswer>('drafting.dimensionGroup', { id }).then((g) => { if (live) setAnswer(g ? { id, g } : null); });
    return () => { live = false; };
  }, [id, nodes]);
  if (!id || !answer || answer.id !== id || !(scale > 0)) return null;
  if (drag && drag.owners.includes(id)) return null;
  const { g } = answer;
  const d = chainDim(g, id, 28 / scale);
  if (!d) return null;
  const [u, n] = [{ x: g.u[0], y: g.u[1] }, { x: g.n[0], y: g.n[1] }];
  // t across the group (along n), out px along the chain's line past its end.
  const pt = (s: number, out: number) => toScreen({ x: n.x * s + u.x * (d.at + out / scale), y: n.y * s + u.y * (d.at + out / scale) });
  const items: Shown[] = [{
    key: `chain:${id}`, row: 0, a: d.from, b: d.to, pt, steps: 1, value: d.value, data: { ref: d.first ? 'reference' : 'chain' },
    commit: (v) => runSteps([offsetStep(id, d.value, v)]),
    valueTitle: d.first
      ? t('Click to type the distance from what the chain measures: the chain moves, with the chains beyond it')
      : t('Click to type the distance from the chain before: the chain moves, with the chains beyond it'),
  }];
  return (
    <g className="temp-dims dim-group-dims" data-testid="dim-group-dims" data-first={d.first ? 'true' : undefined}>
      <Marks items={items} live={one?.editable !== false} />
    </g>
  );
}
