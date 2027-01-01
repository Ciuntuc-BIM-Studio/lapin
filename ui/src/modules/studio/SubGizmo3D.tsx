/**
 * The gizmo on a sub-selection (docs/plan-studio-move-edges.md S4): with View → Gizmo on and edges, corners, lines or faces of a
 * Studio solid picked (one, or several with Shift-click), the red, green and blue arrows stand at their middle; a drag on an arrow
 * moves them along that axis only, the faces round them following as with Move (the same preview, typed distance, Alt and
 * refusals, SubMove3D.tsx), and letting go makes the move, ONE `studio.moveSub`. A click on an arrow (the pointer wobbling less than
 * DRAG_PX) starts the same move held on that axis: type a distance and Enter, and it goes that far the arrow's way (a negative value
 * the other way), or click where it goes. A face moves whole, its neighbours following: along its normal it is pushed or pulled
 * (decision 5314).
 */

import { useRef } from 'react';
import type { Overlay3DProps } from '../../platform/module';
import { useUi } from '../../app/store';
import { useDisplay } from '../../app/display';
import { t } from '../../i18n';
import { useCameraWhile, poseKey, type Vec3 } from '../../viewport/camera';
import { projector, rayAt, type ViewRefs } from '../../viewport/scene3d';
import { AXIS_COLOR, gizmoShown } from '../../viewport/gizmoModel';
import { allPicked, arrowMovable, useSubPick } from '../../viewport/subPick';
import type { Axis3 } from '../../viewport/snap3d';
import { beginSubMove, picksOf, refusedOf, useSubMove } from './subMoveStore';
import { subPivot } from './subMove';

/** How long the arrows are on the screen (px), as the selection's gizmo. */
const SIZE = 84;
const AXES: { axis: Axis3; key: 'x' | 'y' | 'z'; dir: Vec3 }[] = [
  { axis: 'red', key: 'x', dir: { x: 1, y: 0, z: 0 } },
  { axis: 'green', key: 'y', dir: { x: 0, y: 1, z: 0 } },
  { axis: 'blue', key: 'z', dir: { x: 0, y: 0, z: 1 } },
];

/** Where on an axis through the pivot the cursor's ray passes nearest (the point the drag starts from), or the pivot. */
function onAxis(pivot: Vec3, dir: Vec3, ray: { origin: Vec3; dir: Vec3 } | null): Vec3 {
  if (!ray) return pivot;
  const w = { x: pivot.x - ray.origin.x, y: pivot.y - ray.origin.y, z: pivot.z - ray.origin.z };
  const dot = (a: Vec3, b: Vec3) => a.x * b.x + a.y * b.y + a.z * b.z;
  const a = dot(dir, dir), b = dot(dir, ray.dir), c = dot(ray.dir, ray.dir), d = dot(dir, w), e = dot(ray.dir, w);
  const den = a * c - b * b;
  if (Math.abs(den) < 1e-12) return pivot;
  const s = (b * e - c * d) / den;
  return { x: pivot.x + dir.x * s, y: pivot.y + dir.y * s, z: pivot.z + dir.z * s };
}

export function SubGizmo3D({ camera, canvas, scene }: Overlay3DProps) {
  void poseKey();
  // A sub-pick is a Studio pick: shown in 'studio' and 'always', hidden only when the gizmo is off (docs/plan-gizmo-universal.md).
  const on = useDisplay((d) => gizmoShown(d.gizmoMode, { studioTab: false, studioSelection: false, subPick: true }));
  const view = useUi((s) => s.view);
  const tool = useUi((s) => s.tool);
  const { picked, also } = useSubPick();
  const moving = useSubMove((s) => !!s.job);
  const picks = allPicked({ picked, also });
  const usable = picks.length > 0 && picks.every(arrowMovable);
  const shown = on && view === '3d' && !tool && !moving && usable;
  useCameraWhile(shown);
  const refs: ViewRefs = { camera, canvas, scene: scene ?? { current: null } };
  const refsRef = useRef(refs);
  refsRef.current = refs;
  if (!shown) return null;
  const what = picksOf(picks as Parameters<typeof picksOf>[0]);
  const pivot = subPivot([...what.corners, ...what.lines.flat(), ...what.loops.flat()]);
  const project = projector(refs);
  const o = pivot ? project(pivot) : null;
  if (!pivot || !o) return null;
  // A metre on the screen at the pivot, so the arrows keep their size as the view zooms.
  const c = camera.current;
  const one = c ? project({ x: pivot.x + 1, y: pivot.y, z: pivot.z }) : null;
  const up = c ? project({ x: pivot.x, y: pivot.y, z: pivot.z + 1 }) : null;
  const pxPerM = Math.max(one ? Math.hypot(one.x - o.x, one.y - o.y) : 0, up ? Math.hypot(up.x - o.x, up.y - o.y) : 0);
  if (!(pxPerM > 0)) return null;
  const L = SIZE / pxPerM;
  const why = picks.map((p) => refusedOf(p as Parameters<typeof refusedOf>[0])).find(Boolean) ?? null;

  const press = (axis: Axis3, dir: Vec3) => (e: React.PointerEvent) => {
    if (e.button !== 0) return;
    e.stopPropagation(); e.preventDefault();
    const ray = rayAt(refsRef.current, e.clientX, e.clientY);
    const base = onAxis(pivot, dir, ray ? { origin: ray.origin, dir: ray.dir } : null);
    void beginSubMove(picks, { lock: { axis }, base, drag: true, press: { x: e.clientX, y: e.clientY } });
  };

  return (
    <svg className="grip-overlay gizmo3d subgizmo3d" data-testid="subgizmo3d" data-subgizmo="arrows">
      {AXES.map(({ axis, key, dir }) => {
        const tip = project({ x: pivot.x + dir.x * L, y: pivot.y + dir.y * L, z: pivot.z + dir.z * L });
        if (!tip) return null;
        const title = why ?? t(key === 'x' ? 'Move along X' : key === 'y' ? 'Move along Y' : 'Move along Z');
        return (
          <g key={axis} opacity={why ? 0.35 : 1}>
            <line x1={o.x} y1={o.y} x2={tip.x} y2={tip.y} stroke={AXIS_COLOR[key]} strokeWidth={2.5} pointerEvents="none" />
            <line x1={o.x} y1={o.y} x2={tip.x} y2={tip.y} stroke="transparent" strokeWidth={10} className="grip3d" data-subgizmo={`move-${key}`} style={{ cursor: 'move' }} onPointerDown={press(axis, dir)}><title>{title}</title></line>
            <circle cx={tip.x} cy={tip.y} r={6} fill={AXIS_COLOR[key]} stroke="#fff" className="grip3d" data-subgizmo={`move-${key}-tip`} onPointerDown={press(axis, dir)}><title>{title}</title></circle>
          </g>
        );
      })}
      <circle cx={o.x} cy={o.y} r={4} fill="#fff" stroke="#333" strokeWidth={1.5} pointerEvents="none" />
    </svg>
  );
}
