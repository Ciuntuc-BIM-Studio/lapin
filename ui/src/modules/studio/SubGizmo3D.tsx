/**
 * The gizmo on a sub-selection (docs/plan-studio-move-edges.md S4): with View → Gizmo on and edges, corners, lines or faces of a
 * Studio solid picked (one, or several with Shift-click), the red, green and blue arrows stand at their middle; a drag on an arrow
 * moves them along that axis only, the faces round them following as with Move (the same preview, typed distance, Alt and
 * refusals, SubMove3D.tsx), and letting go makes the move, ONE `studio.moveSub`; a distance typed while dragging is the move's,
 * signed along the arrow (Enter makes it, Esc or a right click cancels). A face moves whole, its neighbours following (decision
 * 5314). A click on an arrow (the pointer wobbling less than DRAG_PX) makes it the ACTIVE axis (Blender's way, the owner's request
 * of 01.01.2027): drawn bright, its axis long through the pivot, until it is clicked again or Esc; a distance typed then moves along
 * it (the move begins with it, Enter makes it), and Move (M, the chip's Move, MOVE) begins held on it.
 */

import { useEffect, useRef } from 'react';
import { claimValue } from '../../app/valueOwner';
import type { Overlay3DProps } from '../../platform/module';
import { useUi } from '../../app/store';
import { useDisplay } from '../../app/display';
import { t } from '../../i18n';
import { useCameraWhile, poseKey, type Vec3 } from '../../viewport/camera';
import { projector, rayAt, type ViewRefs } from '../../viewport/scene3d';
import { activeFor, AXIS_COLOR, gizmoShown, typedTaken, useGizmoAxis } from '../../viewport/gizmoModel';
import { allPicked, arrowMovable, useSubPick } from '../../viewport/subPick';
import type { Axis3 } from '../../viewport/snap3d';
import { beginSubMove, picksOf, refusedOf, subTargetKey, useSubMove } from './subMoveStore';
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
  const target = usable ? subTargetKey(picks) : '';
  const active = useGizmoAxis((g) => activeFor(g.active, target));
  const what = usable ? picksOf(picks as Parameters<typeof picksOf>[0]) : null;
  const pivot = what ? subPivot([...what.corners, ...what.lines.flat(), ...what.loops.flat()]) : null;
  const pivotRef = useRef(pivot);
  pivotRef.current = pivot;
  const picksRef = useRef(picks);
  picksRef.current = picks;
  const activeOn = shown && !!active;
  const activeKey = active ? `${active.handle.kind}-${active.handle.kind === 'move' ? active.handle.axis : active.handle.normal}` : '';
  // The active axis takes a typed distance: the first digit (or sign, or decimal mark) begins the move held on it, with the value,
  // so its preview and its refusals are Move's; Esc (or a click on the same arrow) lets the axis go, the pick kept.
  useEffect(() => {
    if (!activeOn) return;
    const release = claimValue({
      text: () => '',
      set: (text) => {
        const a = useGizmoAxis.getState().active;
        const pv = pivotRef.current;
        if (!a || a.handle.kind !== 'move' || !pv || !text || !typedTaken(text)) return;
        const d = AXES.find((x) => x.key === (a.handle as { axis: string }).axis)!;
        void beginSubMove(picksRef.current, { lock: { axis: d.axis }, base: pv, text, signed: true });
      },
      enter: () => {},
    });
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || useSubMove.getState().job) return;
      if ((e.target as HTMLElement | null)?.closest?.('input, textarea, select, [contenteditable], [role="dialog"]')) return;
      e.preventDefault(); e.stopImmediatePropagation();
      useGizmoAxis.setState({ active: null });
    };
    window.addEventListener('keydown', onKey, true);
    return () => { release(); window.removeEventListener('keydown', onKey, true); };
  }, [activeOn, activeKey, target]);
  if (!shown || !what) return null;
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
    void beginSubMove(picks, { lock: { axis }, base, drag: true, press: { x: e.clientX, y: e.clientY }, signed: true });
  };
  const onAxisKey = active?.handle.kind === 'move' ? active.handle.axis : null;

  return (
    <svg className="grip-overlay gizmo3d subgizmo3d" data-testid="subgizmo3d" data-subgizmo="arrows" data-subgizmo-active={onAxisKey ?? undefined}>
      {onAxisKey && (() => {
        // The active axis, long and bright through the pivot.
        const d = AXES.find((x) => x.key === onAxisKey)!.dir;
        const p = project({ x: pivot.x - d.x * L * 3, y: pivot.y - d.y * L * 3, z: pivot.z - d.z * L * 3 }), q = project({ x: pivot.x + d.x * L * 3, y: pivot.y + d.y * L * 3, z: pivot.z + d.z * L * 3 });
        return p && q ? <line x1={p.x} y1={p.y} x2={q.x} y2={q.y} stroke={AXIS_COLOR[onAxisKey]} strokeWidth={2} strokeDasharray="8 5" opacity={0.85} pointerEvents="none" data-subgizmo={`axis-${onAxisKey}`} /> : null;
      })()}
      {AXES.map(({ axis, key, dir }) => {
        const tip = project({ x: pivot.x + dir.x * L, y: pivot.y + dir.y * L, z: pivot.z + dir.z * L });
        if (!tip) return null;
        const title = why ?? (onAxisKey === key ? t('The active axis: type a distance and Enter, or Move; click it again or Esc to let it go') : t(key === 'x' ? 'Move along X' : key === 'y' ? 'Move along Y' : 'Move along Z'));
        const lit = onAxisKey === key;
        return (
          <g key={axis} opacity={why ? 0.35 : onAxisKey && !lit ? 0.3 : 1} className={`gizmo3d-arrow${lit ? ' active' : ''}`}>
            <line x1={o.x} y1={o.y} x2={tip.x} y2={tip.y} stroke={AXIS_COLOR[key]} strokeWidth={lit ? 4.5 : 3} strokeLinecap="round" pointerEvents="none" />
            <circle cx={tip.x} cy={tip.y} r={lit ? 8 : 6.5} style={{ fill: AXIS_COLOR[key], stroke: '#fff', strokeWidth: 1.5 }} pointerEvents="none" />
            <line x1={o.x} y1={o.y} x2={tip.x} y2={tip.y} className="grip3d gizmo3d-hit" data-subgizmo={`move-${key}`} style={{ cursor: 'move' }} onPointerDown={press(axis, dir)}><title>{title}</title></line>
            <circle cx={tip.x} cy={tip.y} r={13} className="grip3d gizmo3d-tip" data-subgizmo={`move-${key}-tip`} style={{ cursor: 'move' }} onPointerDown={press(axis, dir)}><title>{title}</title></circle>
          </g>
        );
      })}
      <circle cx={o.x} cy={o.y} r={4} fill="#fff" stroke="#333" strokeWidth={1.5} pointerEvents="none" />
    </svg>
  );
}
