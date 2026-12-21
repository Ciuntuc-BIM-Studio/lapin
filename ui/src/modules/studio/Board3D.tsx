/**
 * A sketch board over the 3D view (audit S11, docs/plan-sketch-canvas.md): the work plane's board (a part's own sketch, Studio's
 * sketch on a face) shows its constraints and dimensions on its plane, drawn through the camera by the same overlay as a plan's
 * (ConstraintOverlay), and the same bar as every board. The drawing, the commands, the snaps and the grips are the 3D canvas's own
 * (Draft3D.tsx, SketchGrips3D.tsx).
 */

import { useMemo } from 'react';
import * as THREE from 'three';
import type { Overlay3DProps, Vec2 } from '../../platform/module';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { isSketchLine, sketchColorOf } from '../../app/halftone';
import { useCameraWhile, poseKey } from '../../viewport/camera';
import { useAxisDrag, middleOf } from '../../viewport/axisDrag';
import { fromJson, polylines } from '../../viewport/cad/shapes';
import { boardOf } from '../../viewport/sketch/board';
import { lookAtPlane, useWorkPlane } from '../../viewport/sketch/sketch3d';
import { frameOfView, rayOnPlane, toWorld } from '../../viewport/workPlane';
import { ConstraintOverlay } from './ConstraintOverlay';
import { useCad } from '../../viewport/cad/session';
import { SketchBar } from './SketchBar';

export function Board3D({ camera, canvas }: Overlay3DProps) {
  const view = useUi((s) => s.view);
  const plane = useWorkPlane((s) => s.plane);
  const nodes = useSession((s) => s.nodes);
  const dragging = useAxisDrag((s) => !!s.spec);
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  const board = plane ? boardOf(plane.planeId, nodes) : null;
  // A constraint or dimension command on a sketch no board holds (drafted on the level, or on a face's plane by the direct tools):
  // its glyphs and dimensions drawn on that plane while it runs, so what it applied is seen in 3D too (in-app report #372).
  const command = useCad((s) => s.command);
  const hostView = useCad((s) => s.host?.viewId ?? null);
  const loose = !board && view === '3d' && !!command && (command === 'CDIM' || command.startsWith('CN')) ? hostView : null;
  useCameraWhile(view === '3d' && (!!plane || !!loose) && !dragging);
  const frame = useMemo(() => (plane && board ? frameOfView(plane.planeId, nodes) : loose ? frameOfView(loose, nodes) : plane ? frameOfView(plane.planeId, nodes) : null), [plane, board, loose, nodes]);
  // The sketch's own lines, drawn over the model: a body standing before its plane would hide them.
  // A sketch board's own lines (a wall's profile) in the project's sketch colour (forum topic 392).
  const lines = useMemo(() => {
    if (!board) return [];
    const sketch = nodes.get(board.viewId)?.props.sketch === true ? sketchColorOf(nodes) : null;
    return [...nodes.values()].filter((n) => n.props.viewId === board.viewId && n.props.shape)
      .flatMap((n) => {
        const s = fromJson(n.props.shape as Parameters<typeof fromJson>[0]);
        const color = sketch && isSketchLine(n) ? sketch : undefined;
        return s ? polylines(s).map((pts) => ({ pts, color })) : [];
      });
  }, [board?.viewId, nodes]); // eslint-disable-line react-hooks/exhaustive-deps
  const cam = camera.current, rect = canvas.current?.getBoundingClientRect();
  if (view !== '3d' || (!board && !loose) || !frame || !cam || !rect || dragging) return null;
  void poseKey();
  cam.updateMatrixWorld();
  const toScreen = (p: Vec2) => {
    const w = toWorld(frame, p);
    const v = new THREE.Vector3(w.x, w.y, w.z).project(cam);
    return { x: ((v.x + 1) / 2) * rect.width, y: ((1 - v.y) / 2) * rect.height };
  };
  const toPlane = (x: number, y: number): Vec2 => {
    const nx = (x / rect.width) * 2 - 1, ny = 1 - (y / rect.height) * 2;
    const a = new THREE.Vector3(nx, ny, -1).unproject(cam), b = new THREE.Vector3(nx, ny, 1).unproject(cam);
    const d = b.sub(a).normalize();
    return rayOnPlane(frame, { x: a.x, y: a.y, z: a.z }, { x: d.x, y: d.y, z: d.z }) ?? { x: 0, y: 0 };
  };
  const a = toScreen({ x: 0, y: 0 }), b = toScreen({ x: 1, y: 0 });
  const scale = Math.max(Math.hypot(b.x - a.x, b.y - a.y), 1e-6);
  const look = () => lookAtPlane(frame.normal, plane?.outline?.length ? middleOf(plane.outline) : frame.origin);
  if (!board) return (
    <svg className="grip-overlay face-sketch board-3d" data-board3d="constraints" style={{ pointerEvents: 'none' }}>
      <ConstraintOverlay toScreen={toScreen} toWorld={toPlane} scale={scale} view={{ id: loose }} />
    </svg>
  );
  return (
    <>
      <svg className="grip-overlay face-sketch board-3d" data-board3d="lines" style={{ pointerEvents: 'none' }}>
        {lines.map((l, i) => <polyline key={i} className="board-line" style={l.color ? { stroke: l.color, strokeWidth: 2 } : undefined} points={l.pts.map((p) => { const q = toScreen(p); return `${q.x},${q.y}`; }).join(' ')} />)}
      </svg>
      {board.constraints && (
        <svg className="grip-overlay face-sketch board-3d" data-board3d={board.kind} style={{ pointerEvents: 'none' }}>
          <ConstraintOverlay toScreen={toScreen} toWorld={toPlane} scale={scale} view={{ id: board.viewId }} />
        </svg>
      )}
      <SketchBar board={board} in3d onLook={look} />
    </>
  );
}
