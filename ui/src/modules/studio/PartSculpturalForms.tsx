/**
 * Sculptural modelling & CNC forms for the Parts editor (docs/plan-parts-sculptural.md S1–S8):
 * Braid / Weave, Carve / Flute, Bas-Relief from image (with optional AI depth-map provider hook),
 * Deform (Bend / Twist / Taper), Flow along curve, 2D Image Trace to sketch, and CNC Check / Export / Tile / Slice.
 */

import { useState } from 'react';
import { notify } from '../../app/store';
import { engine, execute, useSession } from '../../engine/session';
import { depthProviders } from '../../platform/sculpturalProviders';
import type { PartTree } from './partTreeModel';

export type SculpturalPick = 'braid' | 'carve' | 'relief' | 'deform' | 'flow' | 'trace' | 'cnc';

function parseVal(raw: string, fallback: number): number | string {
  const s = raw.trim();
  if (!s) return fallback;
  if (s.startsWith('=')) return s;
  const n = Number(s);
  return Number.isFinite(n) ? n : fallback;
}

/** A number typed in a field: 0 stays 0 (a pin diameter of 0 means no pins); the fallback only for an empty or unreadable field. */
export function parseNum(raw: string, fallback: number): number {
  const s = raw.trim();
  if (!s) return fallback;
  const n = Number(s);
  return Number.isFinite(n) ? n : fallback;
}

/** An engine query with its refusal kept (the session's `query` answers null and drops the message): `{ error }` when it fails. */
async function ask<T>(name: string, args: Record<string, unknown>): Promise<{ value: T } | { error: string }> {
  try { return { value: await engine.call<T>('doc.query', { name, args }) }; }
  catch (e) { return { error: e instanceof Error ? e.message : String(e) }; }
}

function downloadBase64(base64: string, fileName: string, mime = 'application/octet-stream') {
  const bin = atob(base64);
  const bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  const blob = new Blob([bytes], { type: mime });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function downloadText(text: string, fileName: string, mime = 'text/plain') {
  const blob = new Blob([text], { type: mime });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function fileToBase64(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const r = new FileReader();
    r.onload = () => {
      const s = String(r.result ?? '');
      const idx = s.indexOf(',');
      resolve(idx >= 0 ? s.slice(idx + 1) : s);
    };
    r.onerror = () => reject(new Error('Could not read file.'));
    r.readAsDataURL(file);
  });
}

async function runCmd(cmd: string, args: Record<string, unknown>, okMsg: string, onDone: () => void) {
  const result = await execute(cmd, args);
  const err = useSession.getState().error;
  if (err) { notify(err); return; }
  // Null without an error: the same command still runs (execute said so), so this one did nothing yet.
  if (result === null) return;
  notify(okMsg);
  onDone();
}

export function SculpturalForm({ tree, kind, onDone }: { tree: PartTree; kind: SculpturalPick; onDone: () => void }) {
  if (kind === 'braid') return <BraidForm tree={tree} onDone={onDone} />;
  if (kind === 'carve') return <CarveForm tree={tree} onDone={onDone} />;
  if (kind === 'relief') return <ReliefForm tree={tree} onDone={onDone} />;
  if (kind === 'deform') return <DeformForm tree={tree} onDone={onDone} />;
  if (kind === 'flow') return <FlowForm tree={tree} onDone={onDone} />;
  if (kind === 'trace') return <TraceForm tree={tree} onDone={onDone} />;
  return <CncPanel tree={tree} onDone={onDone} />;
}

