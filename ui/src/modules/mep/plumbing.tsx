/**
 * The plumbing calculation in the open module (docs/plan-mep.md P2, P3, decisions 3374–3378): what the engine works out on every ask
 * (mep.plumbingOf) shown in Properties for a water or drain run, a fixture and a stack, a fixture's own units edited there, the system's
 * values (every one the user's own, Lapin's indicative) in Plumbing calculation…, the water supply and drainage schedules.
 */

import { useEffect, useState } from 'react';
import { Droplets, RotateCcw, X } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { NumberField } from '../../shell/cells';
import { backdropClose } from '../../shell/Dialog';
import { schedule } from './tools';
import { setMep, useMep } from './prefs';
import { systemsOf } from './network';
import { fmt } from './electrical';
import { t, useLang } from '../../i18n';

interface WaterRunInfo { units: number; fixtures: number; flow: number; size: number; velocity: number; gradient: number; length: number; friction: number; fittings: number; suggested: number | null; ok: boolean }
interface DrainRunInfo {
  units: number; fixtures: number; flow: number; size: number; slope: number; minSlope: number; fall: number | null; capacity: number; largestWaste: number;
  suggested: number | null; slopeOk: boolean; capacityOk: boolean; sizeOk: boolean; ok: boolean;
}
interface FixtureInfo { system: string; service: string; units: number; flow: number; height: number; loss: number; minPressure: number; needed: number; critical: boolean }
interface StackInfo { units: number; flow: number; size: number; capacity: number; suggested: number | null; vent: number; ok: boolean }
export type PlumbingOf =
  | { kind: 'water'; service: string; run: WaterRunInfo | null }
  | { kind: 'drain'; run: DrainRunInfo | null }
  | { kind: 'node'; water?: FixtureInfo[]; stack?: StackInfo; fixture?: boolean; loadingUnits?: number | null; dischargeUnits?: number | null; minPressure?: number | null };

const mm = (m: number): string => fmt(m * 1000, 0);

/** A water run in one line: "3 LU · 0.3 L/s · 20 mm · 0.95 m/s ≤ 2 · R 652 Pa/m · 3.3 kPa". */
export const waterText = (r: WaterRunInfo, limit?: number): string =>
  `${fmt(r.units, 1)} LU · ${fmt(r.flow)} L/s · ${mm(r.size)} mm · ${fmt(r.velocity)} m/s${limit != null ? ` ${r.ok ? '≤' : '>'} ${fmt(limit, 1)}` : ''} · R ${fmt(r.gradient, 0)} Pa/m · ${fmt(r.friction + r.fittings, 1)} kPa`;

/** A drain run in one line: "3 DU · 2.5 L/s ≤ 6.12 L/s · 110 mm · 2 % ≥ 1 %". */
export const drainText = (r: DrainRunInfo): string =>
  `${fmt(r.units, 1)} DU · ${fmt(r.flow)} L/s ${r.capacityOk ? '≤' : '>'} ${fmt(r.capacity)} L/s · ${mm(r.size)} mm · ${fmt(r.slope * 100)} % ${r.slopeOk ? '≥' : '<'} ${fmt(r.minSlope * 100)} %`;

/** What would do, in one line: "16 mm would do" (or "needed" when the run is over), "over the list" when none of its sizes does. */
export const sizeText = (suggested: number | null, ok: boolean, flow: number): string =>
  suggested != null ? `${mm(suggested)} mm ${t(ok ? 'would do' : 'needed')}` : flow > 0 ? t('over the list') : '';

function usePlumbingOf(id: string): PlumbingOf | null {
  const version = useSession((s) => s.version);
  const [info, setInfo] = useState<PlumbingOf | null>(null);
  useEffect(() => {
    let live = true;
    void query<PlumbingOf>('mep.plumbingOf', { id }).then((r) => { if (live) setInfo(r); });
    return () => { live = false; };
  }, [id, version]);
  return info;
}

