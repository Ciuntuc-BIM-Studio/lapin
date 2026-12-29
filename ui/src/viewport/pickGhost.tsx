/**
 * A pick tool's ghost in 3D (docs/plan-attach-to.md §4.3): while a tool that picks an element waits, the element under the
 * cursor is asked of the engine what the click would make of the selection (`Gesture.hover3d`: an Attach tool's
 * `element.attachPreview`), and the new faces' outlines it answers are drawn over the view, the engine's own computation;
 * what it refuses or would leave with a problem is said by the cursor. Nothing is written, and nothing here takes the pointer.
 */

import { useEffect, useState } from 'react';
import * as THREE from 'three';
import { create } from 'zustand';
import { useUi } from '../app/store';
import { engine, useSession } from '../engine/session';
import type { Gesture, Overlay3DProps } from '../platform/module';
import { findTool } from '../platform/modules';

/** The element under the cursor while a tool with a 3D ghost waits for its pick; null over nothing. */
export const usePickHover = create<{ id: string | null }>(() => ({ id: null }));
export const setPickHover = (id: string | null): void => { if (usePickHover.getState().id !== id) usePickHover.setState({ id }); };

type PickGesture = Extract<Gesture, { kind: 'pick' }>;

/** The active tool's pick gesture when it has a 3D ghost; null otherwise. */
export function pickGhostGesture(): PickGesture | null {
  const id = useUi.getState().tool;
  const g = id ? findTool(id)?.gesture : undefined;
  return g?.kind === 'pick' && g.hover3d ? g : null;
}

/** What the engine answers for the ghost: per element, the outline of what the click would make, and its problems. */
export interface PickGhostAnswer { elements?: { outline?: number[][]; top?: number[][]; problems?: string[] }[] }

/** The lines a ghost draws: each element's outline closed, and its top line (a wall's profile) when it has one. */
export function ghostLines(r: PickGhostAnswer | null): number[][][] {
  const out: number[][][] = [];
  for (const e of r?.elements ?? []) {
    if (e.outline && e.outline.length > 1) out.push([...e.outline, e.outline[0]!]);
    if (e.top && e.top.length > 1) out.push(e.top);
  }
  return out;
}

/** The problems the answer names, once each. */
export const ghostProblems = (r: PickGhostAnswer | null): string[] => [...new Set((r?.elements ?? []).flatMap((e) => e.problems ?? []))];

const COLOUR = 0x2f8f5b;

export function PickGhost3D({ canvas, scene, invalidate }: Overlay3DProps) {
  const hover = usePickHover((s) => s.id);
  const tool = useUi((s) => s.tool);
  const selected = useUi((s) => s.selected);
  const [ghost, setGhost] = useState<{ lines: number[][][]; problems: string[]; refused: string | null } | null>(null);
  // Asked again for each element under the cursor, the latest answer only.
  useEffect(() => {
    const g = pickGhostGesture();
    const node = hover ? useSession.getState().nodes.get(hover) : undefined;
    if (!g || !node || !g.types.includes(node.type)) { setGhost(null); return; }
    const q = g.hover3d!(node);
    if (!q) { setGhost(null); return; }
    let live = true;
    engine.call<PickGhostAnswer>('doc.query', { name: q.query, args: q.args }).then(
      (r) => { if (live) setGhost({ lines: ghostLines(r), problems: ghostProblems(r), refused: null }); },
      (e: unknown) => { if (live) setGhost({ lines: [], problems: [], refused: e instanceof Error ? e.message : String(e) }); },
    );
    return () => { live = false; };
  }, [hover, tool, selected]);
  useEffect(() => {
    const s = scene?.current;
    if (!s || !ghost?.lines.length) return;
    const g = new THREE.Group();
    g.name = 'pick-ghost';
    const mat = new THREE.LineBasicMaterial({ color: COLOUR, depthTest: false, transparent: true, opacity: 0.95 });
    for (const l of ghost.lines) {
      const geo = new THREE.BufferGeometry();
      geo.setAttribute('position', new THREE.Float32BufferAttribute(l.flatMap((p) => [p[0] ?? 0, p[1] ?? 0, p[2] ?? 0]), 3));
      const line = new THREE.Line(geo, mat);
      line.raycast = () => undefined;
      line.renderOrder = 10;
      g.add(line);
    }
    s.add(g);
    const host = canvas.current;
    if (host) host.dataset.pickGhost = String(ghost.lines.length);
    invalidate?.current?.();
    return () => {
      s.remove(g);
      g.traverse((o) => { if (o instanceof THREE.Line) o.geometry.dispose(); });
      mat.dispose();
      if (host) delete host.dataset.pickGhost;
      invalidate?.current?.();
    };
  }, [ghost, scene, canvas, invalidate]);
  const said = ghost?.refused ?? (ghost?.problems.length ? ghost.problems.join(' ') : null);
  return said ? <div className="pick-ghost-note small" data-testid="pick-ghost-note" role="status">{said}</div> : null;
}