function BraidForm({ tree, onDone }: { tree: PartTree; onDone: () => void }) {
  const [pattern, setPattern] = useState<'rope' | 'flatBraid' | 'weave'>('flatBraid');
  const [strands, setStrands] = useState('3');
  const [pitch, setPitch] = useState('0.12');
  const [amplitude, setAmplitude] = useState('0.015');
  const [profile, setProfile] = useState<'circle' | 'ellipse' | 'rect'>('circle');
  const [width, setWidth] = useState('0.012');
  const [height, setHeight] = useState('0.012');
  const [hand, setHand] = useState<'Z' | 'S'>('Z');
  const [mergeStrands, setMergeStrands] = useState(true);
  // Empty: the one chord rule decides (Chords); a count makes the tube coarser or finer, the braid lighter or rounder.
  const [sides, setSides] = useState('');

  const submit = () => void runCmd('studio.addPartBraid', {
    partId: tree.id, pattern, strands: parseVal(strands, 3), pitch: parseVal(pitch, 0.12),
    amplitude: parseVal(amplitude, 0.015), profile, profileWidth: parseVal(width, 0.012),
    profileHeight: parseVal(height, 0.012), hand, mergeStrands,
    ...(sides.trim() ? { sides: parseVal(sides, 0) } : {}),
  }, 'Braid added to part.', onDone);

  return (
    <div className="part-sculpt-form" data-testid="part-form-braid">
      <div className="row"><label>Pattern</label>
        <select value={pattern} onChange={(e) => setPattern(e.target.value as 'rope' | 'flatBraid' | 'weave')}>
          <option value="rope">Twisted rope</option>
          <option value="flatBraid">Flat braid</option>
          <option value="weave">Basket weave</option>
        </select>
      </div>
      <div className="row"><label>Strands</label><input value={strands} onChange={(e) => setStrands(e.target.value)} /></div>
      <div className="row"><label>Pitch (m or =formula)</label><input value={pitch} onChange={(e) => setPitch(e.target.value)} /></div>
      <div className="row"><label>Amplitude (m)</label><input value={amplitude} onChange={(e) => setAmplitude(e.target.value)} /></div>
      <div className="row"><label>Profile</label>
        <select value={profile} onChange={(e) => setProfile(e.target.value as 'circle' | 'ellipse' | 'rect')}>
          <option value="circle">Circle</option>
          <option value="ellipse">Ellipse</option>
          <option value="rect">Rectangle</option>
        </select>
      </div>
      <div className="row"><label>Profile W / H (m)</label>
        <input value={width} onChange={(e) => setWidth(e.target.value)} style={{ width: 70 }} />
        <input value={height} onChange={(e) => setHeight(e.target.value)} style={{ width: 70 }} />
      </div>
      <div className="row"><label>Tube sides (empty: automatic)</label>
        <input value={sides} onChange={(e) => setSides(e.target.value)} style={{ width: 70 }} data-testid="part-braid-sides" />
      </div>
      <div className="row"><label>Hand</label>
        <select value={hand} onChange={(e) => setHand(e.target.value as 'Z' | 'S')}>
          <option value="Z">Z (right)</option>
          <option value="S">S (left)</option>
        </select>
      </div>
      <label className="check"><input type="checkbox" checked={mergeStrands} onChange={(e) => setMergeStrands(e.target.checked)} /> Merge strands into one solid</label>
      <div className="actions">
        <button type="button" className="btn small primary" onClick={submit}>Add braid</button>
        <button type="button" className="btn small" onClick={onDone}>Cancel</button>
      </div>
    </div>
  );
}

