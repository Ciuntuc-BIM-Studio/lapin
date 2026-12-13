/**
 * The electrical calculation in the open module (docs/plan-mep.md E2, decisions 3258–3260): what the engine works out on every ask
 * (mep.electricalOf) shown in Properties for a board, a circuit's home run, any run, a box or a device, the circuit's data edited
 * there, the system's values (every one the user's own, Lapin's indicative) in Electrical calculation…, the circuits' schedule; the
 * cables against the current their section carries, the smallest that carries it, a board against its rated current (decision 3270).
 */

import { useEffect, useState } from 'react';
import { Calculator, RotateCcw, X } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { NumberField } from '../../shell/cells';
import { backdropClose } from '../../shell/Dialog';
import { schedule } from './tools';
import { setMep, useMep } from './prefs';
import { systemsOf } from './network';

export interface CircuitInfo {
  id: string; name: string; use: string; phases: number; cosPhi: number; demandFactor: number; section: number; conductor: string;
  connected: number; demand: number; current: number; length: number; drop: number; dropPercent: number; limit: number; ok: boolean;
  capacity: number | null; suggested: number | null; cableOk: boolean;
}
export interface BoardInfo {
  id: string; name: string; phases: number; connected: number; diversity: number; demand: number; current: number; circuits: CircuitInfo[];
  rating: number | null; overloaded: boolean;
}
interface RunInfo { current: number; length: number; section: number; conductor: string; drop: number; dropAtEnd: number; capacity: number | null; suggested: number | null; cableOk: boolean }
export type ElectricalOf =
  | { kind: 'board'; board: BoardInfo }
  | { kind: 'circuit' | 'run'; circuit: CircuitInfo; run: RunInfo; board: string }
  | { kind: 'load'; load: number; circuit: CircuitInfo | null; board?: string; drop?: number; dropPercent?: number };

/** A number as the rows show it: to the digits given, no trailing zeros past them. */
export const fmt = (v: number, digits = 2): string => (Math.round(v * 10 ** digits) / 10 ** digits).toString();

/** A circuit's check as one line: "ΔU 0.79 % ≤ 5 %" or "ΔU 3.41 % > 3 %". */
export const checkText = (c: Pick<CircuitInfo, 'dropPercent' | 'limit' | 'ok'>): string => `ΔU ${fmt(c.dropPercent)} % ${c.ok ? '≤' : '>'} ${fmt(c.limit, 1)} %`;

/**
 * A cable's check as one line: "10 A ≤ 27 A · 1.5 mm² would do" or "30.4 A > 27 A · 4 mm² needed"; without a row for its section,
 * only what would do.
 */
export function cableText(c: Pick<CircuitInfo, 'current' | 'capacity' | 'suggested' | 'cableOk'>): string {
  const would = c.suggested != null ? `${c.suggested} mm² ${c.cableOk ? 'would do' : 'needed'}` : c.current > 0 ? 'over the table' : '';
  const against = c.capacity != null ? `${fmt(c.current, 1)} A ${c.cableOk ? '≤' : '>'} ${fmt(c.capacity, 1)} A` : '';
  return [against, would].filter(Boolean).join(' · ');
}

/** The system's settings as the dialog lists them: key, label, unit. */
export const SETTINGS: [string, string, string][] = [
  ['u0', 'Phase voltage U₀', 'V'], ['u', 'Line voltage U', 'V'], ['cosPhi', 'cos φ', ''],
  ['rhoCopper', 'Resistivity ρ₁, copper', 'Ω mm²/m'], ['rhoAluminium', 'Resistivity ρ₁, aluminium', 'Ω mm²/m'], ['reactance', 'Reactance λ', 'Ω/m'],
  ['limitLighting', 'Voltage drop limit, lighting', '%'], ['limitOther', 'Voltage drop limit, other uses', '%'],
  ['factorLighting', 'Demand factor, lighting', ''], ['factorPower', 'Demand factor, power', ''], ['factorOther', 'Demand factor, other', ''],
  ['sectionLighting', 'Cross-section, lighting', 'mm²'], ['sectionPower', 'Cross-section, power', 'mm²'],
];

/** A table of rows as text ("1:1, 2:0.9, 4:0.8") and back. */
export const diversityText = (rows: [number, number][]): string => rows.map(([c, f]) => `${c}:${f}`).join(', ');
export const rowsText = diversityText;

