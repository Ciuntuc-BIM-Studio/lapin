/**
 * A garden bed, row or plot in Properties: what it grows, zone by zone (crop, share of the width, spacing in the row and
 * between rows, its own or its crop's), and what that makes (rows, plants, area, the first harvest), worked out by the engine
 * (garden.bed); the planting date, how far a bed is raised, a row's rows side by side, the rows' direction, the seed.
 */

import { useEffect, useState, type KeyboardEvent } from 'react';
import { BookOpen, Plus, X } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { useLang } from '../../i18n';
import { CropPicker } from './CropPicker';
import { addZone, areaText, countText, dateText, LIBRARY_DIALOG, removeZone, setZone, sharePercent, zonesOf, type BedSummary, type Zone } from './garden';
import { useCrops, useGarden } from './state';

type Node = { id: string; props: Record<string, unknown>; editable: boolean };

/** A number field that sends its value when left or on Enter; empty sends null (back to the default). */
function Num({ value, placeholder, min, step, onCommit, testId }: { value: number | null | undefined; placeholder?: string; min?: number; step?: number; onCommit: (v: number | null) => void; testId?: string }) {
  const [text, setText] = useState(value == null ? '' : String(value));
  useEffect(() => setText(value == null ? '' : String(value)), [value]);
  const commit = () => {
    const v = text.trim() === '' ? null : Number(text.replace(',', '.'));
    if (v === null || (Number.isFinite(v) && (min === undefined || v >= min))) { if (v !== (value ?? null)) onCommit(v); }
    else setText(value == null ? '' : String(value));
  };
  return <input type="number" className="garden-num" value={text} placeholder={placeholder} min={min} step={step ?? 'any'} data-testid={testId}
    onChange={(e) => setText(e.target.value)} onBlur={commit} onKeyDown={(e: KeyboardEvent<HTMLInputElement>) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />;
}

export function BedSection({ node }: { node: Node }) {
  const lang = useLang((s) => s.lang);
  const version = useSession((s) => s.version);
  const { crops } = useCrops();
  const [sum, setSum] = useState<BedSummary | null>(null);
  useEffect(() => {
    let live = true;
    void query<BedSummary>('garden.bed', { id: node.id }).then((r) => { if (live) setSum(r); });
    return () => { live = false; };
  }, [node, version]);
  const kind = (node.props.kind as string) ?? 'bed';
  const zones = zonesOf(node.props);
  const set = (args: Record<string, unknown>) => void execute('garden.updateBed', { id: node.id, ...args });
  const setZones = (next: Zone[]) => set({ zones: next });
  const out = (i: number) => sum?.zones[i];
  const cropOf = (key: string) => crops.find((c) => c.key === key);
  const disabled = !node.editable;
  return (
    <div className="layers garden-bed" data-testid="garden-bed">
      <dl className="fields">
        <dt>Plants</dt><dd data-testid="garden-plants">{sum ? countText(sum.plants) : '…'}</dd>
        <dt>Area</dt><dd>{sum ? areaText(sum.area) : '…'}</dd>
        {sum?.protected && sum.cover && <><dt>Under cover</dt><dd data-no-i18n data-testid="garden-protected">{sum.cover.name}</dd></>}
        <dt>Planting date</dt>
        <dd><input type="date" value={(node.props.planted as string) ?? ''} disabled={disabled} data-testid="garden-planted" onChange={(e) => set({ planted: e.target.value || null })} /></dd>
        {kind === 'row'
          ? <><dt>Rows side by side</dt><dd><Num value={(node.props.rows as number) ?? 1} min={1} step={1} onCommit={(v) => set({ rows: v ?? 1 })} /></dd></>
          : <>
            <dt>Raised by (m)</dt><dd><Num value={(node.props.raised as number) ?? 0} min={0} step={0.05} onCommit={(v) => set({ raised: v ?? 0 })} /></dd>
            <dt>Rows' direction (°)</dt>
            <dd><Num value={typeof node.props.angle === 'number' ? node.props.angle : null} placeholder={sum ? `${Math.round(sum.angle * 10) / 10}` : ''} onCommit={(v) => set({ angle: v })} />{' '}
              <span className="muted small">{typeof node.props.angle === 'number' ? '' : 'along the longest edge'}</span></dd>
          </>}
        <dt>Seed</dt>
        <dd><Num value={(node.props.seed as number) ?? 1} min={0} step={1} onCommit={(v) => { if (v != null) set({ seed: v }); }} />{' '}
          <button type="button" className="link small" disabled={disabled} onClick={() => set({ seed: Math.floor(Math.random() * 100000) })}>shuffle</button></dd>
      </dl>
      <p className="eyebrow">{kind === 'row' ? 'Crop' : 'Zones across the rows'}</p>
      {/* A zone a card: its crop on a line of its own, its numbers in a compact row under it, what it makes under them; the
          panel's default width (340 px) has room for them all, a wider one lays the numbers out wider. */}
      <div className="garden-zones">
        {zones.map((z, i) => {
          const c = cropOf(z.crop);
          const o = out(i);
          return (
            <div key={i} className="garden-zone" data-testid={`garden-zone-${i}`}>
              <div className="garden-zone-head">
                <span className="swatch" style={{ background: c?.habit === 'flower' && c.bloom ? c.bloom : c?.color ?? '#5a9440' }} />
                <CropPicker crops={crops} value={z.crop} onChange={(k) => setZones(setZone(zones, i, { crop: k }))} />
                {kind !== 'row' && <button type="button" className="icon" title="Remove the zone" aria-label="Remove the zone" disabled={disabled || zones.length <= 1} onClick={() => setZones(removeZone(zones, i))}><X size={13} /></button>}
              </div>
              <div className="garden-zone-nums">
                {kind !== 'row' && <label title="Its share of the bed's width"><span className="muted small">Share</span>
                  <span className="garden-zone-num"><Num value={z.share} min={0.001} onCommit={(v) => { if (v != null && v > 0) setZones(setZone(zones, i, { share: v })); }} /><span className="muted small" data-no-i18n>{sharePercent(zones, i)}%</span></span></label>}
                <label title="Between plants in the row (m)"><span className="muted small">In the row</span>
                  <Num value={z.inRow ?? null} placeholder={c ? String(c.inRow) : ''} min={0.01} onCommit={(v) => setZones(setZone(zones, i, { inRow: v }))} /></label>
                <label title="Between rows (m)"><span className="muted small">Between rows</span>
                  <Num value={z.between ?? null} placeholder={c ? String(c.between) : ''} min={0.01} onCommit={(v) => setZones(setZone(zones, i, { between: v }))} /></label>
              </div>
              {o && <div className="muted small garden-zone-sum" data-no-i18n>{o.rows} × {countText(Math.round(o.plants / Math.max(1, o.rows)))} = {countText(o.plants)} · {areaText(o.area)}{o.harvest ? ` · ${dateText(o.harvest, lang)}` : ''}</div>}
            </div>
          );
        })}
      </div>
      <div className="row garden-actions">
        {kind !== 'row' && <button type="button" className="btn compact" disabled={disabled} data-action="garden-add-zone" onClick={() => setZones(addZone(zones, useGarden.getState().bed))}><Plus size={13} /> Add a zone</button>}
        <button type="button" className="btn compact" data-action="garden-library" onClick={() => useUi.setState({ dialog: LIBRARY_DIALOG } as never)}><BookOpen size={13} /> Crop library…</button>
      </div>
      <p className="muted small garden-note">Indicative values: check them for your place and variety. Experimental, non-commercial module.</p>
    </div>
  );
}

