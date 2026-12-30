/**
 * A straight wall's temporary dimensions in plan (decision 693; wallDims.ts, the measuring shared since decision 733 in
 * viewport/lineDims.ts): with one wall selected, its distances across to the nearest parallel wall or grid axis on each side
 * and, from each free end, to the wall its line runs into; read-only while a wall is being drawn, from the line clicked (its
 * core face, face or axis as the dimension reference says, from the type's layers and the line it is drawn on) to the walls
 * beside it. Where each end stands follows the user's dimension reference (core faces, faces, axis, reference line); a click on
 * a dot cycles that end for this dimension, a right click makes it the default. A click on a value types it (the project's
 * unit, sums allowed): Enter moves the wall square to itself as dragging it does (element.transform: the walls joined to it
 * stretch with it, the joins stay; decision 1180), or its end along it as its grip does (architecture.updateWall), one undo step;
 * Escape leaves it. The padlock makes a permanent dimension of the view. A selected
 * wall shows its length along each face too (forum topic 240), from the faces of the walls joined at its ends, each witness end
 * cycling on a click; a length typed moves its free end (else its end). Across, a parallel wall beyond the corner of a wall it
 * is joined to gives the offsets from the interior and exterior corners. A selected curved wall shows its lengths along its
 * faces, its radius (forum topic 399) and its angle (GitHub #387), `ArcWallDims` below.
 */

import type { PlanOverlayProps } from '../../platform/module';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { useGripDrag } from '../../viewport/gripDrag';
import { useDrawnPath } from '../../viewport/drawnPath';
import { arcOf, isArc, type Arc } from '../../viewport/arc';
import { referenceArc } from '../../viewport/wallReference';
import { TempDimSet, dimRefMenu, useAxes, useDimLines, useDimRef, usePicks } from '../../viewport/LineTempDims';
import { Marks, ROW_PX, type Shown } from '../../viewport/TempDimMarks';
import { angleToCommit, arcDims, arcPoint, circleOf, commitArcLength, commitRadius, type ArcDim, type ArcHost } from '../../viewport/arcDims';
import { formatAngle, parseAngle } from '../../viewport/liveInput';
import { refOfPlace, type DimLineInfo, type DimPick, type DimRef } from '../../viewport/lineDims';
import type { OpeningRefs } from './openingDims';
import { hasModule } from '../../platform/brand';
import { t } from '../../i18n';
import { chainMode } from '../core/chainTool';
import { newWallSection } from './newWallSection';
import { acrossMove, commitEnd, commitLength, hostOf, wallDims, type Host } from './wallDims';
import { useRefs } from './TempDimensions';
import { junctionRow, withoutTwinLength, type JunctionRow } from './wallJunctionDims';
import { hostEndDims, hostEndMove, hostEndPoint, type HostEndDim } from './tWallDims';

