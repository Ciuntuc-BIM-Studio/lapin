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
import { t, useLang } from '../../i18n';
import { boardText, LoadCircuitRow, RunCircuitsRows, type RunCircuitInfo } from './circuits';

/** How a cable is laid (E3, decision 3370): its method, the circuits grouped with it, the ambient, and their factors. */
export interface LaidInfo { method: string; methodFactor: number; grouped: number; groupingFactor: number; ambient: number; ambientFactor: number; factor: number }
/** A circuit's protective device and its coordination (E3, decision 3369). */
export interface DeviceInfo {
  kind: string; rated: number | null; curve: string | null; breaking: number | null; residual: number | null;
  ib: number; iz: number | null; i2: number | null; i2Limit: number; faultCurrent: number | null;
  ibOk: boolean; izOk: boolean; i2Ok: boolean; breakingOk: boolean | null; ok: boolean;
}
export interface CircuitInfo {
  id: string; name: string; use: string; phases: number; cosPhi: number; demandFactor: number; section: number; conductor: string;
  connected: number; demand: number; current: number; length: number; drop: number; dropPercent: number; limit: number; ok: boolean;
  capacity: number | null; suggested: number | null; cableOk: boolean;
  laid?: LaidInfo | null; iz?: number | null; device?: DeviceInfo | null; protectionOk?: boolean; suggestedRating?: number | null;
  /** A circuit record's (decision 3696) rather than one worked out from a board's run; its system, board, nominal voltage, the loads its runs do not reach. */
  record?: boolean; systemId?: string | null; boardId?: string | null; voltage?: number; unrouted?: string[]; runs?: RunInfo[]; loads?: string[];
}
export interface BoardInfo {
  id: string; name: string; phases: number; connected: number; diversity: number; demand: number; current: number; circuits: CircuitInfo[];
  rating: number | null; overloaded: boolean; faultCurrent?: number | null;
}
interface RunInfo { id?: string; current: number; length: number; section: number; conductor: string; drop: number; dropAtEnd: number; capacity: number | null; suggested: number | null; cableOk: boolean; laid?: LaidInfo | null }
export type ElectricalOf =
  | { kind: 'board'; board: BoardInfo }
  | { kind: 'circuit' | 'run'; circuit: CircuitInfo | null; run: RunInfo | null; board: string | null; circuits?: RunCircuitInfo[] }
  | { kind: 'load'; load: number; circuit: CircuitInfo | null; board?: string; drop?: number; dropPercent?: number; assigned?: string | null }
  | { kind: 'record'; circuit: CircuitInfo | null; board: string | null; system: string };

/** A number as the rows show it: to the digits given, no trailing zeros past them. */
export const fmt = (v: number, digits = 2): string => (Math.round(v * 10 ** digits) / 10 ** digits).toString();

/** A circuit's check as one line: "ΔU 0.79 % ≤ 5 %" or "ΔU 3.41 % > 3 %". */
export const checkText = (c: Pick<CircuitInfo, 'dropPercent' | 'limit' | 'ok'>): string => `ΔU ${fmt(c.dropPercent)} % ${c.ok ? '≤' : '>'} ${fmt(c.limit, 1)} %`;

/**
 * A cable's check as one line: "10 A ≤ 27 A · 1.5 mm² would do" or "30.4 A > 27 A · 4 mm² needed"; without a row for its section,
 * only what would do.
 */
export function cableText(c: Pick<CircuitInfo, 'current' | 'capacity' | 'suggested' | 'cableOk'>): string {
  const would = c.suggested != null ? `${c.suggested} mm² ${t(c.cableOk ? 'would do' : 'needed')}` : c.current > 0 ? t('over the table') : '';
  const against = c.capacity != null ? `${fmt(c.current, 1)} A ${c.cableOk ? '≤' : '>'} ${fmt(c.capacity, 1)} A` : '';
  return [against, would].filter(Boolean).join(' · ');
}