/** A cable table as text ("1.5:19.5, 2.5:27") back to rows; null when a row is not section:current, both over 0. */
export function parseCapacity(text: string): [number, number][] | null {
  const rows: [number, number][] = [];
  for (const part of text.split(',').map((x) => x.trim()).filter(Boolean)) {
    const m = /^([\d.]+)\s*:\s*([\d.]+)$/.exec(part);
    if (!m) return null;
    const sec = Number(m[1]), amps = Number(m[2]);
    if (!(sec >= 0.5 && amps > 0)) return null;
    rows.push([sec, amps]);
  }
  return rows.length ? rows : null;
}

/** The dialog's tables: key, label, hint, the example in the message when a row is wrong, the parser. */
const TABLES: [string, string, string, string, (t: string) => [number, number][] | null][] = [
  ['diversity', 'Board diversity', 'Circuits:factor, the factor of the largest row at or under a board\'s number of circuits', 'Write the rows as circuits:factor, e.g. 1:1, 2:0.9, 4:0.8.', (t) => parseDiversity(t)],
  ['capacityCopper', 'Cable currents, copper', 'Section mm²:current A, what a cable of that section carries as installed; a section between rows takes the row under it', 'Write the rows as section:current, e.g. 1.5:16, 2.5:20.', parseCapacity],
  ['capacityAluminium', 'Cable currents, aluminium', 'Section mm²:current A, what a cable of that section carries as installed; a section between rows takes the row under it', 'Write the rows as section:current, e.g. 1.5:16, 2.5:20.', parseCapacity],
];
export function parseDiversity(text: string): [number, number][] | null {
  const rows: [number, number][] = [];
  for (const part of text.split(',').map((x) => x.trim()).filter(Boolean)) {
    const m = /^(\d+)\s*:\s*([\d.]+)$/.exec(part);
    if (!m) return null;
    const f = Number(m[2]);
    if (!(f > 0 && f <= 1)) return null;
    rows.push([Number(m[1]), f]);
  }
  return rows.length ? rows : null;
}

function useElectricalOf(id: string): ElectricalOf | null {
  const version = useSession((s) => s.version);
  const [info, setInfo] = useState<ElectricalOf | null>(null);
  useEffect(() => {
    let live = true;
    void query<ElectricalOf>('mep.electricalOf', { id }).then((r) => { if (live) setInfo(r); });
    return () => { live = false; };
  }, [id, version]);
  return info;
}

/** The calculation's rows in Properties (an electrical node or run). */
export function ElectricalRows({ node }: { node: NodeDto }) {
  const info = useElectricalOf(node.id);
  if (!info) return null;
  const ro = !node.editable;
  if (info.kind === 'board') {
    const b = info.board;
    return (
      <>
        <dt>Board</dt>
        <dd data-mep-electrical="board">
          <span data-no-i18n className={b.overloaded ? 'warn' : undefined}>{b.circuits.length} · {fmt(b.connected, 0)} W → {fmt(b.demand, 0)} W · {fmt(b.current, 1)} A{b.rating != null ? ` ${b.overloaded ? '>' : '≤'} ${fmt(b.rating, 1)} A` : ''}</span>
          <span className="row small">
            <span className="muted">Diversity</span>
            <NumberField value={typeof node.props.diversity === 'number' ? node.props.diversity : null} placeholder={fmt(b.diversity)} readOnly={ro} min={0.01} max={1}
              title="The board's own diversity factor; empty: by its number of circuits (the system's table)" onCommit={(v) => void execute('mep.setBoard', { id: node.id, diversity: v })} />
            <select value={String(b.phases)} disabled={ro} onChange={(e) => void execute('mep.setBoard', { id: node.id, phases: Number(e.target.value) })}>
              <option value="1">Single phase</option><option value="3">Three phase</option>
            </select>
          </span>
        </dd>
        <dt>Rated current</dt>
        <dd data-mep-electrical="rating">
          <NumberField value={typeof node.props.rating === 'number' ? node.props.rating : null} placeholder="—" suffix="A" readOnly={ro} min={0.1} max={5000}
            title="The board's rated current (its main switch or incoming device); its demand current over it is flagged. Empty: not checked"
            onCommit={(v) => void execute('mep.setBoard', { id: node.id, rating: v })} />
          {b.overloaded && <span className="warn small"> overloaded</span>}
        </dd>
        {b.circuits.map((c) => (
          <dd key={c.id} className={c.ok && c.cableOk ? 'small' : 'small warn'} data-no-i18n>
            <button type="button" className="link" onClick={() => useUi.setState({ selected: [c.id], selection: c.id })}>{c.name}</button> · {fmt(c.demand, 0)} W · {fmt(c.current, 1)} A · {checkText(c)}{c.cableOk ? '' : ' · cable over'}
          </dd>
        ))}
      </>
    );
  }
  if (info.kind === 'load') {
    return (
      <>
        <dt>Load</dt>
        <dd data-mep-electrical="load"><span data-no-i18n>{fmt(info.load, 0)} W </span>
          {info.circuit && <span className="muted small" data-no-i18n> · {info.board} {info.circuit.name}{info.dropPercent != null ? ` · ΔU ${fmt(info.dropPercent)} %` : ''}</span>}
          {!info.circuit && <span className="muted small" title="No run joins it to a board">on no board</span>}
        </dd>
      </>
    );
  }
  const c = info.circuit;
  const r = info.run;
  return (
    <>
      <dt>Circuit</dt>
      <dd data-mep-electrical={info.kind} className={c.ok ? '' : 'warn'}>
        <span data-no-i18n>{info.board} {c.name} · {fmt(c.connected, 0)} W → {fmt(c.demand, 0)} W · {fmt(c.current, 1)} A · {checkText(c)}</span>
      </dd>
      <dt title="The circuit's current against what its section carries (the system's cable table), and the smallest section that carries it">Cable</dt>
      <dd data-mep-electrical="cable" className={c.cableOk ? 'small' : 'small warn'} data-no-i18n>{c.section} mm² {c.conductor === 'aluminium' ? 'Al' : 'Cu'} · {cableText(c)}</dd>
      <dt>This run</dt>
      <dd className={r.cableOk ? 'small' : 'small warn'} data-no-i18n>{fmt(r.current, 1)} A · {fmt(r.length)} m · {r.section} mm² {r.conductor === 'aluminium' ? 'Al' : 'Cu'} · ΔU {fmt(r.drop)} V{r.capacity != null ? ` · ${r.cableOk ? '≤' : '>'} ${fmt(r.capacity, 1)} A` : ''}</dd>
      {info.kind === 'circuit' && <CircuitFields node={node} c={c} readOnly={ro} />}
      {info.kind === 'run' && (
        <>
          <dt>Own section</dt>
          <dd><NumberField value={typeof node.props.section === 'number' ? node.props.section : null} placeholder={String(r.section)} suffix="mm²" readOnly={ro} min={0.5} max={400}
            title="This run's own cross-section; empty: the circuit's" onCommit={(v) => void execute('mep.setCircuit', { runId: node.id, section: v })} /></dd>
        </>
      )}
    </>
  );
}