export function WallDims({ toScreen, toWorld, scale, view }: PlanOverlayProps) {
  const tool = useUi((s) => s.tool);
  const selected = useUi((s) => s.selected);
  const nodes = useSession((s) => s.nodes);
  const drag = useGripDrag((s) => s.now);
  const drawn = useDrawnPath((s) => s.now);
  const mode = useDimRef();
  const one = !tool && selected.length === 1 ? nodes.get(selected[0]) : undefined;
  const wall = one?.type === 'IfcWall' && one.editable !== false && (!view.storeyId || !one.storeyId || one.storeyId === view.storeyId) ? one : undefined;
  const drawing = tool === 'architecture.wall' && chainMode(tool) === 'line' && drawn?.tool === tool && (!view.storeyId || drawn.storeyId === view.storeyId) ? drawn : null;
  const all = useDimLines(wall || drawing ? view.storeyId : null);
  const axes = useAxes(view.storeyId);
  const [picks, pick] = usePicks(`${wall?.id ?? ''}|${mode}`);
  // The walls meeting a selected straight wall, as an opening's dimensions find them (forum topic 509).
  const axisNow = wall ? arcOf(wall.props) : null;
  const refs = useRefs(wall && axisNow && !isArc(axisNow) ? { wallId: wall.id } : null);
  if (!all || !(scale > 0)) return null;
  // A wall measures to walls and grid axes, as it did before columns and beams had temporary dimensions.
  const lines = all.filter((l) => l.kind === 'wall');

  let host: Host;
  let live: boolean;
  if (wall) {
    const c = arcOf(wall.props);
    const info = lines.find((w) => w.id === wall.id);
    if (!c || !info) return null;
    // Its end dragged: its dimensions follow the end, read only, those the drag leaves alone faded (forum topic 509, post 4);
    // dragged otherwise (bent into an arc), none.
    const dragged = drag && drag.owners.includes(wall.id) ? draggedEnd(info, drag) : null;
    if (drag && drag.owners.includes(wall.id) && (!dragged || isArc(c))) return null;
    // A curved wall: its lengths along its faces and its radius (forum topic 399).
    if (isArc(c)) {
      const h: ArcHost = { id: wall.id, axis: c, ref: referenceArc(wall.props)?.left ?? info.reference ?? 0, faces: info.faces, core: info.core, coreCentre: info.coreCentre, joins: info.joins ?? { start: [], end: [], path: [] } };
      return <ArcWallDims host={h} lines={lines} picks={picks} pick={pick} mode={mode} toScreen={toScreen} scale={scale} view={view} />;
    }
    host = hostOf(dragged ? { ...info, ...dragged } : info, referenceArc(wall.props)?.left ?? 0);
    live = !dragged;
  } else if (drawing) {
    // Measured from the line being clicked (the wall's reference as it will be drawn), its faces and core `left` off it as Space left them.
    const { bands, left } = newWallSection();
    const lo = Math.min(...bands.map((b) => b.from)), hi = Math.max(...bands.map((b) => b.to));
    const core = bands.filter((b) => b.core);
    const c0 = core.length ? Math.min(...core.map((b) => b.from)) : lo, c1 = core.length ? Math.max(...core.map((b) => b.to)) : hi;
    host = { a: drawing.a, b: drawing.b, ref: 0, faces: [lo - left, hi - left], core: [c0 - left, c1 - left], joins: { start: [], end: [], path: [] } };
    live = false;
  } else return null;

  // A selected wall's length along its faces too (forum topic 240).
  const dims = withoutTwinLength(wallDims(host, lines, axes, picks, { mode, length: live }));
  if (!dims.length) return null;
  // An end or a length typed moves the end as its grip does; across, the wall moves as dragging it does (element.transform): the
  // walls joined to it stretch with it and the joins stay (forum chat 05.12.2026, decision 1180).
  const update = (to: { a: { x: number; y: number }; b: { x: number; y: number } } | null) =>
    to && wall ? execute('architecture.updateWall', { id: wall.id, x1: to.a.x, y1: to.a.y, x2: to.b.x, y2: to.b.y, arc: 0, detachJoinedEnds: true }) : Promise.resolve(null);
  const move = (by: [number, number] | null) => by && wall ? execute('element.transform', { ids: [wall.id], op: 'move', by }) : Promise.resolve(null);
  const viewId = view.id ?? `plan:${view.storeyId}`;
  // The junction row stands where the engine measured the walls: not while an end is dragged.
  const row = wall && live && refs?.wallId === wall.id ? junctionRow(refs, mode) : null;
  // A T-wall's distance along its host to the host's free end (forum topic 509, post 4).
  const ends = wall ? hostEndDims(host, lines, picks, mode) : [];
  const extra = [
    ...(row && wall ? junctionItems(row, wall.id, refs!, toScreen, scale, viewId) : []),
    ...(wall ? ends.map((d) => hostEndItem(d, wall.id, live, pick, mode, toScreen, scale, viewId)) : []),
  ];
  return (
    <TempDimSet testId="wall-dims" className="wall-dims" live={live} drawing={!!drawing && !wall} pick={pick} toScreen={toScreen} toWorld={toWorld} scale={scale} view={view}
      extra={extra.length ? extra : undefined} lengthOut={row ? (row.side === 'left' ? 1 : -1) : undefined}
      sets={[{
        host, dims, among: { lines, axes },
        commit: (d, v) => d.kind === 'across' ? move(acrossMove(host, d, v)) : update(d.kind === 'length' ? commitLength(host, d, v) : commitEnd(host, d, v)),
        valueTitle: (d) => d.kind === 'across' ? t('Click to type the distance: the wall moves to match')
          : d.kind === 'length' ? t('Click to type the wall\'s length along this face: its free end (else its end) moves to match')
            : t('Click to type the distance: the wall\'s end moves to match'),
        ownTitle: t('Click: measure from the wall\'s reference line, its near face or its far face'),
      }]} />
  );
}