/** A device as the rows name it, as the engine does: "C16", "B10 30 mA", "gG 20 A", "MCB" with no rating. */
export function deviceText(d: Pick<DeviceInfo, 'kind' | 'rated' | 'curve' | 'residual'>): string {
  const amps = d.rated != null ? fmt(d.rated) : '';
  const main = d.kind === 'fuse' ? `${d.curve ?? t('fuse')} ${amps ? `${amps} A` : ''}`.trim()
    : d.curve && amps ? `${d.curve}${amps}` : amps ? `${amps} A` : d.kind.toUpperCase();
  return d.residual != null ? `${main} ${fmt(d.residual)} mA` : main;
}

/**
 * A device's coordination in one line: "Ib 10 A ≤ In 16 A ≤ Iz 20 A" with "I2 32 A > 1.45 Iz 29 A" when that fails and the breaking
 * capacity against the board's fault current when both are known; "In not set" without a rated current.
 */
export function coordinationText(d: DeviceInfo): string {
  if (d.rated == null) return `Ib ${fmt(d.ib, 1)} A · In ${t('not set')}`;
  const parts = [`Ib ${fmt(d.ib, 1)} A ${d.ibOk ? '≤' : '>'} In ${fmt(d.rated, 1)} A${d.iz != null ? ` ${d.izOk ? '≤' : '>'} Iz ${fmt(d.iz, 1)} A` : ''}`];
  if (!d.i2Ok && d.i2 != null && d.iz != null) parts.push(`I2 ${fmt(d.i2, 1)} A > ${fmt(d.i2Limit)} Iz ${fmt(d.i2Limit * d.iz, 1)} A`);
  if (d.breakingOk != null && d.breaking != null && d.faultCurrent != null) parts.push(`${fmt(d.breaking)} kA ${d.breakingOk ? '≥' : '<'} ${fmt(d.faultCurrent)} kA`);
  return parts.join(' · ');
}

/** How a cable is laid in one line: "clipped · 1 circuit · 30 °C → × 1". */
export const laidText = (l: LaidInfo): string =>
  `${t(l.method)} · ${l.grouped} ${t(l.grouped === 1 ? 'circuit' : 'circuits')} · ${fmt(l.ambient, 1)} °C → × ${fmt(l.factor, 3)}`;

/** Lapin's installation methods by name, as the interface says them; a method of the user's own keeps its name. */
export const METHOD_LABELS: Record<string, string> = {
  clipped: 'Clipped direct', conduit: 'In conduit', insulated: 'In an insulated wall', tray: 'On a tray or in free air', buried: 'Buried in a duct',
};

/** The installation methods as text ("clipped:1, conduit:0.85") back to rows; null when a row is not name:factor (a factor over 0, at most 2) or a name is twice. */
export function parseMethods(text: string): [string, number][] | null {
  const rows: [string, number][] = [];
  for (const part of text.split(',').map((x) => x.trim()).filter(Boolean)) {
    const m = /^([^:]{1,40}?)\s*:\s*([\d.]+)$/.exec(part);
    if (!m) return null;
    const name = m[1].trim(), f = Number(m[2]);
    if (!name || !(f > 0 && f <= 2) || rows.some(([n]) => n === name)) return null;
    rows.push([name, f]);
  }
  return rows.length ? rows : null;
}

/** A list of rated currents ("6, 10, 16") back to numbers; null when one is not a number over 0. */
export function parseRatings(text: string): number[] | null {
  const parts = text.split(',').map((x) => x.trim()).filter(Boolean);
  const out = parts.map(Number);
  return out.length && out.every((x) => x > 0 && Number.isFinite(x)) ? out : null;
}

/** The system's settings as the dialog lists them: key, label, unit. */
export const SETTINGS: [string, string, string][] = [
  ['u0', 'Phase voltage U₀', 'V'], ['u', 'Line voltage U', 'V'], ['cosPhi', 'cos φ', ''],
  ['rhoCopper', 'Resistivity ρ₁, copper', 'Ω mm²/m'], ['rhoAluminium', 'Resistivity ρ₁, aluminium', 'Ω mm²/m'], ['reactance', 'Reactance λ', 'Ω/m'],
  ['limitLighting', 'Voltage drop limit, lighting', '%'], ['limitOther', 'Voltage drop limit, other uses', '%'],
  ['factorLighting', 'Demand factor, lighting', ''], ['factorPower', 'Demand factor, power', ''], ['factorOther', 'Demand factor, other', ''],
  ['sectionLighting', 'Cross-section, lighting', 'mm²'], ['sectionPower', 'Cross-section, power', 'mm²'],
  ['ambient', 'Ambient temperature', '°C'], ['referenceAmbient', 'Cable tables\' reference ambient', '°C'], ['conductorMax', 'Conductor\'s highest temperature', '°C'],
  ['i2Breaker', 'I2 / In, circuit breakers', ''], ['i2Fuse', 'I2 / In, fuses', ''], ['i2Limit', 'I2 at most, × Iz', ''],
];

