/**
 * Port names in 3D (forum topic 451, item 6): with MEP → Port names on, each port of the model's nodes is marked in the 3D
 * views with its key beside it (a box's top, bottom, p1…), so the port a run should take can be read before it is drawn.
 * The nearest ones to the camera first, at most a few hundred, so a large installation stays readable and smooth.
 */

import type { Overlay3DProps } from '../../platform/module';
import { projector } from '../../viewport/scene3d';
import { useCameraWhile } from '../../viewport/camera';
import { useMep } from './prefs';
import { usePortPoints, type PortPoint } from './portSnaps';

const NO_SCENE = { current: null };

/** At most this many names at once. */
const MOST = 300;

/** The ports to name: those on the screen, the nearest to the camera first, at most `most`. */
export function portsToName(ports: readonly PortPoint[], project: (p: PortPoint['at']) => { x: number; y: number } | null, eye: { x: number; y: number; z: number }, size: { w: number; h: number }, most = MOST): { p: PortPoint; s: { x: number; y: number } }[] {
  const shown: { p: PortPoint; s: { x: number; y: number }; d: number }[] = [];
  for (const p of ports) {
    const s = project(p.at);
    if (!s || s.x < 0 || s.y < 0 || s.x > size.w || s.y > size.h) continue;
    shown.push({ p, s, d: Math.hypot(p.at.x - eye.x, p.at.y - eye.y, p.at.z - eye.z) });
  }
  return shown.sort((a, b) => a.d - b.d).slice(0, most).map(({ p, s }) => ({ p, s }));
}

export function PortNames3D({ camera, canvas }: Overlay3DProps) {
  const on = useMep((s) => s.portNames);
  useCameraWhile(on);
  const ports = usePortPoints(on);
  if (!on || !ports.length || !camera.current || !canvas.current) return null;
  const r = canvas.current.getBoundingClientRect();
  const project = projector({ camera, canvas, scene: NO_SCENE });
  const eye = camera.current.position;
  const named = portsToName(ports, project, { x: eye.x, y: eye.y, z: eye.z }, { w: r.width, h: r.height });
  return (
    <div className="mep-port-names" data-testid="mep-port-names" data-count={named.length}>
      {named.map(({ p, s }) => (
        <span key={`${p.nodeId}:${p.port}`} className={`mep-port-name${p.open ? '' : ' taken'}`} style={{ left: s.x, top: s.y }} title={p.label} data-no-i18n data-port={p.port}>{p.port}</span>
      ))}
    </div>
  );
}
