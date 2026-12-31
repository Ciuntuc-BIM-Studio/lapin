/**
 * A greenhouse in Properties (stage G2a): its type (the configurator a click away), its length, width and rotation, and what it
 * measures, worked out by the engine on every ask (garden.greenhouse): hoops or frames, members by profile and their weight,
 * its covering (film with its burial and overlaps, or panels and sheets), doors, vents, anchors, footprint, air, and the garden
 * beds under it, which are protected; Fill with beds lays beds along it with paths between. Every value indicative.
 */

import { useEffect, useState, type KeyboardEvent } from 'react';
import { Grid3x3, Settings2 } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { t, useLang } from '../../i18n';
import { CropPicker } from './CropPicker';
import { areaText, countText } from './garden';
import { COVERING_LABELS, groupTypes, KIND_LABELS, kgText, TYPES_DIALOG, typeName, type GreenhouseSummary } from './greenhouse';
import { useCrops, useGreenhouseTool, useGreenhouseTypes } from './state';

type Node = { id: string; props: Record<string, unknown>; editable: boolean };

/** A number field that sends its value when left or on Enter. */
function Num({ value, min, step, onCommit, testId }: { value: number; min?: number; step?: number; onCommit: (v: number) => void; testId?: string }) {
  const [text, setText] = useState(String(value));
  useEffect(() => setText(String(value)), [value]);
  const commit = () => {
    const v = Number(text.replace(',', '.'));
    if (Number.isFinite(v) && (min === undefined || v >= min)) { if (v !== value) onCommit(v); }
    else setText(String(value));
  };
  return <input type="number" className="garden-num" value={text} min={min} step={step ?? 'any'} data-testid={testId}
    onChange={(e) => setText(e.target.value)} onBlur={commit} onKeyDown={(e: KeyboardEvent<HTMLInputElement>) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />;
}

const m = (v: number) => `${Math.round(v * 100) / 100} m`;

export function GreenhouseSection({ node }: { node: Node }) {
  const lang = useLang((s) => s.lang);
  const version = useSession((s) => s.version);
  const { types } = useGreenhouseTypes();
  const { crops } = useCrops();
  const [sum, setSum] = useState<GreenhouseSummary | null>(null);
  const [fill, setFill] = useState({ bed: 1.2, path: 0.5, crop: 'tomato' });
  useEffect(() => {
    let live = true;
    void query<GreenhouseSummary>('garden.greenhouse', { id: node.id }).then((r) => { if (live) setSum(r); });
    return () => { live = false; };
  }, [node, version]);
  const set = (args: Record<string, unknown>) => void execute('garden.updateGreenhouse', { id: node.id, ...args });
  const disabled = !node.editable;
  const type = (node.props.type as string) ?? '';
  const num = (k: string, d: number) => (typeof node.props[k] === 'number' ? node.props[k] as number : d);
  const s = sum?.spec;
  const tunnel = s?.kind === 'tunnel' || s?.kind === 'gothic';
  const openTypes = () => { useGreenhouseTool.setState({ open: type || null }); useUi.setState({ dialog: TYPES_DIALOG } as never); };
  return (
    <div className="layers garden-greenhouse" data-testid="garden-greenhouse">
      <dl className="fields">
        <dt>Type</dt>
        <dd className="garden-gh-type">
          <select value={type} disabled={disabled} data-testid="garden-gh-type" onChange={(e) => set({ type: e.target.value })}>
            {!types.some((c) => c.key === type) && <option value={type} data-no-i18n>{type}</option>}
            {groupTypes(types, lang).map(([kind, list]) => (
              <optgroup key={kind} label={t(KIND_LABELS[kind])}>
                {list.map((c) => <option key={c.key} value={c.key} data-no-i18n>{typeName(c, lang)}{c.source === 'project' ? ' *' : ''}</option>)}
              </optgroup>
            ))}
          </select>
          <button type="button" className="icon" title="Greenhouse types…" aria-label="Greenhouse types…" onClick={openTypes}><Settings2 size={14} /></button>
        </dd>
        <dt>Length (m)</dt><dd><Num value={num('length', 20)} min={1} onCommit={(v) => set({ length: v })} testId="garden-gh-length" /></dd>
        <dt>Width (m)</dt><dd><Num value={num('width', 6)} min={1} onCommit={(v) => set({ width: v })} testId="garden-gh-width" /></dd>
        <dt>Rotation (°)</dt><dd><Num value={num('angle', 0)} onCommit={(v) => set({ angle: v })} /></dd>
      </dl>
      {sum && s && (
        <>
          <p className="eyebrow">What it measures (indicative)</p>
          <dl className="fields garden-gh-sums" data-testid="garden-gh-sums">
            <dt>{tunnel ? 'Hoops' : 'Frames'}</dt><dd data-no-i18n data-testid="garden-gh-frames">{sum.frames} × {m(sum.frameLength)} · {m(sum.spacing)}</dd>
            <dt>Members' weight</dt><dd data-no-i18n>{kgText(sum.weight)}</dd>
            <dt>Covering</dt>
            <dd data-no-i18n>{t(COVERING_LABELS[s.covering])}: {s.covering === 'film'
              ? `${areaText(sum.filmArea)}${s.layers > 1 ? ` (${s.layers}×)` : ''} · ${m(sum.filmSheetWidth)}${sum.filmRoll ? ` → ${sum.filmRoll} m` : ''}`
              : `${countText(sum.panels)} / ${countText(sum.sheets)}`}</dd>
            <dt>Doors and vents</dt><dd data-no-i18n>{sum.doors} · {sum.roofVents + sum.endVents}{sum.rollUpLength > 0 ? ` · ${m(sum.rollUpLength)}` : ''}</dd>
            <dt>Anchoring</dt>
            <dd data-no-i18n>{s.anchor === 'footing' ? `${m(sum.footingLength)} · ${Math.round(sum.footingVolume * 100) / 100} m³` : `${sum.stakes} × ${m(s.stakeDepth)}`}</dd>
            <dt>Covered area</dt><dd data-no-i18n>{areaText(sum.footprint)}</dd>
            <dt>Air</dt><dd data-no-i18n>{Math.round(sum.volume)} m³</dd>
          </dl>
          <div className="garden-gh-members">
            {sum.members.map((x, i) => (
              <div key={i} className="muted small" data-no-i18n>{t(x.role)}: {x.count} × {x.profile}, {m(x.length)}, {kgText(x.weight)}</div>
            ))}
          </div>
          <p className="eyebrow">Beds under cover</p>
          {sum.beds.length === 0 ? <p className="muted small">None yet: draw beds inside it, or fill it with beds.</p> : (
            <div className="garden-gh-members" data-testid="garden-gh-beds">
              {sum.beds.map((b) => <div key={b.id} className="small" data-no-i18n>{b.name} · {areaText(b.area)}</div>)}
            </div>
          )}
          <dl className="fields garden-gh-fill">
            <dt>Bed width (m)</dt><dd><Num value={fill.bed} min={0.3} onCommit={(v) => setFill({ ...fill, bed: v })} /></dd>
            <dt>Paths (m)</dt><dd><Num value={fill.path} min={0.2} onCommit={(v) => setFill({ ...fill, path: v })} /></dd>
            <dt>Crop</dt><dd><CropPicker crops={crops} value={fill.crop} onChange={(k) => setFill({ ...fill, crop: k })} /></dd>
          </dl>
          <div className="row garden-actions">
            <button type="button" className="btn compact" disabled={disabled} data-action="garden-fill-greenhouse"
              onClick={() => void execute('garden.fillGreenhouse', { id: node.id, bed: fill.bed, path: fill.path, crop: fill.crop })}><Grid3x3 size={13} /> Fill with beds</button>
            <button type="button" className="btn compact" data-action="garden-greenhouse-types" onClick={openTypes}><Settings2 size={13} /> Greenhouse types…</button>
          </div>
          {sum.notes.length > 0 && <p className="muted small" data-no-i18n>{sum.notes.map((x) => t(x)).join(' ')}</p>}
        </>
      )}
      <p className="muted small garden-note">Indicative values, not a structural design: check the frame, anchoring and covering for your site's wind and snow. Experimental, non-commercial module.</p>
    </div>
  );
}
