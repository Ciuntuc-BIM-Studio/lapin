/**
 * Ports first (forum topic 451, item 2): while a run is drawn or its end dragged, every port that can take one more run is a
 * snap that wins over walls, edges and faces within reach, in plans and in 3D, taken even where a wall stands in front of it.
 * The ports come from the engine's network (every system's, so a box of another system is reached too), asked again as the
 * model changes; Port names (MEP) writes each port's key beside it in 3D.
 */

import { create } from 'zustand';
import { useSession } from '../../engine/session';
import type { PriorityPoint, Vec2 } from '../../platform/module';
import { available, networkQuery, type NetworkSystem } from './network';

/** A port as a snap: where it is in the model, the node it is on and its key, and the name its marker shows. */
export interface PortPoint extends PriorityPoint {
  nodeId: string;
  port: string;
  /** Its service ("*": any). */
  service: string;
  /** Whether it can take one more run (free, or a box's that takes several). */
  open: boolean;
}

/** Every port of the network, each once (a pair's second port left out: the pair is one), open or not. */
export function portsOf(net: readonly NetworkSystem[] | null | undefined): PortPoint[] {
  const out: PortPoint[] = [];
  const seen = new Set<string>();
  for (const s of net ?? []) for (const n of s.nodes) {
    const pairs = new Set<string>();
    for (const p of n.ports) {
      const id = `${n.id}:${p.key}`;
      if (seen.has(id) || pairs.has(p.key)) continue;
      seen.add(id);
      if (p.pair) pairs.add(p.pair);
      out.push({ nodeId: n.id, port: p.key, at: { x: p.at[0], y: p.at[1], z: p.at[2] ?? 0 }, label: `${n.name} · ${p.key}`, storeyId: n.storeyId, service: p.service, open: available(p) });
    }
  }
  return out;
}

/**
 * What a run's end at a point is on when it was snapped to a port: the port there (within 1 mm in plan); of several at that
 * place (a box's top and bottom ports, one above the other), the one nearest `z` when the click's height is known, else the
 * node alone (the engine takes its port). Null when no port is there.
 */
export function portEndAt(ports: readonly PortPoint[], p: Vec2, z?: number | null): { nodeId: string; port?: string } | null {
  const here = ports.filter((q) => q.open && Math.hypot(q.at.x - p.x, q.at.y - p.y) < 1e-3);
  if (here.length === 0) return null;
  if (here.length === 1) return { nodeId: here[0].nodeId, port: here[0].port };
  if (z != null && Number.isFinite(z)) {
    const best = [...here].sort((a, b) => Math.abs(a.at.z - z) - Math.abs(b.at.z - z))[0];
    if (Math.abs(best.at.z - z) < 1e-3) return { nodeId: best.nodeId, port: best.port };
  }
  return here.every((q) => q.nodeId === here[0].nodeId) ? { nodeId: here[0].nodeId } : { nodeId: here[0].nodeId, port: here[0].port };
}

/** The port nearest `p` in plan within `tol` (m), or null: where a dragged run end goes. */
export function portWithin(ports: readonly PortPoint[], p: Vec2, tol: number): PortPoint | null {
  let best: PortPoint | null = null, bd = tol;
  for (const q of ports) {
    const d = Math.hypot(q.at.x - p.x, q.at.y - p.y);
    if (d < bd - 1e-9) { bd = d; best = q; }
  }
  return best;
}

/** The ports as last asked, and the model's version they were asked at. */
const usePortCache = create<{ version: number; ports: PortPoint[] }>(() => ({ version: -1, ports: [] }));
let asking = -1;

/** The ports now (the last answer while a fresh one is asked, as the model changes). */
export function portPoints(): readonly PortPoint[] {
  const version = useSession.getState().version;
  const cache = usePortCache.getState();
  if (cache.version !== version && asking !== version) {
    asking = version;
    void networkQuery().then((net) => {
      if (asking === version) asking = -1;
      usePortCache.setState({ version, ports: portsOf(net) });
    }).catch(() => { if (asking === version) asking = -1; });
  }
  return cache.ports;
}

/** The ports a run's end may snap to: those that take one more run, of its service when it is known. */
export const openPortPoints = (service?: string | null): readonly PortPoint[] =>
  portPoints().filter((p) => p.open && (!service || p.service === service || p.service === '*'));

/** The ports, read in a component (drawn again when a fresh answer comes). */
export function usePortPoints(on: boolean): readonly PortPoint[] {
  useSession((s) => (on ? s.version : 0));
  const ports = usePortCache((s) => s.ports);
  if (on) portPoints();
  return on ? ports : NONE;
}
const NONE: PortPoint[] = [];