/** The calculation's rows in Properties (a water or drain run, a fixture, a stack). */
export function PlumbingRows({ node }: { node: NodeDto }) {
  // The lines built with numbers in them say their words in the interface's language (t), drawn again when it changes.
  useLang((s) => s.lang);
  const info = usePlumbingOf(node.id);
  if (!info) return null;
  const ro = !node.editable;
  if (info.kind === 'water') {
    const r = info.run;
    return (
      <>
        <dt title="The design flow of the fixtures beyond the run's entry, from the system's curve of their loading units; velocity, friction and fittings">Water</dt>
        {r ? <dd data-mep-plumbing="water" className={r.ok ? 'small' : 'small warn'} data-no-i18n>{waterText(r)}{' · '}{sizeText(r.suggested, r.ok, r.flow)}</dd>
          : <dd className="muted small">Not reached from a supply</dd>}
      </>
    );
  }
  if (info.kind === 'drain') {
    const r = info.run;
    return (
      <>
        <dt title="The waste flow K √ΣDU of what drains through it (never under its largest fixture's), against what it carries at its slope, half full">Drainage</dt>
        {r ? (
          <dd data-mep-plumbing="drain" className={r.ok ? 'small' : 'small warn'}>
            <span data-no-i18n>{drainText(r)}{' · '}{sizeText(r.suggested, r.capacityOk && r.sizeOk, r.flow)}</span>
            {!r.sizeOk && <span className="warn"> · smaller than its waste</span>}
            {r.fall != null && r.fall < 0 && <span className="warn"> · falls backwards</span>}
          </dd>
        ) : <dd className="muted small">Not reached from a stack or an outfall</dd>}
      </>
    );
  }
  return (
    <>
      {info.water?.map((f) => (
        <dd key={f.service} data-mep-plumbing="fixture" className="small wide" data-no-i18n>
          {f.system}: {fmt(f.units, 1)} LU · {fmt(f.flow)} L/s · {fmt(f.needed, 0)} kPa {f.critical ? '★' : ''}
        </dd>
      ))}
      {info.stack && (
        <>
          <dt title="The waste flow it takes against what a stack of its size carries (the system's table); the vent's size">Stack</dt>
          <dd data-mep-plumbing="stack" className={info.stack.ok ? 'small' : 'small warn'} data-no-i18n>
            {fmt(info.stack.units, 1)} DU · {fmt(info.stack.flow)} L/s {info.stack.ok ? '≤' : '>'} {fmt(info.stack.capacity)} L/s · {mm(info.stack.size)} mm · {t('vent')} {mm(info.stack.vent)} mm
            {info.stack.suggested != null && !info.stack.ok ? ` · ${mm(info.stack.suggested)} mm ${t('needed')}` : ''}
          </dd>
        </>
      )}
      {info.fixture && (
        <>
          <dt title="Loading units (water: empty, its flow over 0.1 L/s) and discharge units (drainage, L/s: empty, by its waste's size); the least pressure it needs">Fixture units</dt>
          <dd data-mep-plumbing="units">
            <span className="row small">
              <NumberField value={info.loadingUnits ?? null} placeholder="LU" readOnly={ro} min={0.01} max={1000} title="Loading units (water)" onCommit={(v) => void execute('mep.setFixture', { id: node.id, loadingUnits: v })} />
              <NumberField value={info.dischargeUnits ?? null} placeholder="DU" suffix="L/s" readOnly={ro} min={0.01} max={100} title="Discharge units (drainage)" onCommit={(v) => void execute('mep.setFixture', { id: node.id, dischargeUnits: v })} />
              <NumberField value={info.minPressure ?? null} placeholder="—" suffix="kPa" readOnly={ro} min={0} max={1000} title="The least pressure it needs; empty: the system's" onCommit={(v) => void execute('mep.setFixture', { id: node.id, minPressure: v })} />
            </span>
          </dd>
        </>
      )}
    </>
  );
}

/** The settings as the dialog lists them, by kind of system: key, label, unit. */
export const WATER_SETTINGS: [string, string, string][] = [
  ['flowPerUnit', 'Flow of one loading unit', 'L/s'], ['maxVelocity', 'Velocity limit', 'm/s'], ['density', 'Density', 'kg/m³'], ['viscosity', 'Kinematic viscosity', 'mm²/s'],
  ['roughness', 'Pipe roughness', 'mm'], ['zetaBend', 'Loss factor ζ, a bend', ''], ['zetaTee', 'Loss factor ζ, a tee', ''], ['minPressure', 'Least pressure at a fixture', 'kPa'],
  ['supplyPressure', 'Pressure available at the supply (0: not given)', 'kPa'],
];
export const DRAINAGE_SETTINGS: [string, string, string][] = [
  ['frequency', 'Frequency factor K', ''], ['manning', 'Manning\'s n', ''], ['fill', 'Fill ratio h/d', ''], ['ventRatio', 'Vent size over its stack\'s', ''],
];
/** Tables of rows (a:b) and lists of sizes (a, b, c): key, label, hint. */
export const PLUMBING_TABLES: [string, string, string, 'rows' | 'list'][] = [
  ['flowCurve', 'Design flow curve', 'ΣLU:L/s, read between the rows; never over the fixtures\' summed flows nor under the largest', 'rows'],
  ['pipeSizes', 'Pipe sizes', 'The bores (mm) the suggested size is chosen from', 'list'],
  ['dischargeBySize', 'Discharge units by waste size', 'Waste mm:DU L/s, a waste at or under a row\'s size takes it', 'rows'],
  ['minSlope', 'Least slope by size', 'Size mm:slope %, a drain at or under a row\'s size takes it', 'rows'],
  ['drainSizes', 'Drain sizes', 'The sizes (mm) the suggested drain is chosen from', 'list'],
  ['stackCapacity', 'Stack capacity', 'Size mm:L/s, a stack between rows takes the row under it', 'rows'],
];