/** A circuit's data on its home run, each over the system's values (empty: the system's). */
function CircuitFields({ node, c, readOnly }: { node: NodeDto; c: CircuitInfo; readOnly: boolean }) {
  const set = (k: string, v: unknown) => void execute('mep.setCircuit', { runId: node.id, [k]: v });
  const own = (k: string) => (typeof node.props[k] === 'number' ? (node.props[k] as number) : null);
  return (
    <>
      <dt>Circuit name</dt>
      <dd><input type="text" defaultValue={typeof node.props.circuit === 'string' ? node.props.circuit : ''} placeholder={c.name} readOnly={readOnly} data-no-i18n
        onBlur={(e) => { const v = e.target.value.trim(); if (v !== (node.props.circuit ?? '')) set('circuit', v || null); }} /></dd>
      <dt>Use</dt>
      <dd>
        <select value={typeof node.props.use === 'string' ? node.props.use : ''} disabled={readOnly} onChange={(e) => set('use', e.target.value || null)}>
          <option value="">Auto</option><option value="lighting">Lighting</option><option value="power">Power</option><option value="other">Other</option>
        </select>
        <select value={String(c.phases)} disabled={readOnly} onChange={(e) => set('phases', Number(e.target.value))}>
          <option value="1">Single phase</option><option value="3">Three phase</option>
        </select>
      </dd>
      <dt>cos φ</dt>
      <dd><NumberField value={own('cosPhi')} placeholder={fmt(c.cosPhi)} readOnly={readOnly} min={0.1} max={1} onCommit={(v) => set('cosPhi', v)} /></dd>
      <dt>Demand factor</dt>
      <dd><NumberField value={own('demandFactor')} placeholder={fmt(c.demandFactor)} readOnly={readOnly} min={0.01} max={1} onCommit={(v) => set('demandFactor', v)} /></dd>
      <dt>Cross-section</dt>
      <dd>
        <NumberField value={own('section')} placeholder={String(c.section)} suffix="mm²" readOnly={readOnly} min={0.5} max={400} onCommit={(v) => set('section', v)} />
        <select value={c.conductor} disabled={readOnly} onChange={(e) => set('conductor', e.target.value)}>
          <option value="copper">Copper</option><option value="aluminium">Aluminium</option>
        </select>
      </dd>
      <dt>Voltage drop limit</dt>
      <dd><NumberField value={own('dropLimit')} placeholder={fmt(c.limit, 1)} suffix="%" readOnly={readOnly} min={0.1} max={20} onCommit={(v) => set('dropLimit', v)} /></dd>
    </>
  );
}

