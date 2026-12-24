import { useEffect, useState } from 'react';
import { Download, X } from 'lucide-react';
import { useSession } from '../engine/session';
import { exportPerfLog } from './perfExport';
import { perfSource, setPerfStatus, usePerfStatus, type PerfSnapshot } from './perfStats';
import { Docked } from '../shell/OverlayDock';

const ms = (x: number | undefined | null) => (x === undefined || x === null || !Number.isFinite(x) ? '–' : x.toFixed(1));
const n = (x: number) => (x >= 1e6 ? `${(x / 1e6).toFixed(2)} M` : x >= 1e4 ? `${(x / 1e3).toFixed(1)} k` : String(x));

/**
 * What GPU ms is (forum topic 391, post 11: 53–59 ms on either chip of a laptop whose frame was held back by its CPU). The timer
 * query (perfProbe.ts) brackets the frame's drawing; the graphics chip's clock runs from its first command to its last, waiting
 * for the commands in between included. Under ANGLE (Direct3D 11 on Windows, Metal on the Mac) those commands come from the GPU
 * process, which translates each draw first, so a frame of many draws reads about as long as it takes to send them.
 */
export const GPU_MS_NOTE = 'The graphics chip\'s time from the first to the last command of a frame (EXT_disjoint_timer_query_webgl2), the time it waits for the commands included. When the frame has many draw calls (ANGLE translates each of them first), it reads close to CPU ms; it is the chip\'s own work only when it is well below CPU ms.';

/**
 * The 3D view's performance status (View → Display quality → Performance status): frames a second, the time between frames and
 * the main thread's and the graphics chip's time to draw one, what was drawn. Reads the view's sampler twice a second; nothing
 * runs while it is off (Viewport3D makes the sampler only while it is on).
 */
export function PerformanceHud() {
  const on = usePerfStatus((s) => s.on);
  const version = useSession((s) => s.info?.engineVersion) ?? '';
  const [snap, setSnap] = useState<PerfSnapshot | null>(null);
  useEffect(() => {
    if (!on) { setSnap(null); return; }
    const read = () => setSnap(perfSource()?.snapshot() ?? null);
    read();
    const t = setInterval(read, 500);
    return () => clearInterval(t);
  }, [on]);
  if (!on) return null;
  const row = (label: string, value: string, key = label) => <div key={key} className="perf-row"><span>{label}</span><b>{value}</b></div>;
  const gpuNa = snap && !snap.gpuTimer;
  return (
    <Docked at="bl" order={1} low>
    <div data-overlay="perf-hud" className="perf-hud" data-testid="perf-hud">
      <div className="perf-head">
        <span className="panel-title">Performance status</span>
        <button type="button" className="icon" onClick={() => setPerfStatus(false)} title="Close" aria-label="Close"><X size={12} /></button>
      </div>
      <div className="perf-grid" data-no-i18n>
        {row('FPS', snap?.fps ? snap.fps.toFixed(0) : '–')}
        {row('Frame ms', `${ms(snap?.frame?.avg)} / p95 ${ms(snap?.frame?.p95)}`)}
        {row('CPU ms', `${ms(snap?.cpu?.avg)} / p95 ${ms(snap?.cpu?.p95)}`)}
        <div className="perf-row" title={gpuNa ? 'n/a: this webview does not offer the GPU timer (EXT_disjoint_timer_query_webgl2).' : GPU_MS_NOTE}>
          <span>GPU ms</span><b>{gpuNa ? 'n/a' : `${ms(snap?.gpu?.avg)} / p95 ${ms(snap?.gpu?.p95)}`}</b>
        </div>
        {row('Draw calls', n(snap?.counts.calls ?? 0))}
        {row('Triangles', n(snap?.counts.triangles ?? 0))}
        {row('Lines', n(snap?.counts.lines ?? 0))}
        {row('Points', n(snap?.counts.points ?? 0))}
        {row('Geometries', n(snap?.counts.geometries ?? 0))}
        {row('Textures', n(snap?.counts.textures ?? 0))}
        {row('Elements', `${n(snap?.elements ?? 0)} (${n(snap?.merged ?? 0)} merged, ${n(snap?.instanced ?? 0)} inst.)`)}
        {/* The page's heap and the long frames (forum topic 391, decision 4251): a collector's pauses show as long frames spent
            outside the drawing, which CPU ms does not count. */}
        <div className="perf-row" title="Frames over 100 ms in the last 120, and how many of them were mostly spent outside the drawing (other work on the page's thread, garbage collection among it).">
          <span>Long frames</span><b>{snap?.long ? `${snap.long.long} (${snap.long.outside} outside)` : '–'}</b>
        </div>
        {snap?.heapMb != null && row('JS heap', `${snap.heapMb.toFixed(0)} MB`)}
      </div>
      <button type="button" className="btn small" onClick={() => void exportPerfLog(version)}><Download size={12} /> Export performance log</button>
    </div>
    </Docked>
  );
}