/** Where the dragged end of a straight wall is now: its start or its end moved to the drag's point; null when it is not an end of it. */
function draggedEnd(info: DimLineInfo, drag: { key: string; at: { x: number; y: number }; from?: { x: number; y: number } }): Pick<DimLineInfo, 'a' | 'b'> | null {
  const near = (p: { x: number; y: number }) => !!drag.from && Math.hypot(p.x - drag.from.x, p.y - drag.from.y) < 1e-4;
  if (drag.key !== 'start' && drag.key !== 'end') return null;
  if (near(info.a)) return { a: drag.at, b: info.b };
  if (near(info.b)) return { a: info.a, b: drag.at };
  return null;
}

/**
 * A T-wall's dimension along its host to the host's free end (forum topic 509, post 4; tWallDims.ts): on the wall's side of
 * the host, off its face. Its dot on the wall cycles where it measures from; a value typed moves the wall along the host as
 * dragging it does (element.transform: its end stays on the host, the joins stay), one undo step; the padlock makes a
 * permanent dimension of the view held on the host and the wall.
 */
function hostEndItem(d: HostEndDim, wallId: string, live: boolean, pick: (key: string, p: DimPick) => void, mode: DimRef,
  toScreen: PlanOverlayProps['toScreen'], scale: number, viewId: string): Shown {
  return {
    key: d.key, row: 0, a: d.a, b: d.b, steps: 1, value: d.value,
    pt: (s, out) => toScreen(hostEndPoint(d, s, out / scale)),
    data: { ref: 'host end', what: d.hostEnd, own: d.ownWhat, target: d.host.id },
    cycleOwn: live && d.ownOptions.length > 1 ? () => pick(d.key, { own: d.own + 1 }) : undefined,
    ownTitle: t('Click: measure from the wall\'s near face, far face, core faces or axis'),
    onMenu: live ? (p) => dimRefMenu(p.x, p.y, refOfPlace(d.ownWhat), mode) : undefined,
    valueTitle: t('Click to type the distance to the free end of the wall this one stands on: the wall slides along it to match'),
    commit: (v) => { const by = hostEndMove(d, v); return by ? execute('element.transform', { ids: [wallId], op: 'move', by }) : Promise.resolve(null); },
    permanent: live && hasModule('drafting') ? () => {
      const [a, b, at] = [hostEndPoint(d, d.a, 0), hostEndPoint(d, d.b, 0), hostEndPoint(d, (d.a + d.b) / 2, ROW_PX[0] / scale)];
      void execute('drafting.addDimension', { viewId, a: [a.x, a.y], b: [b.x, b.y], at: [at.x, at.y], holds: [d.host.id, wallId] });
    } : undefined,
  };
}

/**
 * A straight wall's junction row (forum topic 509, wallJunctionDims.ts): along the face more walls meet, broken at the faces of
 * each wall meeting it, next to the face; its length stands one row out. Read only; the padlock at the row's end makes the
 * whole row one permanent dimension string of the view, each break held on the wall it measured.
 */