/** A table of rows as text ("1:1, 2:0.9, 4:0.8") and back; a plain list as "6, 10, 16". */
export const diversityText = (rows: ([number | string, number] | number)[]): string => rows.map((r) => (Array.isArray(r) ? `${r[0]}:${r[1]}` : String(r))).join(', ');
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
const TABLES: [string, string, string, string, (t: string) => unknown[] | null][] = [
  ['diversity', 'Board diversity', 'Circuits:factor, the factor of the largest row at or under a board\'s number of circuits', 'Write the rows as circuits:factor, e.g. 1:1, 2:0.9, 4:0.8.', (t) => parseDiversity(t)],
  ['capacityCopper', 'Cable currents, copper', 'Section mm²:current A, what a cable of that section carries as installed; a section between rows takes the row under it', 'Write the rows as section:current, e.g. 1.5:16, 2.5:20.', parseCapacity],
  ['capacityAluminium', 'Cable currents, aluminium', 'Section mm²:current A, what a cable of that section carries as installed; a section between rows takes the row under it', 'Write the rows as section:current, e.g. 1.5:16, 2.5:20.', parseCapacity],
  ['methods', 'Installation methods', 'Name:factor over the cable tables; the first is the system\'s default method', 'Write the methods as name:factor, e.g. clipped:1, conduit:0.85.', parseMethods],
  ['grouping', 'Grouping factors', 'Circuits laid together:factor, the factor of the largest row at or under a cable\'s number', 'Write the rows as circuits:factor, e.g. 1:1, 2:0.75, 3:0.65.', (t) => parseDiversity(t)],
  ['ratings', 'Protective devices\' rated currents', 'The rated currents (A) the suggested In is chosen from', 'Write the rated currents as numbers, e.g. 6, 10, 16, 20.', parseRatings],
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
  // The lines built with numbers in them say their words in the interface's language (t), drawn again when it changes.
  useLang((s) => s.lang);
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
        <dt>Fault current</dt>
        <dd data-mep-electrical="fault">
          <NumberField value={typeof node.props.faultCurrent === 'number' ? node.props.faultCurrent : null} placeholder="—" suffix="kA" readOnly={ro} min={0.1} max={200}
            title="The prospective short-circuit current at the board (yours, from the supply); each circuit's device must break it. Empty: not checked"
            onCommit={(v) => void execute('mep.setBoard', { id: node.id, faultCurrent: v })} />
        </dd>
        {b.circuits.map((c) => (
          <dd key={c.id} className={c.ok && c.cableOk ? 'small wide' : 'small wide warn'} data-no-i18n>
            <button type="button" className="link" onClick={() => useUi.setState({ selected: [c.id], selection: c.id })}>{c.name}</button> · {c.device ? `${deviceText(c.device)} · ` : ''}{fmt(c.demand, 0)} W · {fmt(c.current, 1)} A · {checkText(c)}{c.cableOk ? '' : ` · ${t('cable over')}`}{c.protectionOk === false ? ` · ${t('protection')}` : ''}
          </dd>
        ))}
      </>
    );
  }
  if (info.kind === 'record') return null;
  if (info.kind === 'load') {
    return (
      <>
        <dt>Load</dt>
        <dd data-mep-electrical="load"><span data-no-i18n>{fmt(info.load, 0)} W </span>
          {info.circuit && <span className="muted small" data-no-i18n> · {info.board} {info.circuit.name}{info.dropPercent != null ? ` · ΔU ${fmt(info.dropPercent)} %` : ''}</span>}
          {!info.circuit && <span className="muted small" title="No run joins it to a board">on no board</span>}
        </dd>
        <LoadCircuitRow node={node} assigned={info.assigned ?? null} />
      </>
    );
  }
  const c = info.circuit;
  const r = info.run;
  const circuits = info.circuits ?? [];
  // A run of circuit records (decision 3696): each circuit listed with what it carries here; the run's own cable while it carries one, how it is laid.
  if (!c || !r || info.kind === 'run' && (c.record || circuits.length > 1)) {
    return (
      <>
        <RunCircuitsRows node={node} circuits={circuits} />
        {r && <dd className={r.cableOk ? 'small wide' : 'small wide warn'} data-no-i18n data-mep-electrical="run">{fmt(r.length)} m{circuits.length === 1 ? ` · ${r.section} mm² ${r.conductor === 'aluminium' ? 'Al' : 'Cu'}${r.capacity != null ? ` · ${fmt(r.current, 1)} A ${r.cableOk ? '≤' : '>'} ${fmt(r.capacity, 1)} A` : ''}` : ''}</dd>}
        {r?.laid && <dd className="small muted wide" data-no-i18n data-mep-electrical="laid">{laidText({ ...r.laid, method: METHOD_LABELS[r.laid.method] ?? r.laid.method })}</dd>}
        {circuits.length === 1 && (
          <>
            <dt>Own section</dt>
            <dd><NumberField value={typeof node.props.section === 'number' ? node.props.section : null} placeholder={r ? String(r.section) : '—'} suffix="mm²" readOnly={ro} min={0.5} max={400}
              title="This run's own cross-section; empty: the circuit's" onCommit={(v) => void execute('mep.setCircuit', { runId: node.id, section: v })} /></dd>
          </>
        )}
        {circuits.length > 0 && <LaidFields target={{ runId: node.id }} props={node.props} systemId={systemOfNode(node)} laid={r?.laid ?? null} readOnly={ro} />}
      </>
    );
  }
  return (
    <>
      <dt>Circuit</dt>
      <dd data-mep-electrical={info.kind} className={c.ok ? '' : 'warn'}>
        <span data-no-i18n>{info.board} {c.name} · {fmt(c.connected, 0)} W → {fmt(c.demand, 0)} W · {fmt(c.current, 1)} A · {checkText(c)}</span>
      </dd>
      <dt title="The circuit's current against what its section carries (the system's cable table), and the smallest section that carries it">Cable</dt>
      <dd data-mep-electrical="cable" className={c.cableOk ? 'small' : 'small warn'} data-no-i18n>{c.section} mm² {c.conductor === 'aluminium' ? 'Al' : 'Cu'} · {cableText(c)}</dd>
      {c.device && (
        <>
          <dt title="The circuit's protective device against its current and its weakest cable: Ib ≤ In ≤ Iz, I2 ≤ 1.45 Iz">Protection</dt>
          <dd data-mep-electrical="protection" className={c.device.ok ? 'small' : 'small warn'} data-no-i18n>{deviceText(c.device)} · {coordinationText(c.device)}</dd>
        </>
      )}
      <dt>This run</dt>
      <dd className={r.cableOk ? 'small' : 'small warn'} data-no-i18n>{fmt(r.current, 1)} A · {fmt(r.length)} m · {r.section} mm² {r.conductor === 'aluminium' ? 'Al' : 'Cu'} · ΔU {fmt(r.drop)} V{r.capacity != null ? ` · ${r.cableOk ? '≤' : '>'} ${fmt(r.capacity, 1)} A` : ''}</dd>
      {r.laid && <dd className="small muted wide" data-no-i18n data-mep-electrical="laid">{laidText({ ...r.laid, method: METHOD_LABELS[r.laid.method] ?? r.laid.method })}</dd>}
      {info.kind === 'circuit' && <CircuitFields target={{ runId: node.id }} props={node.props} systemId={systemOfNode(node)} c={c} readOnly={ro} />}
      {info.kind === 'run' && (
        <>
          <dt>Own section</dt>
          <dd><NumberField value={typeof node.props.section === 'number' ? node.props.section : null} placeholder={String(r.section)} suffix="mm²" readOnly={ro} min={0.5} max={400}
            title="This run's own cross-section; empty: the circuit's" onCommit={(v) => void execute('mep.setCircuit', { runId: node.id, section: v })} /></dd>
          <LaidFields target={{ runId: node.id }} props={node.props} systemId={systemOfNode(node)} laid={r.laid ?? null} readOnly={ro} />
        </>
      )}
      <RunCircuitsRows node={node} circuits={circuits} />
    </>
  );
}