function CarveForm({ tree, onDone }: { tree: PartTree; onDone: () => void }) {
  const [cutter, setCutter] = useState<'vBit' | 'ballNose' | 'flat' | 'gouge'>('vBit');
  const [toolDiameter, setToolDiameter] = useState('0.012');
  const [vAngle, setVAngle] = useState('90');
  const [startDepth, setStartDepth] = useState('0.001');
  const [midDepth, setMidDepth] = useState('0.008');
  const [endDepth, setEndDepth] = useState('0.001');
  const [rampFraction, setRampFraction] = useState('0.2');
  const [mode, setMode] = useState<'cut' | 'join' | 'new'>('cut');

  const submit = () => void runCmd('studio.addPartCarve', {
    partId: tree.id, cutter, mode, toolDiameter: parseVal(toolDiameter, 0.012), vAngle: parseVal(vAngle, 90),
    startDepth: parseVal(startDepth, 0.001), midDepth: parseVal(midDepth, 0.008),
    endDepth: parseVal(endDepth, 0.001), rampFraction: parseVal(rampFraction, 0.2),
  }, 'Carved groove added.', onDone);

  return (
    <div className="part-sculpt-form" data-testid="part-form-carve">
      <div className="row"><label>Cutter</label>
        <select value={cutter} onChange={(e) => setCutter(e.target.value as 'vBit' | 'ballNose' | 'flat' | 'gouge')}>
          <option value="vBit">V-bit</option>
          <option value="ballNose">Ball-nose</option>
          <option value="flat">Flat endmill</option>
          <option value="gouge">Gouge / Cove</option>
        </select>
      </div>
      <div className="row"><label>Operation</label>
        <select value={mode} onChange={(e) => setMode(e.target.value as 'cut' | 'join' | 'new')}>
          <option value="cut">Cut (carve)</option>
          <option value="join">Join (raised bead)</option>
          <option value="new">New solid</option>
        </select>
      </div>
      <div className="row"><label>Tool diameter (m)</label><input value={toolDiameter} onChange={(e) => setToolDiameter(e.target.value)} /></div>
      {cutter === 'vBit' && <div className="row"><label>V angle (°)</label><input value={vAngle} onChange={(e) => setVAngle(e.target.value)} /></div>}
      <div className="row"><label>Depth Start / Mid / End (m)</label>
        <input value={startDepth} onChange={(e) => setStartDepth(e.target.value)} style={{ width: 52 }} />
        <input value={midDepth} onChange={(e) => setMidDepth(e.target.value)} style={{ width: 52 }} />
        <input value={endDepth} onChange={(e) => setEndDepth(e.target.value)} style={{ width: 52 }} />
      </div>
      <div className="row"><label>Ramp fraction</label><input value={rampFraction} onChange={(e) => setRampFraction(e.target.value)} /></div>
      <div className="actions">
        <button type="button" className="btn small primary" onClick={submit}>Apply carve</button>
        <button type="button" className="btn small" onClick={onDone}>Cancel</button>
      </div>
    </div>
  );
}

function ReliefForm({ tree, onDone }: { tree: PartTree; onDone: () => void }) {
  const [imageBase64, setImageBase64] = useState<string | null>(null);
  const [fileName, setFileName] = useState<string>('');
  const [reliefMode, setReliefMode] = useState<'planar' | 'cylinder'>('planar');
  const [width, setWidth] = useState('0.3');
  const [height, setHeight] = useState('0.3');
  const [baseThickness, setBaseThickness] = useState('0.015');
  const [maxDepth, setMaxDepth] = useState('0.012');
  const [borderFade, setBorderFade] = useState('0.01');
  const [smoothPasses, setSmoothPasses] = useState('1');
  const [invert, setInvert] = useState(false);
  const [busy, setBusy] = useState(false);
  const providers = depthProviders();

  const onFile = async (file: File | null) => {
    if (!file) return;
    setFileName(file.name);
    setImageBase64(await fileToBase64(file));
  };

  const runDepthProvider = async () => {
    if (!imageBase64 || providers.length === 0) return;
    setBusy(true);
    try {
      const bin = atob(imageBase64);
      const bytes = new Uint8Array(bin.length);
      for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
      const res = await providers[0].estimateDepth(bytes, { invert });
      setImageBase64(res.pngBase64);
      notify(`Depth map generated with ${providers[0].name} (${res.width}×${res.height}).`);
    } catch (e) {
      notify(String(e));
    } finally {
      setBusy(false);
    }
  };

  const submit = () => void runCmd('studio.addPartRelief', {
    partId: tree.id, reliefMode, width: parseVal(width, 0.3), height: parseVal(height, 0.3),
    baseThickness: parseVal(baseThickness, 0.015), maxDepth: parseVal(maxDepth, 0.012),
    borderFade: parseVal(borderFade, 0.01), smoothPasses: parseVal(smoothPasses, 1), invert,
    ...(imageBase64 ? { imageBase64 } : {}),
  }, 'Bas-relief added to part.', onDone);

  return (
    <div className="part-sculpt-form" data-testid="part-form-relief">
      <div className="row"><label>Heightmap (PNG)</label>
        <input type="file" accept="image/png" onChange={(e) => void onFile(e.target.files?.[0] ?? null)} />
      </div>
      {fileName && <div className="hint">{fileName}</div>}
      {providers.length > 0 && imageBase64 && (
        <>
          <button type="button" className="btn small" disabled={busy} onClick={() => void runDepthProvider()}>
            {busy ? 'Estimating depth…' : `Generate depth map (${providers[0].name})`}
          </button>
          <div className="hint" data-testid="relief-provider-note">{`The photo is sent to ${providers[0].name}, an installed extension, which makes the depth map.`}</div>
        </>
      )}
      <div className="row"><label>Mode</label>
        <select value={reliefMode} onChange={(e) => setReliefMode(e.target.value as 'planar' | 'cylinder')}>
          <option value="planar">Planar relief</option>
          <option value="cylinder">Cylindrical wrap</option>
        </select>
      </div>
      <div className="row"><label>W / H (m)</label>
        <input value={width} onChange={(e) => setWidth(e.target.value)} style={{ width: 70 }} />
        <input value={height} onChange={(e) => setHeight(e.target.value)} style={{ width: 70 }} />
      </div>
      <div className="row"><label>Base / Max depth (m)</label>
        <input value={baseThickness} onChange={(e) => setBaseThickness(e.target.value)} style={{ width: 70 }} />
        <input value={maxDepth} onChange={(e) => setMaxDepth(e.target.value)} style={{ width: 70 }} />
      </div>
      <div className="row"><label>Border fade (m) / Smooth</label>
        <input value={borderFade} onChange={(e) => setBorderFade(e.target.value)} style={{ width: 70 }} />
        <input value={smoothPasses} onChange={(e) => setSmoothPasses(e.target.value)} style={{ width: 50 }} />
      </div>
      <label className="check"><input type="checkbox" checked={invert} onChange={(e) => setInvert(e.target.checked)} /> Invert heights</label>
      <div className="actions">
        <button type="button" className="btn small primary" onClick={submit}>Add relief</button>
        <button type="button" className="btn small" onClick={onDone}>Cancel</button>
      </div>
    </div>
  );
}