interface SettingsInfo { values: Record<string, number | [number, number][]>; defaults: Record<string, number | [number, number][]>; indicative: string[] }

/** Electrical calculation…: the current electrical system's values, each the user's own or Lapin's (indicative), reset one by one. */
export function ElectricalDialog() {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const systems = systemsOf(nodes).filter((s) => s.props.service === 'electrical');
  const current = useMep((s) => s.systemId);
  const systemId = systems.find((s) => s.id === current)?.id ?? systems[0]?.id ?? null;
  const [info, setInfo] = useState<SettingsInfo | null>(null);
  const [tables, setTables] = useState<Record<string, string>>({});
  useEffect(() => {
    let live = true;
    if (!systemId) { setInfo(null); return; }
    void query<SettingsInfo>('mep.electricalSettings', { systemId }).then((r) => { if (live) { setInfo(r); if (r) setTables(Object.fromEntries(TABLES.map(([k]) => [k, rowsText((r.values[k] ?? []) as [number, number][])]))); } });
    return () => { live = false; };
  }, [systemId, version]);
  const close = () => useUi.setState({ dialog: null });
  const save = (key: string, value: unknown) => { if (systemId) void execute('mep.setElectricalSettings', { systemId, settings: { [key]: value } }); };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Electrical calculation" data-dialog="mep-electrical" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Electrical calculation</span><button type="button" className="icon" onClick={close} title="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {!systemId && <p className="muted">The project has no electrical system yet.</p>}
          {systemId && (
            <>
              {systems.length > 1 && (
                <select value={systemId} onChange={(e) => setMep({ systemId: e.target.value })}>
                  {systems.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
                </select>
              )}
              <dl className="fields" data-mep-electrical-settings>
                {info && SETTINGS.map(([key, label, unit]) => {
                  const indicative = info.indicative.includes(key);
                  return (
                    <div key={key} style={{ display: 'contents' }}>
                      <dt>{label}</dt>
                      <dd>
                        <span className="row">
                          <NumberField value={info.values[key] as number} suffix={unit || undefined} onCommit={(v) => save(key, v)} testId={`mep-electrical-${key}`} />
                          {indicative ? <span className="muted small" title="Lapin's value: indicative, yours to check and change">indicative</span>
                            : <button type="button" className="icon mini" title="Back to Lapin's value" onClick={() => save(key, null)}><RotateCcw size={11} /></button>}
                        </span>
                      </dd>
                    </div>
                  );
                })}
                {info && TABLES.map(([key, label, hint, example, parse]) => (
                  <div key={key} style={{ display: 'contents' }}>
                    <dt title={hint}>{label}</dt>
                    <dd>
                      <span className="row">
                        <input type="text" value={tables[key] ?? ''} data-no-i18n data-testid={`mep-electrical-${key}`} onChange={(e) => setTables((t) => ({ ...t, [key]: e.target.value }))}
                          onBlur={() => { const rows = parse(tables[key] ?? ''); if (rows) save(key, rows); else notify(example); }} />
                        {info.indicative.includes(key) ? <span className="muted small" title="Lapin's value: indicative, yours to check and change">indicative</span>
                          : <button type="button" className="icon mini" title="Back to Lapin's value" onClick={() => save(key, null)}><RotateCcw size={11} /></button>}
                      </span>
                    </dd>
                  </div>
                ))}
              </dl>
              <p className="muted small">I = P / (U₀ cos φ), three phase P / (√3 U cos φ); ΔU = b (ρ₁ L / S cos φ + λ L sin φ) I, b = 2 single phase, 1 three phase (IEC 60364-5-52, Annex G). Lapin's values are indicative: the norms and factors are yours.</p>
              <p className="muted small">A cable carries the current of its section's row; the suggested section is the smallest that carries it. Lapin's cable currents are an indicative ladder of its own, not the standard's table: enter your installation's from the norm (its method, grouping and temperature).</p>
            </>
          )}
        </div>
      </div>
    </div>
  );
}

export const electricalSettings: ToolDef = { id: 'mep.electricalSettings', label: 'Electrical calculation…', icon: Calculator, run: () => useUi.setState({ dialog: 'mepElectrical' }) };
export const circuitSchedule = schedule('mep.scheduleCircuits', 'Electrical circuits', 'mep-circuits');
