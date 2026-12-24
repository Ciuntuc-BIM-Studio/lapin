/**
 * View → Panorama and video (docs/plan-render.md, S7): a 360° panorama of the 3D view from where the camera stands (six faces
 * joined into one equirectangular picture with the GPano metadata), and a video of it frame by frame, along a camera path of
 * keys (Catmull-Rom between them) or the sun's time-lapse, as an MP4 (H.264, the browser's encoder) or numbered PNG pictures.
 * Rendered by path tracing (through the still image machinery) or live (the view as drawn). Kept on this computer; what is
 * made is listed in the render queue.
 */

import { useState } from 'react';
import { Camera, Plus, Trash2, X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { DecimalInput } from '../../shell/DecimalInput';
import { notify, useUi } from '../../app/store';
import { useRenderProfile } from '../../viewport/render3d';
import { useRenderSettings } from '../../viewport/renderMode';
import { setMovie, setPath, useMovie, usePaths } from '../../viewport/movieSettings';
import { currentShot, framesOf, goToShot, keyOfView, makePanorama, makeVideo, movieRunning, stopMovie, type Progress, type VideoJob } from '../../viewport/movieRun';
import { durationOf } from '../../viewport/cameraPath';
import { duration } from '../../viewport/renderQueue';

const SAMPLES = [16, 32, 64, 128, 256, 512] as const;

export function RenderMovieDialog() {
  const st = useMovie();
  const profile = useRenderProfile((s) => s.profile);
  const view3dId = useUi((s) => s.view3dId);
  const denoise = useRenderSettings((s) => s.denoise);
  const paths = usePaths((s) => s.paths);
  const [busy, setBusy] = useState(false);
  const [progress, setProgress] = useState<Progress | null>(null);
  const close = () => useUi.setState({ dialog: null });
  const viewKey = view3dId ?? '3d';
  const keys = paths[viewKey] ?? [];
  const noRender = profile === 'drawing' || profile === 'diagram';
  const el = document.querySelector('[data-testid="view3d"]') as HTMLElement | null;
  const aspect = el && el.clientWidth > 0 ? el.clientHeight / el.clientWidth : 9 / 16;

  const videoJob = (): VideoJob | null => {
    const common = { engine: st.engine, width: st.videoWidth, aspect, fps: st.fps, samples: st.samples, denoise, format: st.videoFormat } as const;
    if (st.track === 'sun') return { ...common, track: { kind: 'sun', sun: st.sun, seconds: st.sunSeconds, shot: currentShot() } };
    if (keys.length < 2) { notify('Add at least two keys to the path.'); return null; }
    return { ...common, track: { kind: 'path', keys } };
  };
  const frames = (() => {
    if (st.track === 'sun') return Math.round(st.sunSeconds * st.fps) + 1;
    return keys.length < 2 ? 0 : framesOf({ track: { kind: 'path', keys }, fps: st.fps } as VideoJob);
  })();

  const run = async (what: 'panorama' | 'video') => {
    const job = what === 'video' ? videoJob() : null;
    if (what === 'video' && !job) return;
    setBusy(true); setProgress(null);
    try {
      if (job) await makeVideo(job, setProgress);
      else await makePanorama({ engine: st.engine, width: st.panoramaWidth, format: st.panoramaFormat, samples: st.samples, denoise }, setProgress);
    } finally { setBusy(false); setProgress(null); }
  };
  const running = busy || movieRunning.value;
  const addKey = () => {
    const last = keys[keys.length - 1];
    setPath(viewKey, [...keys, keyOfView(last ? last.time + 3 : 0)]);
  };
  const patchKey = (i: number, time: number) => setPath(viewKey, keys.map((k, n) => (n === i ? { ...k, time } : k)));
  const seconds = st.track === 'sun' ? st.sunSeconds : durationOf(keys);
  const perFrame = st.engine === 'live' ? 0.3 : (st.samples * st.videoWidth * st.videoWidth * aspect) / 8_900_000 + 1;
  const sunField = (side: 'from' | 'to') => (
    <span className="row">
      <input type="date" value={st.sun[side].date} disabled={running} onChange={(e) => setMovie({ sun: { ...st.sun, [side]: { ...st.sun[side], date: e.target.value } } })} aria-label={side === 'from' ? 'From' : 'To'} />
      <DecimalInput min={0} max={24} value={st.sun[side].hour} disabled={running} onValue={(n) => setMovie({ sun: { ...st.sun, [side]: { ...st.sun[side], hour: n } } })} aria-label="Hour" style={{ width: 64 }} />
      <span className="muted small">h</span>
    </span>
  );
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog render-dialog" role="dialog" aria-label="Panorama and video" data-testid="render-movie-dialog" style={{ width: 560, maxWidth: '96vw' }} onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Panorama and video</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {noRender && <p className="muted small">Rendering needs the medium or realistic view: View → Display quality.</p>}
          <div className="row" role="tablist" style={{ gap: 6, marginBottom: 8 }}>
            <button type="button" role="tab" className="btn" aria-selected={st.tab === 'panorama'} aria-pressed={st.tab === 'panorama'} disabled={running} onClick={() => setMovie({ tab: 'panorama' })} data-testid="movie-tab-panorama">Panorama</button>
            <button type="button" role="tab" className="btn" aria-selected={st.tab === 'video'} aria-pressed={st.tab === 'video'} disabled={running} onClick={() => setMovie({ tab: 'video' })} data-testid="movie-tab-video">Video</button>
          </div>
          <dl className="fields">
            <dt title="Path tracing renders each picture as the Render view does; the live view draws it as the window shows it, much faster">Made by</dt>
            <dd className="row">
              <select value={st.engine} disabled={running} onChange={(e) => setMovie({ engine: e.target.value as 'trace' | 'live' })} aria-label="Made by">
                <option value="trace">Path tracing</option>
                <option value="live">The live view</option>
              </select>
              {st.engine === 'trace' && <select value={st.samples} disabled={running} onChange={(e) => setMovie({ samples: Number(e.target.value) })} aria-label="Samples">
                {[...new Set([...SAMPLES, st.samples])].sort((a, b) => a - b).map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
              </select>}
            </dd>
            {st.tab === 'panorama' && <>
              <dt>Size</dt>
              <dd className="row">
                <select value={st.panoramaWidth} disabled={running} onChange={(e) => setMovie({ panoramaWidth: Number(e.target.value) as 4096 | 8192 })} aria-label="Size">
                  <option value={4096} data-no-i18n>4096 × 2048</option>
                  <option value={8192} data-no-i18n>8192 × 4096</option>
                </select>
                {st.engine === 'live' && <span className="muted small">The live view's faces are as large as the window.</span>}
              </dd>
              <dt>File</dt>
              <dd><select value={st.panoramaFormat} disabled={running} onChange={(e) => setMovie({ panoramaFormat: e.target.value as 'jpeg' | 'png8' })} aria-label="File">
                <option value="jpeg">JPEG</option>
                <option value="png8">PNG, 8 bit</option>
              </select></dd>
            </>}
            {st.tab === 'video' && <>
              <dt title="What moves: the camera along its keys, or the sun over a day or a season with the camera still">Moves</dt>
              <dd><select value={st.track} disabled={running} onChange={(e) => setMovie({ track: e.target.value as 'path' | 'sun' })} aria-label="Moves">
                <option value="path">Camera path</option>
                <option value="sun">Sun time-lapse</option>
              </select></dd>
              <dt>Size</dt>
              <dd className="row">
                <select value={st.videoWidth} disabled={running} onChange={(e) => setMovie({ videoWidth: Number(e.target.value) as 1280 | 1920 | 3840 })} aria-label="Size">
                  <option value={1280}>720p</option>
                  <option value={1920}>1080p</option>
                  <option value={3840}>4K</option>
                </select>
                <select value={st.fps} disabled={running} onChange={(e) => setMovie({ fps: Number(e.target.value) as 24 | 30 | 60 })} aria-label="Frames a second">
                  {[24, 30, 60].map((f) => <option key={f} value={f} data-no-i18n>{`${f} fps`}</option>)}
                </select>
              </dd>
              <dt>File</dt>
              <dd><select value={st.videoFormat} disabled={running} onChange={(e) => setMovie({ videoFormat: e.target.value as 'mp4' | 'png' })} aria-label="File">
                <option value="mp4">MP4 (H.264)</option>
                <option value="png">Numbered PNG pictures</option>
              </select></dd>
              {st.track === 'sun' && <>
                <dt>From</dt><dd>{sunField('from')}</dd>
                <dt>To</dt><dd>{sunField('to')}</dd>
                <dt>Length</dt>
                <dd className="row"><input type="number" min={1} max={600} step={1} value={st.sunSeconds} disabled={running} onChange={(e) => setMovie({ sunSeconds: Number(e.target.value) })} aria-label="Seconds" style={{ width: 72 }} /><span className="muted small">s</span></dd>
              </>}
            </>}
          </dl>
          {st.tab === 'video' && st.track === 'path' && (
            <div style={{ marginTop: 8 }} data-testid="movie-keys">
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <b className="eyebrow">Keys</b>
                <span className="row" style={{ gap: 6 }}>
                  <button type="button" className="btn" disabled={running} onClick={addKey} data-testid="movie-add-key"><Plus size={13} /> Add a key from the view</button>
                  {keys.length > 0 && <button type="button" className="btn" disabled={running} onClick={() => setPath(viewKey, [])}>Clear</button>}
                </span>
              </div>
              {keys.length === 0 && <p className="muted small">Put the 3D view where the video begins and add a key; move it, add the next, and so on. The camera flies a smooth path through them.</p>}
              {keys.map((k, i) => (
                <div key={i} className="row" style={{ gap: 6, marginTop: 4 }}>
                  <span className="num muted" style={{ width: 20 }} data-no-i18n>{i + 1}</span>
                  <DecimalInput min={0} value={k.time} disabled={running} onValue={(n) => patchKey(i, n)} aria-label="Time" style={{ width: 72 }} />
                  <span className="muted small">s</span>
                  <span className="grow" />
                  <button type="button" className="icon" title="Go to this key" aria-label="Go to this key" disabled={running} onClick={() => goToShot(k)}><Camera size={14} /></button>
                  <button type="button" className="icon" title="Remove this key" aria-label="Remove this key" disabled={running} onClick={() => setPath(viewKey, keys.filter((_, n) => n !== i))}><Trash2 size={14} /></button>
                </div>
              ))}
            </div>
          )}
          {st.tab === 'video' && frames > 0 && <p className="muted small" data-testid="movie-estimate"><span data-no-i18n>{`${frames} × · ${seconds.toFixed(1)} s · ~ ${duration(frames * perFrame)}`}</span></p>}
          {st.tab === 'panorama' && <p className="muted small">The panorama is taken from where the 3D camera stands, the middle of the picture on the way it looks. The file carries the metadata viewers need to show it as a sphere.</p>}
          {progress && <div style={{ marginTop: 8 }} data-testid="movie-progress">
            <progress value={progress.done} max={Math.max(1, progress.total)} style={{ width: '100%' }} />
            <span className="muted small" data-no-i18n>{`${progress.done} / ${progress.total}`}</span>
          </div>}
        </div>
        <DialogFooter>
          <span className="grow" />
          {running
            ? <button type="button" className="btn" onClick={stopMovie} data-testid="movie-stop">Stop</button>
            : <button type="button" className="btn primary" disabled={noRender} onClick={() => void run(st.tab)} data-testid="movie-run">{st.tab === 'panorama' ? 'Render panorama' : 'Render video'}</button>}
          <button type="button" className="btn" onClick={close}>Close</button>
        </DialogFooter>
      </div>
    </div>
  );
}