function DeformForm({ tree, onDone }: { tree: PartTree; onDone: () => void }) {
  const [kind, setKind] = useState<'bend' | 'twist' | 'taper'>('bend');
  const [axis, setAxis] = useState<'z' | 'x' | 'y'>('z');
  const [angle, setAngle] = useState('45');
  const [scaleX, setScaleX] = useState('0.5');
  const [scaleY, setScaleY] = useState('0.5');

  const axisVec = axis === 'x' ? [1, 0, 0] : axis === 'y' ? [0, 1, 0] : [0, 0, 1];
  const bendDir = axis === 'x' ? [0, 0, 1] : [1, 0, 0];

  const submit = () => void runCmd('studio.addPartDeform', {
    partId: tree.id, kind, axis: axisVec, bendDir,
    ...(kind === 'taper' ? { scaleX: parseVal(scaleX, 0.5), scaleY: parseVal(scaleY, 0.5) } : { angle: parseVal(angle, 45) }),
  }, kind === 'bend' ? 'Bend applied.' : kind === 'twist' ? 'Twist applied.' : 'Taper applied.', onDone);

  return (
    <div className="part-sculpt-form" data-testid="part-form-deform">
      <div className="row"><label>Deformer</label>
        <select value={kind} onChange={(e) => setKind(e.target.value as 'bend' | 'twist' | 'taper')}>
          <option value="bend">Bend</option>
          <option value="twist">Twist</option>
          <option value="taper">Taper</option>
        </select>
      </div>
      <div className="row"><label>Axis</label>
        <select value={axis} onChange={(e) => setAxis(e.target.value as 'z' | 'x' | 'y')}>
          <option value="z">Z (vertical)</option>
          <option value="x">X</option>
          <option value="y">Y</option>
        </select>
      </div>
      {kind === 'taper' ? (
        <div className="row"><label>End scale X / Y</label>
          <input value={scaleX} onChange={(e) => setScaleX(e.target.value)} style={{ width: 70 }} />
          <input value={scaleY} onChange={(e) => setScaleY(e.target.value)} style={{ width: 70 }} />
        </div>
      ) : (
        <div className="row"><label>Angle (°)</label><input value={angle} onChange={(e) => setAngle(e.target.value)} /></div>
      )}
      <div className="actions">
        <button type="button" className="btn small primary" onClick={submit}>Apply deform</button>
        <button type="button" className="btn small" onClick={onDone}>Cancel</button>
      </div>
    </div>
  );
}