function junctionItems(row: JunctionRow, hostId: string, refs: OpeningRefs, toScreen: PlanOverlayProps['toScreen'], scale: number, viewId: string): Shown[] {
  const [sx, sy] = refs.start ?? [0, 0], [dx, dy] = refs.dir ?? [1, 0];
  const sgn = row.side === 'left' ? 1 : -1;
  // A place `s` along the axis, `t` m left of it.
  const world = (s: number, t: number) => ({ x: sx + dx * s - dy * t, y: sy + dy * s + dx * t });
  const permanent = hasModule('drafting') ? () => {
    const at = world((row.breaks[0].s + row.breaks[row.breaks.length - 1].s) / 2, row.y + (sgn * ROW_PX[0]) / scale);
    void execute('drafting.addDimension', {
      viewId, pts: row.breaks.map((b) => { const p = world(b.s, row.y); return [p.x, p.y]; }), at: [at.x, at.y],
      holds: row.breaks.map((b) => b.wall ?? hostId),
    });
  } : undefined;
  return row.segments.map((g, i): Shown => ({
    key: `j:${i}`, row: 0, a: g.a, b: g.b, steps: 1, value: g.value, readOnly: true,
    pt: (s, out) => toScreen(world(s, row.y + (sgn * out) / scale)),
    data: { ref: 'junction', what: row.breaks[i].what, own: row.breaks[i + 1].what, target: row.breaks[i + 1].wall ?? row.breaks[i].wall ?? hostId },
    valueTitle: t('Between the walls meeting this one, along its face'),
    commit: () => Promise.resolve(null),
    // The padlock sits on the row's last piece, at its end, so it reads as locking the whole row.
    permanent: i === row.segments.length - 1 ? permanent : undefined,
  }));
}

/**
 * A curved wall's temporary dimensions (forum topic 399, viewport/arcDims.ts): its length along each face as the arc runs,
 * outside the wall on that side, and its radius along the ray through the arc's middle. A length typed turns the free end
 * about the centre (the walls joined there let go, as a straight wall's end); a radius typed keeps the centre and the angles,
 * the walls joined at its ends following. Its angle, about the centre, typed keeps the centre and the radius: its end (its start
 * when only that is free) turns along the circle, a joined end letting go as a length's does (architecture.setWallArcAngle, the
 * same rule as Properties' Arc angle; GitHub #387). One undo step each; the padlock makes an arc-length, radial or angular
 * dimension of the view.
 */