const systemOfNode = (n: NodeDto): string | null => (typeof n.props.systemId === 'string' ? n.props.systemId : null);

/**
 * A circuit record's Properties (decision 3696): its results (load, current, ΔU against its limit, its cable, its protection), its
 * system and board, its runs' length and its devices, and its own data over its system's.
 */
export function CircuitSection({ node }: { node: NodeDto }) {
  useLang((s) => s.lang);
  const info = useElectricalOf(node.id);
  const nodes = useSession((s) => s.nodes);
  const systems = systemsOf(nodes).filter((s) => s.props.service === 'electrical');
  const boards = [...nodes.values()].filter((n) => n.props.role === 'panel').sort((a, b) => a.name.localeCompare(b.name));
  const ro = !node.editable;
  const c = info?.kind === 'record' ? info.circuit : null;
  const own = typeof node.props.boardId === 'string' ? node.props.boardId : null;
  const set = (patch: Record<string, unknown>) => void execute('mep.setCircuit', { circuitId: node.id, ...patch });
  return (
    <div className="layers">
      <dl className="fields" data-mep-circuit={node.id}>
        <dt>Name</dt>
        <dd><input type="text" key={node.name} defaultValue={node.name} readOnly={ro} data-no-i18n data-testid="mep-circuit-name"
          onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== node.name) set({ name: v }); }} /></dd>
        <dt title="The electrical system the circuit belongs to (a system holds several circuits)">System</dt>
        <dd>
          <select value={systemOfNode(node) ?? ''} disabled={ro} onChange={(e) => void execute('mep.moveCircuit', { circuitId: node.id, systemId: e.target.value })}>
            {systems.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
          </select>
        </dd>
        <dt title="The board the circuit leaves: its own, else the one its runs reach">Distribution board</dt>
        <dd>
          <select value={own ?? ''} disabled={ro} onChange={(e) => set({ boardId: e.target.value || null })}>
            <option value="" data-no-i18n>{boardText(null, c?.boardId ?? null, nodes)}</option>
            {boards.map((b) => <option key={b.id} value={b.id} data-no-i18n>{b.name}</option>)}
          </select>
        </dd>
        {c && (
          <>
            <dt>Circuit</dt>
            <dd data-mep-electrical="record" className={c.ok ? '' : 'warn'}>
              <span data-no-i18n>{fmt(c.connected, 0)} W → {fmt(c.demand, 0)} W · {fmt(c.current, 1)} A · {fmt(c.voltage ?? 230, 0)} V · {checkText(c)}</span>
            </dd>
            <dt title="The lengths of the runs that carry it, summed">Length</dt>
            <dd data-no-i18n data-mep-electrical="length">{fmt(c.length)} m · {c.runs?.length ?? 0} {t((c.runs?.length ?? 0) === 1 ? 'run' : 'runs')} · {c.loads?.length ?? 0} {t((c.loads?.length ?? 0) === 1 ? 'load' : 'loads')}</dd>
            {(c.unrouted?.length ?? 0) > 0 && <dd className="small warn wide" title="Devices assigned to the circuit that its runs do not reach: in its load, their drop not known">{c.unrouted!.length} {t('not on its runs')}</dd>}
            <dt title="The circuit's current against what its section carries (the system's cable table), and the smallest section that carries it">Cable</dt>
            <dd data-mep-electrical="cable" className={c.cableOk ? 'small' : 'small warn'} data-no-i18n>{c.section} mm² {c.conductor === 'aluminium' ? 'Al' : 'Cu'} · {cableText(c)}</dd>
            {c.device && (
              <>
                <dt title="The circuit's protective device against its current and its weakest cable: Ib ≤ In ≤ Iz, I2 ≤ 1.45 Iz">Protection</dt>
                <dd data-mep-electrical="protection" className={c.device.ok ? 'small' : 'small warn'} data-no-i18n>{deviceText(c.device)} · {coordinationText(c.device)}</dd>
              </>
            )}
            <dt title="The circuit's nominal voltage; empty: the system's (U₀, or U three phase)">Nominal voltage</dt>
            <dd><NumberField value={typeof node.props.voltage === 'number' ? node.props.voltage : null} placeholder={fmt(c.voltage ?? 230, 0)} suffix="V" readOnly={ro} min={1} max={100000} onCommit={(v) => set({ voltage: v })} /></dd>
            <CircuitFields target={{ circuitId: node.id }} props={node.props} systemId={systemOfNode(node)} c={c} readOnly={ro} named={false} />
          </>
        )}
      </dl>
      <div className="row" style={{ gap: 4, marginTop: 6 }}>
        <button type="button" className="btn small" disabled={ro} title="Delete the circuit: its runs and devices let go of it" onClick={() => void execute('mep.deleteCircuit', { id: node.id })}>Delete circuit</button>
      </div>
    </div>
  );
}