function FlowForm({ tree, onDone }: { tree: PartTree; onDone: () => void }) {
  const [radius, setRadius] = useState('0.4');
  const [arcDeg, setArcDeg] = useState('90');
  const [repeat, setRepeat] = useState('1');
  const [stretch, setStretch] = useState(true);

  const submit = () => {
    const r = Number(radius) || 0.4;
    const deg = Number(arcDeg) || 90;
    const pts: number[][] = [];
    const segs = 16;
    for (let i = 0; i <= segs; i++) {
      const a = (deg * Math.PI / 180) * (i / segs);
      pts.push([r * Math.sin(a), 0, r * (1 - Math.cos(a))]);
    }
    void runCmd('studio.addPartFlow', {
      partId: tree.id, baseStart: [0, 0, 0], baseEnd: [0, 0, 0.3],
      targetPoints: pts, repeat: parseVal(repeat, 1), stretch,
    }, 'Flow along curve applied.', onDone);
  };

  return (
    <div className="part-sculpt-form" data-testid="part-form-flow">
      <div className="row"><label>Arc radius (m)</label><input value={radius} onChange={(e) => setRadius(e.target.value)} /></div>
      <div className="row"><label>Arc sweep (°)</label><input value={arcDeg} onChange={(e) => setArcDeg(e.target.value)} /></div>
      <div className="row"><label>Repeat</label><input value={repeat} onChange={(e) => setRepeat(e.target.value)} /></div>
      <label className="check"><input type="checkbox" checked={stretch} onChange={(e) => setStretch(e.target.checked)} /> Stretch to curve length</label>
      <div className="actions">
        <button type="button" className="btn small primary" onClick={submit}>Apply flow</button>
        <button type="button" className="btn small" onClick={onDone}>Cancel</button>
      </div>
    </div>
  );
}

function TraceForm({ tree, onDone }: { tree: PartTree; onDone: () => void }) {
  const [imageBase64, setImageBase64] = useState<string | null>(null);
  const [width, setWidth] = useState('0.3');
  const [height, setHeight] = useState('0.3');
  const [threshold, setThreshold] = useState('0.5');
  const [invert, setInvert] = useState(false);

  const onFile = async (file: File | null) => {
    if (!file) return;
    setImageBase64(await fileToBase64(file));
  };

  const submit = () => {
    if (!imageBase64) { notify('Choose a PNG image first.'); return; }
    void runCmd('studio.traceImageToSketch', {
      partId: tree.id, imageBase64, width: Number(width) || 0.3, height: Number(height) || 0.3,
      threshold: parseNum(threshold, 0.5), invert,
    }, 'Image traced into a new part sketch.', onDone);
  };

  return (
    <div className="part-sculpt-form" data-testid="part-form-trace">
      <div className="row"><label>Reference PNG</label>
        <input type="file" accept="image/png" onChange={(e) => void onFile(e.target.files?.[0] ?? null)} />
      </div>
      <div className="row"><label>Width / Height (m)</label>
        <input value={width} onChange={(e) => setWidth(e.target.value)} style={{ width: 70 }} />
        <input value={height} onChange={(e) => setHeight(e.target.value)} style={{ width: 70 }} />
      </div>
      <div className="row"><label>Threshold (0–1)</label><input value={threshold} onChange={(e) => setThreshold(e.target.value)} /></div>
      <label className="check"><input type="checkbox" checked={invert} onChange={(e) => setInvert(e.target.checked)} /> Invert light / dark</label>
      <div className="actions">
        <button type="button" className="btn small primary" onClick={submit}>Trace to sketch</button>
        <button type="button" className="btn small" onClick={onDone}>Cancel</button>
      </div>
    </div>
  );
}