function ArcWallDims({ host, lines, picks, pick, mode, toScreen, scale, view }: {
  host: ArcHost; lines: DimLineInfo[]; picks: Record<string, DimPick>; pick: (key: string, p: DimPick) => void; mode: DimRef;
} & Pick<PlanOverlayProps, 'toScreen' | 'scale' | 'view'>) {
  const dims = arcDims(host, lines, picks, mode);
  if (!dims.length) return null;
  const c = circleOf(host);
  const viewId = view.id ?? `plan:${view.storeyId}`;
  const update = (axis: Arc | null, detach: boolean) => axis
    ? execute('architecture.updateWall', { id: host.id, x1: axis.a.x, y1: axis.a.y, x2: axis.b.x, y2: axis.b.y, arc: axis.rise, ...(detach ? { detachJoinedEnds: true } : {}) })
    : Promise.resolve(null);
  // The radius runs from the centre along the ray through the arc's middle.
  const mid = arcPoint(host, 0, c.sweep / 2);
  const ray = { x: (mid.x - c.centre.x) / c.r, y: (mid.y - c.centre.y) / c.r };
  const endTitle = t('Click: the next reference at this end (near face, far face, core faces, axis)');
  const menuOf = (d: ArcDim) => (p: { x: number; y: number }) => dimRefMenu(p.x, p.y,
    d.kind === 'radius' ? (d.ownWhat === 'reference' ? 'reference' : refOfPlace(d.ownWhat.replace(/^(inner|outer) /, 'near '))) : refOfPlace(d.options[d.opt].what), mode);
  const items: Shown[] = dims.map((d): Shown => {
    if (d.kind === 'angle') {
      // Its arc about the centre, inside the wall's curve: close to the centre (a sixth of the reference line's radius, at least
      // 48 px), so its value stays clear of the radius's, which stands halfway along the same ray.
      const around = Math.min(Math.max(d.radius / 6, 48 / scale), d.radius * 0.35);
      const pt = (a: number, out: number) => toScreen({ x: c.centre.x + Math.cos(a) * (around + out / scale), y: c.centre.y + Math.sin(a) * (around + out / scale) });
      return {
        key: d.key, row: 0, a: d.a, b: d.b, pt, steps: 32, value: d.value, format: (v) => `${formatAngle(v)}°`, parse: parseAngle,
        data: { ref: 'angle', what: 'start', own: 'end', target: host.id },
        valueTitle: t('Click to type the arc\'s angle: the wall keeps its centre and its radius, its free end (else its end) turns along the circle'),
        commit: (v) => { const angle = angleToCommit(d, v); return angle == null ? Promise.resolve(null) : execute('architecture.setWallArcAngle', { ids: [host.id], angle }); },
        permanent: hasModule('drafting') ? () => {
          const on = (a: number) => [c.centre.x + Math.cos(a) * around, c.centre.y + Math.sin(a) * around];
          const mid = (d.a + d.b) / 2;
          void execute('drafting.addDimension', { viewId, dimKind: 'angular', c: [c.centre.x, c.centre.y], a: on(d.a), b: on(d.b), at: on(mid) });
        } : undefined,
      };
    }
    if (d.kind === 'radius') {
      // Its line on the ray itself: `out` past the row's distance sets it to the side.
      const pt = (s: number, out: number) => toScreen({
        x: c.centre.x + ray.x * s - ray.y * ((out - ROW_PX[0]) / scale), y: c.centre.y + ray.y * s + ray.x * ((out - ROW_PX[0]) / scale),
      });
      return {
        key: d.key, row: 0, a: d.a, b: d.b, pt, steps: 1, value: d.value,
        data: { ref: 'centre', what: 'centre', own: d.ownWhat, target: host.id },
        cycleOwn: d.ownOptions.length > 1 ? () => pick(d.key, { own: d.own + 1 }) : undefined,
        ownTitle: t('Click: the radius to the wall\'s reference line, its inner or outer face, its core or its axis'),
        valueTitle: t('Click to type the radius: the wall keeps its centre and its angles'),
        commit: (v) => update(commitRadius(host, d, v), false),
        onMenu: menuOf(d),
        permanent: hasModule('drafting') ? () => {
          const on = { x: c.centre.x + ray.x * d.radius, y: c.centre.y + ray.y * d.radius };
          const at = { x: c.centre.x + ray.x * d.radius * 0.6, y: c.centre.y + ray.y * d.radius * 0.6 };
          void execute('drafting.addDimension', { viewId, dimKind: 'radial', c: [c.centre.x, c.centre.y], a: [on.x, on.y], at: [at.x, at.y] });
        } : undefined,
      };
    }
    const side = d.side ?? 1;
    const outer = side > 0 ? Math.max(...host.faces) : Math.min(...host.faces);
    const pt = (s: number, out: number) => toScreen(arcPoint(host, outer + (side * out) / scale, s / d.radius));
    return {
      key: d.key, row: 0, a: d.a, b: d.b, pt, steps: 32, value: d.value,
      data: { ref: 'length', what: d.options[d.opt].what, own: d.ownWhat, target: host.id },
      refTitle: `${endTitle} · ${t('Right click: make it the default')}`,
      cycleRef: d.options.length > 1 ? () => pick(d.key, { opt: d.opt + 1 }) : undefined,
      cycleOwn: d.ownOptions.length > 1 ? () => pick(d.key, { own: d.own + 1 }) : undefined,
      ownTitle: endTitle,
      valueTitle: t('Click to type the wall\'s length along this face: its free end (else its end) turns about the centre to match'),
      commit: (v) => update(commitArcLength(host, d, v), true),
      onMenu: menuOf(d),
      permanent: hasModule('drafting') ? () => {
        const at = arcPoint(host, outer + (side * ROW_PX[0]) / scale, (d.a + d.b) / 2 / d.radius);
        const start = c.start + (c.sense * Math.min(d.a, d.b)) / d.radius, sweep = (c.sense * Math.abs(d.b - d.a)) / d.radius;
        void execute('drafting.addDimension', { viewId, dimKind: 'arc', c: [c.centre.x, c.centre.y], r: d.radius, start, sweep, at: [at.x, at.y] });
      } : undefined,
    };
  });
  return (
    <g className="temp-dims wall-dims" data-testid="wall-dims" data-curved="true">
      <Marks items={items} live />
    </g>
  );
}
