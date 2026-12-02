/**
 * View → Render queue (docs/plan-render.md, S5): the saved 3D views ticked, each with its own size, quality and file, rendered
 * one after another into a folder, the time estimated from this computer's last picture. One that fails is marked and the
 * queue goes on; run again, it takes up where it was. Kept on this computer.
 */

import { useEffect } from 'react';
import { X } from 'lucide-react';
import { backdropClose } from '../../shell/Dialog';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { useRenderProfile } from '../../viewport/render3d';
import { DEFAULT_RATE, duration, estimateSeconds, patchItem, QUALITIES, QUALITY_SAMPLES, totalSeconds, useRenderQueue, type Quality } from '../../viewport/renderQueue';
import { refreshQueue, runRenderQueue, stopQueue } from '../../viewport/renderQueueRun';
import type { StillFormat } from '../../viewport/stillImage';

const QUALITY_LABEL: Record<Quality, string> = {
  draft: `Draft quality (${QUALITY_SAMPLES.draft} samples)`,
  normal: `Normal quality (${QUALITY_SAMPLES.normal} samples)`,
  high: `High quality (${QUALITY_SAMPLES.high} samples)`,
};
const FORMAT_LABEL: Record<StillFormat, string> = { png8: 'PNG, 8 bit', png16: 'PNG, 16 bit', jpeg: 'JPEG' };
const SIZES: [string, number, number][] = [['1080p', 1920, 1080], ['4K', 3840, 2160], ['8K', 7680, 4320]];

export function RenderQueueDialog() {
  const { items, running, rate, index } = useRenderQueue();
  const nodes = useSession((s) => s.nodes);
  const profile = useRenderProfile((s) => s.profile);
  const close = () => useUi.setState({ dialog: null });
  // The project's saved 3D views, listed as they are now.
  useEffect(() => { refreshQueue(); }, [nodes]);
  const speed = rate || DEFAULT_RATE;
  const ticked = items.filter((i) => i.on && i.status !== 'done').length;
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog render-dialog" role="dialog" aria-label="Render queue" data-testid="render-queue-dialog" style={{ width: 760, maxWidth: '96vw' }} onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Render queue</span><button type="button" className="icon" onClick={close} title="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {(profile === 'drawing' || profile === 'diagram') && <p className="muted small">Rendering needs the medium or realistic view: View → Display quality.</p>}
          <p className="muted small">Tick the saved 3D views to render, each with its own size and quality. They are rendered one after another and saved with the project, the view, the date and the sun written in each file.</p>
          <div role="table" className="render-queue" style={{ display: 'grid', gridTemplateColumns: 'auto minmax(120px, 1fr) 170px 170px 130px 84px', gap: '4px 8px', alignItems: 'center', marginTop: 8 }}>
            <span /><b className="eyebrow">View</b><b className="eyebrow">Size</b><b className="eyebrow">Quality</b><b className="eyebrow">File</b><b className="eyebrow">Time</b>
            {items.map((it, n) => {
              if (it.kind === 'panorama' || it.kind === 'video') {
                // Made in View → Panorama and video: listed with what it was saved as.
                return (
                  <div key={`${it.kind}-${n}`} role="row" style={{ display: 'contents' }} data-testid="render-queue-movie">
                    <span />
                    <span style={{ gridColumn: '2 / 5', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={it.error ?? it.file ?? it.name}><span>{it.kind === 'panorama' ? 'Panorama' : 'Video'}</span> <span data-no-i18n>{`${it.name.replace(/^(Panorama|Video) /, '')} · ${it.width} × ${it.height}${it.file ? ` · ${it.file}` : ''}`}</span></span>
                    <span />
                    <span className={`num ${it.status === 'error' ? 'danger' : 'muted'}`} title={it.error}>{it.status === 'error' ? 'Failed' : 'Done'}</span>
                  </div>
                );
              }
              const preset = SIZES.find(([, w, h]) => w === it.width && h === it.height)?.[0] ?? 'custom';
              const status = it.status === 'running' ? 'Rendering…' : it.status === 'done' ? 'Done' : it.status === 'error' ? 'Failed' : '';
              return (
                <div key={it.viewId ?? '3d'} role="row" style={{ display: 'contents' }}>
                  <input type="checkbox" checked={it.on} disabled={running} onChange={(e) => patchItem(n, { on: e.target.checked, status: it.status === 'done' ? 'waiting' : it.status })} aria-label="Render this view" />
                  <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={it.error ?? it.file ?? it.name} data-no-i18n>{it.name}</span>
                  <span className="row" style={{ gap: 4 }}>
                    <select value={preset} disabled={running} aria-label="Size" onChange={(e) => { const s = SIZES.find(([k]) => k === e.target.value); if (s) patchItem(n, { width: s[1], height: s[2], status: it.status === 'done' ? 'waiting' : it.status }); }}>
                      {SIZES.map(([k]) => <option key={k} value={k} data-no-i18n>{k}</option>)}
                      <option value="custom">Custom</option>
                    </select>
                    {preset === 'custom' && <>
                      <input type="number" min={16} max={16384} step={2} value={it.width} disabled={running} onChange={(e) => patchItem(n, { width: Number(e.target.value) })} aria-label="Width" style={{ width: 58 }} />
                      <input type="number" min={16} max={16384} step={2} value={it.height} disabled={running} onChange={(e) => patchItem(n, { height: Number(e.target.value) })} aria-label="Height" style={{ width: 58 }} />
                    </>}
                  </span>
                  <select value={it.quality} disabled={running} aria-label="Quality" onChange={(e) => patchItem(n, { quality: e.target.value as Quality, status: it.status === 'done' ? 'waiting' : it.status })}>
                    {QUALITIES.map((q) => <option key={q} value={q}>{QUALITY_LABEL[q]}</option>)}
                  </select>
                  <select value={it.format} disabled={running} aria-label="File" onChange={(e) => patchItem(n, { format: e.target.value as StillFormat })}>
                    {(Object.keys(FORMAT_LABEL) as StillFormat[]).map((f) => <option key={f} value={f}>{FORMAT_LABEL[f]}</option>)}
                  </select>
                  <span className={`num ${it.status === 'error' ? 'danger' : 'muted'}`} title={it.error}>
                    {status ? <span>{status}</span> : <span data-no-i18n>{`~ ${duration(estimateSeconds(it, speed))}`}</span>}
                  </span>
                  {index === n && running && <span style={{ gridColumn: '1 / -1' }} className="muted small">Rendering this view…</span>}
                </div>
              );
            })}
          </div>
          {items.length === 0 && <p className="muted small">This project has no 3D views yet.</p>}
          <p className="muted small" style={{ marginTop: 10 }}>Large pictures are rendered in pieces and joined. The time is estimated from the last picture this computer made. The pictures go into a folder you choose, named after the project, the view and the size.</p>
        </div>
        <footer className="dialog-foot">
          <span className="muted small" data-testid="render-queue-total">{ticked > 0 ? <span data-no-i18n>{`${ticked} × · ~ ${duration(totalSeconds(items, speed))}`}</span> : <span>Nothing is ticked.</span>}</span>
          <span className="grow" />
          {running
            ? <button type="button" className="btn" onClick={stopQueue}>Stop</button>
            : <button type="button" className="btn primary" disabled={ticked === 0 || profile === 'drawing' || profile === 'diagram'} onClick={() => void runRenderQueue()} data-testid="render-queue-run">Render</button>}
          <button type="button" className="btn" onClick={close}>Close</button>
        </footer>
      </div>
    </div>
  );
}
