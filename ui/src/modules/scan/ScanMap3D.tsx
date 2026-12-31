/**
 * One element's colour map against the scan (docs/plan-scan-to-bim.md, S0): its scanned points drawn in the 3D view, each
 * coloured by its signed distance to the element (green within the tolerance, orange to red outside, blue inside, clamped at
 * three tolerances), over the model so the points inside the element show too. Screen only: they take no ray. The card over
 * the view says what is shown, its scale, and Stop. The 3D host carries `data-scan-deviation` (the points drawn) while shown.
 */

import { Docked } from '../../shell/OverlayDock';
import { useEffect, useState } from 'react';
import * as THREE from 'three';
import { Square } from 'lucide-react';
import type { Overlay3DProps } from '../../platform/module';
import { useUi } from '../../app/store';
import { deviationColour, formatMm, legendRows, stopMap, useScan, type DeviationMap } from './scan';

/** The map's points as one THREE.Points, placed at its origin. */
export function mapPoints(m: DeviationMap): THREE.Points {
  const n = Math.min(m.count, Math.floor(m.positions.length / 3), m.distances.length);
  const colours = new Float32Array(n * 3);
  const c = new THREE.Color();
  for (let i = 0; i < n; i++) {
    const [r, g, b] = deviationColour(m.distances[i]!, m.tolerance);
    c.setRGB(r / 255, g / 255, b / 255, THREE.SRGBColorSpace);
    colours[3 * i] = c.r; colours[3 * i + 1] = c.g; colours[3 * i + 2] = c.b;
  }
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(m.positions.subarray(0, n * 3), 3));
  geometry.setAttribute('color', new THREE.BufferAttribute(colours, 3));
  geometry.computeBoundingSphere();
  const material = new THREE.PointsMaterial({ size: 3, sizeAttenuation: false, vertexColors: true, depthTest: false, depthWrite: false, toneMapped: false });
  const points = new THREE.Points(geometry, material);
  points.position.set(m.origin[0], m.origin[1], m.origin[2]);
  points.raycast = () => undefined;
  points.renderOrder = 5;
  points.frustumCulled = false;
  points.name = 'scan-deviation';
  return points;
}

export function ScanMap3D({ canvas, scene, invalidate }: Overlay3DProps) {
  const map = useScan((s) => s.map);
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
    if (!ready || !s || !map || map.count === 0) return;
    const points = mapPoints(map);
    s.add(points);
    const host = canvas.current;
    if (host) host.dataset.scanDeviation = String(map.count);
    invalidate?.current?.();
    return () => {
      s.remove(points);
      if (host) delete host.dataset.scanDeviation;
      points.geometry.dispose();
      (points.material as THREE.Material).dispose();
      invalidate?.current?.();
    };
  }, [ready, canvas, scene, invalidate, map]);
  return null;
}

/** Over the model view while a colour map is shown: the element, the tolerance, the scale, Stop. */
export function ScanMapCard() {
  const map = useScan((s) => s.map);
  const view = useUi((s) => s.view);
  if (!map || view !== '3d') return null;
  return (
    <Docked at="bl" order={4}>
      <div data-overlay="scan-card" className="sel-card scan-card" role="region" aria-label="Scan deviation" data-testid="scan-card">
        <div className="row between">
          <b>Scan deviation</b>
          <button type="button" className="btn mini" data-testid="scan-stop" title="Take the colour map off the view" onClick={stopMap}><Square size={11} /> Stop</button>
        </div>
        <div className="small"><b data-no-i18n>{map.name}</b></div>
        <div className="small"><span>Tolerance</span> <span data-no-i18n>{formatMm(map.tolerance)}</span></div>
        <div className="scan-bands">
          {legendRows(map.tolerance).map((r) => (
            <div key={r.label} className="row small scan-band"><span className="scan-swatch" style={{ background: `rgb(${r.colour.join(',')})` }} /><span data-no-i18n>{r.label}</span></div>
          ))}
        </div>
        <p className="muted small">Outside the element +, inside −</p>
        <p className="muted small"><span data-no-i18n>{map.total > map.count ? `${map.count.toLocaleString()} / ${map.total.toLocaleString()}` : map.count.toLocaleString()}</span> <span>points</span></p>
        {map.notes.map((n) => <p key={n} className="warn-text small">{n}</p>)}
      </div>
    </Docked>
  );
}
