/**
 * The daylight study shown in 3D (docs/plan-visualisation.md §5): its cells as small squares laid on their faces (a room's on its
 * working plane), coloured by Ladybug's legend or pass and fail, put in the view's scene (they take no ray: picking still finds the
 * model), and the legend over the canvas.
 */

import { useEffect, useState } from 'react';
import * as THREE from 'three';
import type { Overlay3DProps } from '../../platform/module';
import { useSession } from '../../engine/session';
import { cellColour, legendRows, loadShown, MODE_LABEL, useDaylight, type ResultsDto } from './daylight';
import { Docked } from '../../shell/OverlayDock';

/** The cells as one instanced mesh of squares, each 90 % of the grid, a hair off its face. */
export function cellsMesh(r: ResultsDto): THREE.InstancedMesh {
  const n = r.values?.length ?? 0;
  const g = (r.grid ?? 0.25) * 0.9;
  const geometry = new THREE.PlaneGeometry(g, g);
  const material = new THREE.MeshBasicMaterial({ side: THREE.DoubleSide, toneMapped: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 });
  const mesh = new THREE.InstancedMesh(geometry, material, n);
  const m = new THREE.Matrix4(), q = new THREE.Quaternion(), p = new THREE.Vector3(), nn = new THREE.Vector3(), one = new THREE.Vector3(1, 1, 1), z = new THREE.Vector3(0, 0, 1);
  const c = new THREE.Color();
  for (let i = 0; i < n; i++) {
    nn.set(r.normals![3 * i]!, r.normals![3 * i + 1]!, r.normals![3 * i + 2]!).normalize();
    p.set(r.positions![3 * i]!, r.positions![3 * i + 1]!, r.positions![3 * i + 2]!).addScaledVector(nn, 0.005);
    q.setFromUnitVectors(z, nn);
    m.compose(p, q, one);
    mesh.setMatrixAt(i, m);
    const [cr, cg, cb] = cellColour(r, i);
    mesh.setColorAt(i, c.setRGB(cr / 255, cg / 255, cb / 255, THREE.SRGBColorSpace));
  }
  mesh.instanceMatrix.needsUpdate = true;
  if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
  mesh.raycast = () => undefined;
  mesh.renderOrder = 2;
  mesh.name = 'daylight-cells';
  return mesh;
}

export function Daylight3D({ canvas, scene, invalidate }: Overlay3DProps) {
  const data = useDaylight((s) => s.data);
  const shown = useDaylight((s) => s.shown);
  const nodes = useSession((s) => s.nodes);
  // The study's cells again after an edit (a run, an undo, its settings changed: out of date).
  useEffect(() => { if (shown) void loadShown(); }, [shown, nodes]);
  const [ready, setReady] = useState(false);
  useEffect(() => {
    if (ready) return;
    let frame = 0;
    const look = () => { if (scene?.current) setReady(true); else frame = requestAnimationFrame(look); };
    look();
    return () => cancelAnimationFrame(frame);
  }, [scene, ready]);
  useEffect(() => {
    const s = scene?.current;
    if (!ready || !s || !data?.values?.length) return;
    const mesh = cellsMesh(data);
    s.add(mesh);
    const host = canvas.current;
    if (host) host.dataset.daylightCells = String(data.values.length);
    invalidate?.current?.();
    return () => {
      s.remove(mesh);
      if (host) delete host.dataset.daylightCells;
      mesh.geometry.dispose();
      (mesh.material as THREE.Material).dispose();
      invalidate?.current?.();
    };
  }, [ready, canvas, scene, invalidate, data]);
  if (!data?.values?.length) return null;
  const rows = legendRows(data);
  const mode = data.ranWith?.mode ?? data.settings.mode;
  return (
    <Docked at="bl" order={1}>
      <div className="daylight-legend" data-testid="daylight-legend">
        <div className="daylight-legend-title"><b data-no-i18n>{data.name}</b> · <span>{MODE_LABEL[mode]}</span>{data.stale && <span className="error-text"> · <span>out of date</span></span>}</div>
        {rows.map((r) => (
          <div key={r.label} className="daylight-legend-row">
            <span className="daylight-swatch" style={{ background: `rgb(${r.colour.join(',')})` }} />
            <span data-no-i18n={r.label.includes('–') || r.label.startsWith('≥') ? true : undefined}>{r.label}</span>
          </div>
        ))}
        <div className="muted small">Indicative, not a compliance check</div>
      </div>
    </Docked>
  );
}