type Props = NodeDto['props'];
type Target = { runId: string } | { circuitId: string };

/** A circuit's data (on its record, or on a derived circuit's home run, which makes it a record), each over the system's values (empty: the system's). */
function CircuitFields({ target, props, systemId, c, readOnly, named = true }: { target: Target; props: Props; systemId: string | null; c: CircuitInfo; readOnly: boolean; named?: boolean }) {
  const set = (k: string, v: unknown) => void execute('mep.setCircuit', { ...target, [k]: v });
  const own = (k: string) => (typeof props[k] === 'number' ? (props[k] as number) : null);
  return (
    <>
      {named && <dt>Circuit name</dt>}
      {named && <dd><input type="text" defaultValue={typeof props.circuit === 'string' ? props.circuit : ''} placeholder={c.name} readOnly={readOnly} data-no-i18n
        onBlur={(e) => { const v = e.target.value.trim(); if (v !== (props.circuit ?? '')) set('circuit', v || null); }} /></dd>}
      <dt>Use</dt>
      <dd>
        <select value={typeof props.use === 'string' ? props.use : ''} disabled={readOnly} onChange={(e) => set('use', e.target.value || null)}>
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
      <LaidFields target={target} props={props} systemId={systemId} laid={c.laid ?? null} readOnly={readOnly} />
      <dt title="The circuit's protective device on its board: kind, rated current In, curve or class, breaking capacity, residual current">Device</dt>
      <dd data-mep-electrical="device">
        <span className="row">
          <select value={typeof props.protection === 'string' ? props.protection : ''} disabled={readOnly} onChange={(e) => set('protection', e.target.value || null)} data-testid="mep-circuit-protection">
            <option value="">None</option><option value="mcb">Circuit breaker (MCB)</option><option value="rcbo">RCBO</option><option value="fuse">Fuse</option>
          </select>
          <NumberField value={own('rated')} placeholder={c.suggestedRating != null ? String(c.suggestedRating) : 'In'} suffix="A" readOnly={readOnly} min={0.1} max={5000}
            title="Rated current In; the placeholder is the smallest of the system's ratings that carries the circuit's current" onCommit={(v) => set('rated', v)} testId="mep-circuit-rated" />
          <select value={typeof props.curve === 'string' ? props.curve : ''} disabled={readOnly} onChange={(e) => set('curve', e.target.value || null)} title="Curve (breakers) or class (fuses)">
            <option value="">—</option>
            {CURVES.map((x) => <option key={x} value={x} data-no-i18n>{x}</option>)}
          </select>
        </span>
        <span className="row small">
          <NumberField value={own('breaking')} placeholder="—" suffix="kA" readOnly={readOnly} min={0.1} max={200} title="Breaking capacity, checked against the board's fault current" onCommit={(v) => set('breaking', v)} />
          <NumberField value={own('residual')} placeholder="—" suffix="mA" readOnly={readOnly} min={1} max={3000} title="Residual current (an RCBO's, or an RCD's on the circuit)" onCommit={(v) => set('residual', v)} />
        </span>
        {c.suggestedRating != null && !c.device && <span className="muted small" data-no-i18n>In {c.suggestedRating} A {t('would do')}</span>}
      </dd>
    </>
  );
}