interface CncCheckRes {
  watertight: boolean; openEdges: number; triangles: number; undercutCount: number;
  tightCornerCount: number; thinFaceCount: number; wastePercent: number;
  /** False (or `thinWallSkipped` true) when the solid was too big for the wall probes: the count is not a result then. */
  thinWallChecked?: boolean; thinWallSkipped?: boolean;
  stockMin: [number, number, number]; stockMax: [number, number, number];
}

function CncPanel({ tree, onDone }: { tree: PartTree; onDone: () => void }) {
  const [tab, setTab] = useState<'check' | 'export' | 'tile' | 'slice'>('check');
  const [toolDia, setToolDia] = useState('6');
  const [draftDeg, setDraftDeg] = useState('0.5');
  const [minWall, setMinWall] = useState('2');
  const [check, setCheck] = useState<CncCheckRes | null>(null);
  const [origin, setOrigin] = useState<'corner' | 'centre' | 'keep'>('corner');
  const [bedX, setBedX] = useState('0.6');
  const [bedY, setBedY] = useState('0.6');
  const [bedZ, setBedZ] = useState('0.15');
  const [pinDia, setPinDia] = useState('0.008');
  const [sheetT, setSheetT] = useState('0.018');

  const runCheck = async () => {
    const r = await ask<CncCheckRes>('studio.cncCheck', {
      partId: tree.id, toolDiameterMm: parseNum(toolDia, 6), draftAngleDeg: parseNum(draftDeg, 0.5), minWallMm: parseNum(minWall, 2), origin,
    });
    if ('error' in r || !r.value) { setCheck(null); notify('error' in r ? r.error : 'The CNC check found nothing to check.'); return; }
    setCheck(r.value);
  };

  const runExport = async (format: 'stl' | '3mf' | 'heightmap') => {
    const a = await ask<{ fileName: string; base64: string; triangles: number; watertight: boolean }>('studio.exportCnc', {
      partId: tree.id, format, origin,
    });
    if ('error' in a || !a.value) { notify('error' in a ? a.error : 'Nothing was exported.'); return; }
    const r = a.value;
    downloadBase64(r.base64, r.fileName);
    notify(r.watertight ? `Exported ${r.fileName}: ${r.triangles} triangles, watertight.` : `Exported ${r.fileName}: ${r.triangles} triangles, with open edges: check them.`);
  };

  const runTile = async () => {
    const a = await ask<{ tileCount: number; tiles: { fileName: string; base64: string; pinCount: number }[] }>('studio.cncTile', {
      partId: tree.id, bedX: parseNum(bedX, 0.6), bedY: parseNum(bedY, 0.6), bedZ: parseNum(bedZ, 0.15), pinDiameter: parseNum(pinDia, 0.008),
    });
    if ('error' in a || !a.value) { notify('error' in a ? a.error : 'Nothing was exported.'); return; }
    const r = a.value;
    for (const t of r.tiles) downloadBase64(t.base64, t.fileName);
    // The pins the engine drilled, counted per tile: said as they are, never promised.
    const pins = r.tiles.reduce((n, t) => n + (t.pinCount ?? 0), 0);
    notify(pins > 0 ? `Exported ${r.tileCount} CNC tile(s), ${pins} alignment pin hole(s).` : `Exported ${r.tileCount} CNC tile(s), no alignment pins.`);
  };

  const runSlice = async () => {
    const a = await ask<{ layerCount: number; dxf: string }>('studio.cncSlice', {
      partId: tree.id, sheetThickness: parseNum(sheetT, 0.018), pinDiameter: parseNum(pinDia, 0.006),
    });
    if ('error' in a || !a.value) { notify('error' in a ? a.error : 'Nothing was exported.'); return; }
    const r = a.value;
    downloadText(r.dxf, `${tree.name || 'part'}_layers.dxf`, 'application/dxf');
    notify(`Exported ${r.layerCount} 2.5D CNC layers as DXF.`);
  };

  return (
    <div className="part-sculpt-form" data-testid="part-form-cnc">
      <div className="actions" style={{ marginBottom: 6 }}>
        {(['check', 'export', 'tile', 'slice'] as const).map((t) => (
          <button key={t} type="button" className={`btn small${tab === t ? ' primary' : ''}`} onClick={() => setTab(t)}>
            {t === 'check' ? 'Check' : t === 'export' ? 'Export' : t === 'tile' ? 'Tile' : 'Slice 2.5D'}
          </button>
        ))}
      </div>

      {tab === 'check' && (
        <>
          <div className="row"><label>Tool Ø / Draft° / Min wall (mm)</label>
            <input value={toolDia} onChange={(e) => setToolDia(e.target.value)} style={{ width: 45 }} />
            <input value={draftDeg} onChange={(e) => setDraftDeg(e.target.value)} style={{ width: 45 }} />
            <input value={minWall} onChange={(e) => setMinWall(e.target.value)} style={{ width: 45 }} />
          </div>
          <button type="button" className="btn small primary" onClick={() => void runCheck()}>Run 3-axis CNC check</button>
          {check && (
            <div className="hint" style={{ marginTop: 6 }}>
              {/* One text per line, so each is translated whole (ui/src/i18n patterns). */}
              <div><strong>{check.watertight ? 'Watertight' : `Open edges: ${check.openEdges}`}</strong></div>
              <div>{`Triangles: ${check.triangles}`}</div>
              <div>{`Undercuts (−Z): ${check.undercutCount}`}</div>
              <div>{`Tight corners: ${check.tightCornerCount}`}</div>
              <div>{check.thinWallChecked === false || check.thinWallSkipped ? 'Thin walls: not checked (too many triangles)' : `Thin walls: ${check.thinFaceCount}`}</div>
              <div>{`Stock: ${((check.stockMax[0] - check.stockMin[0]) * 1000).toFixed(1)} × ${((check.stockMax[1] - check.stockMin[1]) * 1000).toFixed(1)} × ${((check.stockMax[2] - check.stockMin[2]) * 1000).toFixed(1)} mm (waste ${check.wastePercent} %)`}</div>
            </div>
          )}
        </>
      )}

      {tab === 'export' && (
        <>
          <div className="row"><label>G54 Origin</label>
            <select value={origin} onChange={(e) => setOrigin(e.target.value as 'corner' | 'centre' | 'keep')}>
              <option value="corner">Front-left-bottom corner (0,0,0)</option>
              <option value="centre">XY Centre, Z bottom</option>
              <option value="keep">Keep part coordinates</option>
            </select>
          </div>
          <div className="actions">
            <button type="button" className="btn small primary" onClick={() => void runExport('stl')}>STL (mm)</button>
            <button type="button" className="btn small primary" onClick={() => void runExport('3mf')}>3MF (mm)</button>
            <button type="button" className="btn small" onClick={() => void runExport('heightmap')}>Heightmap 16-bit PNG</button>
          </div>
        </>
      )}

      {tab === 'tile' && (
        <>
          <div className="row"><label>Bed X / Y / Z (m)</label>
            <input value={bedX} onChange={(e) => setBedX(e.target.value)} style={{ width: 52 }} />
            <input value={bedY} onChange={(e) => setBedY(e.target.value)} style={{ width: 52 }} />
            <input value={bedZ} onChange={(e) => setBedZ(e.target.value)} style={{ width: 52 }} />
          </div>
          <div className="row"><label>Alignment pin Ø (m)</label><input value={pinDia} onChange={(e) => setPinDia(e.target.value)} /></div>
          <button type="button" className="btn small primary" onClick={() => void runTile()}>Split & export tiles (STL)</button>
        </>
      )}

      {tab === 'slice' && (
        <>
          <div className="row"><label>Sheet thickness (m)</label><input value={sheetT} onChange={(e) => setSheetT(e.target.value)} /></div>
          <div className="row"><label>Alignment pin Ø (m)</label><input value={pinDia} onChange={(e) => setPinDia(e.target.value)} /></div>
          <button type="button" className="btn small primary" onClick={() => void runSlice()}>Slice & export DXF</button>
        </>
      )}

      <div className="actions" style={{ marginTop: 6 }}>
        <button type="button" className="btn small" data-testid="part-form-close" onClick={onDone}>Close</button>
      </div>
    </div>
  );
}