/** Rows of two numbers ("1:0.1, 4:0.4") or a list ("12, 16") as text and back; null when one is not a number over 0. */
export const plumbingText = (v: unknown): string => (Array.isArray(v) ? v.map((r) => (Array.isArray(r) ? `${r[0]}:${r[1]}` : String(r))).join(', ') : '');
export function parsePlumbing(text: string, kind: 'rows' | 'list'): (number | [number, number])[] | null {
  const out: (number | [number, number])[] = [];
  for (const part of text.split(',').map((x) => x.trim()).filter(Boolean)) {
    if (kind === 'list') { const n = Number(part); if (!(n > 0)) return null; out.push(n); continue; }
    const m = /^([\d.]+)\s*:\s*([\d.]+)$/.exec(part);
    if (!m || !(Number(m[1]) > 0 && Number(m[2]) > 0)) return null;
    out.push([Number(m[1]), Number(m[2])]);
  }
  return out.length ? out : null;
}

interface SettingsInfo { service: string; values: Record<string, unknown>; indicative: string[] }

/** Plumbing calculation…: the current water or drainage system's values, each the user's own or Lapin's (indicative). */
export function PlumbingDialog() {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const systems = systemsOf(nodes).filter((s) => ['coldWater', 'hotWater', 'drainage'].includes(String(s.props.service)));
  const current = useMep((s) => s.systemId);
  const systemId = systems.find((s) => s.id === current)?.id ?? systems[0]?.id ?? null;
  const [info, setInfo] = useState<SettingsInfo | null>(null);
  const [tables, setTables] = useState<Record<string, string>>({});
  useEffect(() => {
    let live = true;
    if (!systemId) { setInfo(null); return; }
    void query<SettingsInfo>('mep.plumbingSettings', { systemId }).then((r) => {
      if (!live) return;
      setInfo(r);
      if (r) setTables(Object.fromEntries(PLUMBING_TABLES.filter(([k]) => k in r.values).map(([k]) => [k, plumbingText(r.values[k])])));
    });
    return () => { live = false; };
  }, [systemId, version]);
  const close = () => useUi.setState({ dialog: null });
  const save = (key: string, value: unknown) => { if (systemId) void execute('mep.setPlumbingSettings', { systemId, settings: { [key]: value } }); };
  const drainage = info?.service === 'drainage';
  const reset = (key: string) => (info?.indicative.includes(key)
    ? <span className="muted small" title="Lapin's value: indicative, yours to check and change">indicative</span>
    : <button type="button" className="icon mini" title="Back to Lapin's value" aria-label="Back to Lapin's value" onClick={() => save(key, null)}><RotateCcw size={11} /></button>);
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Plumbing calculation" data-dialog="mep-plumbing" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Plumbing calculation</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {!systemId && <p className="muted">The project has no water or drainage system yet.</p>}
          {systemId && info && (
            <>
              {systems.length > 1 && (
                <select value={systemId} onChange={(e) => setMep({ systemId: e.target.value })}>
                  {systems.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
                </select>
              )}
              <dl className="fields" data-mep-plumbing-settings>
                {(drainage ? DRAINAGE_SETTINGS : WATER_SETTINGS).map(([key, label, unit]) => (
                  <div key={key} style={{ display: 'contents' }}>
                    <dt>{label}</dt>
                    <dd><span className="row"><NumberField value={info.values[key] as number} suffix={unit || undefined} onCommit={(v) => save(key, v)} testId={`mep-plumbing-${key}`} />{reset(key)}</span></dd>
                  </div>
                ))}
                {PLUMBING_TABLES.filter(([k]) => k in info.values).map(([key, label, hint, kind]) => (
                  <div key={key} style={{ display: 'contents' }}>
                    <dt title={hint}>{label}</dt>
                    <dd>
                      <span className="row">
                        <input type="text" value={tables[key] ?? ''} data-no-i18n data-testid={`mep-plumbing-${key}`} onChange={(e) => setTables((t) => ({ ...t, [key]: e.target.value }))}
                          onBlur={() => { const rows = parsePlumbing(tables[key] ?? '', kind); if (rows) save(key, rows); else notify(kind === 'list' ? 'Write the sizes as numbers, e.g. 16, 20, 25.' : 'Write the rows as a:b, e.g. 1:0.1, 4:0.4.'); }} />
                        {reset(key)}
                      </span>
                    </dd>
                  </div>
                ))}
              </dl>
              {drainage
                ? <p className="muted small">Q = K √ΣDU, never under the largest fixture's DU; a drain carries A / n R^(2/3) √S at its fill ratio (Manning). Lapin's discharge units, slopes and stack capacities are cautious values of its own, indicative, not the standard's tables: enter your norm's.</p>
                : <p className="muted small">A fixture's loading units are its flow over one unit's; the design flow is read from the curve of ΣLU. R = f ρ v² / 2d (Colebrook–White); fittings Σζ ρ v² / 2. A fixture needs its losses + ρ g Δz + its least pressure at the supply. Lapin's curve and values are indicative, its own: enter your norm's.</p>}
            </>
          )}
        </div>
      </div>
    </div>
  );
}

export const plumbingSettings: ToolDef = { id: 'mep.plumbingSettings', label: 'Plumbing calculation…', icon: Droplets, run: () => useUi.setState({ dialog: 'mepPlumbing' }) };
export const waterSchedule = schedule('mep.scheduleWater', 'Water supply', 'mep-water');
export const drainageSchedule = schedule('mep.scheduleDrainage', 'Drains and stacks', 'mep-drainage');