const CURVES = ['B', 'C', 'D', 'K', 'Z', 'gG', 'aM'];

/** How a circuit's cable (on its home run) or a run's own is laid: its method, the circuits grouped with it, the ambient (empty: the circuit's, else the system's). */
function LaidFields({ target, props, systemId, laid, readOnly }: { target: Target; props: Props; systemId: string | null; laid: LaidInfo | null; readOnly: boolean }) {
  const [methods, setMethods] = useState<string[]>([]);
  const version = useSession((s) => s.version);
  useEffect(() => {
    let live = true;
    if (!systemId) return;
    void query<SettingsInfo>('mep.electricalSettings', { systemId }).then((r) => { if (live && r) setMethods(((r.values.methods ?? []) as [string, number][]).map(([n]) => n)); });
    return () => { live = false; };
  }, [systemId, version]);
  const set = (k: string, v: unknown) => void execute('mep.setCircuit', { ...target, [k]: v });
  const own = (k: string) => (typeof props[k] === 'number' ? (props[k] as number) : null);
  return (
    <>
      <dt title="How the cable is laid: its method's factor × the grouping factor × the ambient factor over the cable table give Iz">Installation method</dt>
      <dd data-mep-electrical="installation">
        <span className="row">
          <select value={typeof props.method === 'string' ? props.method : ''} disabled={readOnly} onChange={(e) => set('method', e.target.value || null)} data-testid="mep-circuit-method">
            <option value="">Auto</option>
            {methods.map((x) => METHOD_LABELS[x] ? <option key={x} value={x}>{METHOD_LABELS[x]}</option> : <option key={x} value={x} data-no-i18n>{x}</option>)}
          </select>
        </span>
        <span className="row small">
          <NumberField value={own('grouped')} placeholder={String(laid?.grouped ?? 1)} readOnly={readOnly} min={1} max={100} title="Circuits laid together with this one" onCommit={(v) => set('grouped', v)} />
          <NumberField value={own('ambient')} placeholder={fmt(laid?.ambient ?? 30, 1)} suffix="°C" readOnly={readOnly} min={-40} max={90} title="The ambient temperature where the cable is laid" onCommit={(v) => set('ambient', v)} />
          {laid && <span className="muted" data-no-i18n>× {fmt(laid.factor, 3)}</span>}
        </span>
      </dd>
    </>
  );
}

type SettingValue = number | [number | string, number][] | number[];
interface SettingsInfo { values: Record<string, SettingValue>; defaults: Record<string, SettingValue>; indicative: string[] }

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
        <header className="dialog-head"><span className="panel-title">Electrical calculation</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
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
                            : <button type="button" className="icon mini" title="Back to Lapin's value" aria-label="Back to Lapin's value" onClick={() => save(key, null)}><RotateCcw size={11} /></button>}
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
                          : <button type="button" className="icon mini" title="Back to Lapin's value" aria-label="Back to Lapin's value" onClick={() => save(key, null)}><RotateCcw size={11} /></button>}
                      </span>
                    </dd>
                  </div>
                ))}
              </dl>
              <p className="muted small">I = P / (U₀ cos φ), three phase P / (√3 U cos φ); ΔU = b (ρ₁ L / S cos φ + λ L sin φ) I, b = 2 single phase, 1 three phase (IEC 60364-5-52, Annex G). Lapin's values are indicative: the norms and factors are yours.</p>
              <p className="muted small">A cable carries the current of its section's row; the suggested section is the smallest that carries it. Lapin's cable currents are an indicative ladder of its own, not the standard's table: enter your installation's from the norm (its method, grouping and temperature).</p>
              <p className="muted small">Iz = the table's current × the method's factor × the grouping factor × √((θmax − θa) / (θmax − θref)). A circuit's device is checked Ib ≤ In ≤ Iz and I2 ≤ 1.45 Iz, its breaking capacity against the board's fault current. Lapin's methods and grouping factors are cautious round values of its own, indicative: enter those of your norm.</p>
            </>
          )}
        </div>
      </div>
    </div>
  );
}

export const electricalSettings: ToolDef = { id: 'mep.electricalSettings', label: 'Electrical calculation…', icon: Calculator, run: () => useUi.setState({ dialog: 'mepElectrical' }) };
export const circuitSchedule = schedule('mep.scheduleCircuits', 'Electrical circuits', 'mep-circuits');
