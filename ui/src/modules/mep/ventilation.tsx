/**
 * Ventilation in the open module (docs/plan-mep.md V1, V2, decisions 3410–3414): what the engine works out on every ask
 * (mep.ventilationOf) shown in Properties for a duct, a terminal, a fan and a room, a room's own people and flows edited there, an air
 * system's duct values and the project's table of what each room use needs (every value the user's own, Lapin's indicative) in
 * Ventilation calculation…, the Ducts and Room air flows schedules.
 */

import { useEffect, useState } from 'react';
import { RotateCcw, Wind, X } from 'lucide-react';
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
import { plumbingText, parsePlumbing } from './plumbing';
import { t, useLang } from '../../i18n';

export interface DuctInfo {
  flow: number; terminals: number; size: number; height: number | null; velocity: number; limit: number; gradient: number; rate: number; length: number;
  friction: number; fittings: number; suggested: number | null; velocityOk: boolean; frictionOk: boolean; ok: boolean;
}
interface TerminalInfo { flow: number; loss: number; needed: number }
export interface AirRoomInfo {
  name: string; number: string | null; department: string | null; use: string; area: number; volume: number; people: number;
  needSupply: number; needExtract: number; supply: number; extract: number; balance: number; supplyOk: boolean; extractOk: boolean; ok: boolean;
}
interface AirGroupInfo { department: string; needSupply: number; needExtract: number; supply: number; extract: number; balanced: boolean }
export type VentilationOf =
  | { kind: 'duct'; service: string; run: DuctInfo | null }
  | { kind: 'terminal'; service: string; terminal: TerminalInfo | null; critical?: boolean; room?: string | null }
  | { kind: 'fan'; service: string; flow: number; pressure: number; fanPressure: number; power: number; fanFlow: number | null; fanOk: boolean | null; critical: string | null }
  | { kind: 'room'; room: AirRoomInfo; group?: AirGroupInfo; own?: Record<string, number> | null };

const mm = (m: number): string => fmt(m * 1000, 0);

/** A duct's size: "160" or "200×100". */
export const ductSize = (size: number, height: number | null): string => (height ? `${mm(size)}×${mm(height)}` : mm(size));

/** A duct in one line: "60 L/s · 125 mm · 4.89 m/s ≤ 5 · R 2.9 Pa/m > 1 · 18 Pa". */
export const ductText = (r: DuctInfo): string =>
  `${fmt(r.flow, 1)} L/s · ${ductSize(r.size, r.height)} mm · ${fmt(r.velocity)} m/s ${r.velocityOk ? '≤' : '>'} ${fmt(r.limit, 1)} · R ${fmt(r.gradient)} Pa/m${r.rate > 0 ? ` ${r.frictionOk ? '≤' : '>'} ${fmt(r.rate, 2)}` : ''} · ${fmt(r.friction + r.fittings, 0)} Pa`;

/** A room's air in one line: "supply 14 / 30 L/s · extract 0 / 0 L/s". */
export const roomAirText = (r: Pick<AirRoomInfo, 'needSupply' | 'supply' | 'needExtract' | 'extract'>): string =>
  `${t('supply')} ${fmt(r.supply, 1)} / ${fmt(r.needSupply, 1)} L/s · ${t('extract')} ${fmt(r.extract, 1)} / ${fmt(r.needExtract, 1)} L/s`;

function useVentilationOf(id: string): VentilationOf | null {
  const version = useSession((s) => s.version);
  const [info, setInfo] = useState<VentilationOf | null>(null);
  useEffect(() => {
    let live = true;
    void query<VentilationOf>('mep.ventilationOf', { id }).then((r) => { if (live) setInfo(r); });
    return () => { live = false; };
  }, [id, version]);
  return info;
}

/** The calculation's rows in the MEP section (a duct, a terminal, a fan). */
export function AirRows({ node }: { node: NodeDto }) {
  useLang((s) => s.lang);
  const info = useVentilationOf(node.id);
  if (!info || info.kind === 'room') return null;
  if (info.kind === 'duct') {
    const r = info.run;
    return (
      <>
        <dt title="The flow of the terminals beyond the duct's entry; the velocity against a branch's or a trunk's limit, the friction against the system's rate, its losses">Air</dt>
        {r ? (
          <dd data-mep-air="duct" className={r.ok ? 'small' : 'small warn'} data-no-i18n>
            {ductText(r)}{r.suggested != null ? ` · ${mm(r.suggested)} mm ${t(r.ok ? 'would do' : 'needed')}` : r.flow > 0 ? ` · ${t('over the list')}` : ''}
          </dd>
        ) : <dd className="muted small">Not reached from a fan</dd>}
      </>
    );
  }
  if (info.kind === 'terminal') {
    const x = info.terminal;
    return x ? (
      <>
        <dt title="Its flow, the loss along the ducts to it and, with its own, the pressure it needs at the fan">Air</dt>
        <dd data-mep-air="terminal" className="small" data-no-i18n>
          {fmt(x.flow, 1)} L/s · {fmt(x.needed, 0)} Pa {info.critical ? '★' : ''}{info.room ? ` · ${info.room}` : ''}
        </dd>
      </>
    ) : null;
  }
  return (
    <>
      <dt title="The flow of its terminals at the critical terminal's pressure with the reserve, and the power it takes">Fan duty</dt>
      <dd data-mep-air="fan" className={info.fanOk === false ? 'small warn' : 'small'} data-no-i18n>
        {fmt(info.flow, 1)} L/s{info.fanFlow != null ? ` ${info.fanOk ? '≤' : '>'} ${fmt(info.fanFlow, 1)}` : ''} · {fmt(info.fanPressure, 0)} Pa · {fmt(info.power, 0)} W
        {info.critical ? ` · ★ ${info.critical}` : ''}
      </dd>
    </>
  );
}

/** Whether the project has an air system: the room section shows then. */
export const hasAir = (): boolean => systemsOf(useSession.getState().nodes).some((s) => ['supplyAir', 'extractAir'].includes(String(s.props.service)));

/** A room's air in Properties: its use, people, what it needs and what its terminals give; its own people and flows. */
export function RoomAirRows({ node }: { node: NodeDto }) {
  useLang((s) => s.lang);
  const info = useVentilationOf(node.id);
  if (!info || info.kind !== 'room') return null;
  const r = info.room;
  const own = info.own ?? {};
  const ro = !node.editable;
  return (
    <>
      <dt title="The row of the project's table the room takes (its function, else its name), its people (its own, else its floor over the area per person)">Room use</dt>
      <dd data-mep-room="use" className="small" data-no-i18n>{r.use === '*' ? t('other') : r.use} · {fmt(r.people, 1)} {t('people')} · {fmt(r.volume, 1)} m³</dd>
      <dt title="The supply and extract the room needs against what its terminals give (diffusers, grilles, exhaust fans in it)">Air</dt>
      <dd data-mep-room="air" className={r.ok ? 'small' : 'small warn'} data-no-i18n>{roomAirText(r)}</dd>
      {info.group && (
        <dd data-mep-room="group" className={info.group.balanced ? 'small wide' : 'small wide warn'} data-no-i18n>
          {info.group.department}: {fmt(info.group.supply, 1)} / {fmt(info.group.extract, 1)} L/s · {t(info.group.balanced ? 'balanced' : 'not balanced')}
        </dd>
      )}
      <dt title="The room's own people and the supply and extract it needs (L/s); empty: by its use">Room's own</dt>
      <dd data-mep-room="own">
        <span className="row small">
          <NumberField value={own.occupants ?? null} placeholder={t('people')} readOnly={ro} min={0} max={10000} title="Occupants" onCommit={(v) => void execute('mep.setRoom', { id: node.id, occupants: v })} />
          <NumberField value={own.supply ?? null} placeholder={t('supply')} suffix="L/s" readOnly={ro} min={0} max={100000} title="The supply it needs" onCommit={(v) => void execute('mep.setRoom', { id: node.id, supply: v })} />
          <NumberField value={own.extract ?? null} placeholder={t('extract')} suffix="L/s" readOnly={ro} min={0} max={100000} title="The extract it needs" onCommit={(v) => void execute('mep.setRoom', { id: node.id, extract: v })} />
        </span>
      </dd>
    </>
  );
}

/** The duct values the dialog lists: key, label, unit. */
export const VENTILATION_SETTINGS: [string, string, string][] = [
  ['branchVelocity', 'Velocity limit, a branch', 'm/s'], ['trunkVelocity', 'Velocity limit, a trunk', 'm/s'], ['frictionRate', 'Friction rate (0: by velocity alone)', 'Pa/m'],
  ['density', 'Density', 'kg/m³'], ['viscosity', 'Kinematic viscosity', 'mm²/s'], ['roughness', 'Duct roughness', 'mm'], ['zetaBend', 'Loss factor ζ, a bend', ''],
  ['zetaTee', 'Loss factor ζ, a tee', ''], ['terminalLoss', 'Pressure a terminal takes', 'Pa'], ['fanReserve', 'Fan reserve', '%'], ['fanEfficiency', 'Fan efficiency', ''],
];

/** The fields of a use's row in the room table: key, label, unit. */
export const ROOM_AIR_FIELDS: [string, string, string][] = [
  ['area', 'm² a person', 'm²'], ['perPerson', 'Supply a person', 'L/s'], ['perArea', 'Supply a m²', 'L/s m²'], ['changes', 'Supply air changes', '1/h'],
  ['extract', 'Extract', 'L/s'], ['extractChanges', 'Extract air changes', '1/h'],
];

interface SettingsInfo { service: string; values: Record<string, unknown>; indicative: string[] }
interface RoomSettingsInfo { values: { balanceTolerance: number; uses: Record<string, Record<string, number>> }; indicative: string[] }

/** The project's table of what each room use needs (shared with the heating calculation's dialog). */
export function RoomTable({ fields, info }: { fields: [string, string, string][]; info: RoomSettingsInfo }) {
  const [added, setAdded] = useState('');
  const save = (use: string, field: string, v: number | null) => void execute('mep.setRoomSettings', { settings: { uses: { [use]: { [field]: v } } } });
  const uses = Object.keys(info.values.uses);
  return (
    <div style={{ overflowX: "auto" }}>
      <table className="grid small" data-mep-room-table>
        <thead><tr><th>Room use</th>{fields.map(([k, label, unit]) => <th key={k} title={unit}>{label}{unit ? <span className="muted"> ({unit})</span> : null}</th>)}<th /></tr></thead>
        <tbody>
          {uses.map((use) => (
            <tr key={use} data-use={use}>
              <td data-no-i18n={use !== '*' ? true : undefined}>{use === '*' ? 'Any other use' : use}</td>
              {fields.map(([k]) => (
                <td key={k}><NumberField value={info.values.uses[use]?.[k] ?? null} placeholder="—" testId={`mep-room-${use}-${k}`} onCommit={(v) => save(use, k, v)} /></td>
              ))}
              <td>
                {info.indicative.includes(use)
                  ? <span className="muted small" title="Lapin's values: indicative, yours to check and change">indicative</span>
                  : <button type="button" className="icon mini" title="Back to Lapin's values (a use of your own: removed)" aria-label="Back to Lapin's values (a use of your own: removed)" onClick={() => void execute('mep.setRoomSettings', { settings: { uses: { [use]: null } } })}><RotateCcw size={11} /></button>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      <span className="row small">
        <input type="text" value={added} placeholder="New use (a room's function)" onChange={(e) => setAdded(e.target.value)} data-testid="mep-room-new-use" />
        <button type="button" className="btn small" disabled={!added.trim()} onClick={() => { void execute('mep.setRoomSettings', { settings: { uses: { [added.trim()]: {} } } }); setAdded(''); }}>Add use</button>
      </span>
    </div>
  );
}

export function useRoomSettings(): RoomSettingsInfo | null {
  const version = useSession((s) => s.version);
  const [info, setInfo] = useState<RoomSettingsInfo | null>(null);
  useEffect(() => {
    let live = true;
    void query<RoomSettingsInfo>('mep.roomSettings', {}).then((r) => { if (live) setInfo(r); });
    return () => { live = false; };
  }, [version]);
  return info;
}

/** Ventilation calculation…: the current air system's duct values and the project's table of what each room use needs. */
export function VentilationDialog() {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const systems = systemsOf(nodes).filter((s) => ['supplyAir', 'extractAir'].includes(String(s.props.service)));
  const current = useMep((s) => s.systemId);
  const systemId = systems.find((s) => s.id === current)?.id ?? systems[0]?.id ?? null;
  const [info, setInfo] = useState<SettingsInfo | null>(null);
  const [sizes, setSizes] = useState('');
  const rooms = useRoomSettings();
  useEffect(() => {
    let live = true;
    if (!systemId) { setInfo(null); return; }
    void query<SettingsInfo>('mep.ventilationSettings', { systemId }).then((r) => { if (!live) return; setInfo(r); if (r) setSizes(plumbingText(r.values.ductSizes)); });
    return () => { live = false; };
  }, [systemId, version]);
  const close = () => useUi.setState({ dialog: null });
  const save = (key: string, value: unknown) => { if (systemId) void execute('mep.setVentilationSettings', { systemId, settings: { [key]: value } }); };
  const reset = (key: string) => (info?.indicative.includes(key)
    ? <span className="muted small" title="Lapin's value: indicative, yours to check and change">indicative</span>
    : <button type="button" className="icon mini" title="Back to Lapin's value" aria-label="Back to Lapin's value" onClick={() => save(key, null)}><RotateCcw size={11} /></button>);
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Ventilation calculation" data-dialog="mep-ventilation" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Ventilation calculation</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <h4>Ducts</h4>
          {!systemId && <p className="muted">The project has no supply or extract air system yet.</p>}
          {systemId && info && (
            <>
              {systems.length > 1 && (
                <select value={systemId} onChange={(e) => setMep({ systemId: e.target.value })}>
                  {systems.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
                </select>
              )}
              <dl className="fields" data-mep-ventilation-settings>
                {VENTILATION_SETTINGS.map(([key, label, unit]) => (
                  <div key={key} style={{ display: 'contents' }}>
                    <dt>{label}</dt>
                    <dd><span className="row"><NumberField value={info.values[key] as number} suffix={unit || undefined} onCommit={(v) => save(key, v)} testId={`mep-ventilation-${key}`} />{reset(key)}</span></dd>
                  </div>
                ))}
                <dt title="The sizes (mm) the suggested duct is chosen from: a round duct's diameter, a rectangular duct's width at its height">Duct sizes</dt>
                <dd>
                  <span className="row">
                    <input type="text" value={sizes} data-no-i18n data-testid="mep-ventilation-ductSizes" onChange={(e) => setSizes(e.target.value)}
                      onBlur={() => { const list = parsePlumbing(sizes, 'list'); if (list) save('ductSizes', list); else notify('Write the sizes as numbers, e.g. 16, 20, 25.'); }} />
                    {reset('ductSizes')}
                  </span>
                </dd>
              </dl>
              <p className="muted small">The flows of the terminals add along the ducts. v = Q / A; R = f ρ v² / 2 Dh (Colebrook–White, Dh = 2wh / (w + h) for a rectangular duct); fittings Σζ ρ v² / 2. A terminal needs the losses to it and its own; the fan the critical terminal's with its reserve, its power Q Δp / η. Lapin's values are indicative, its own: enter your norm's.</p>
            </>
          )}
          <h4>Rooms</h4>
          {rooms && (
            <>
              <dl className="fields">
                <dt title="How far a department's (an apartment's) supply and extract may be apart, of the larger">Balance tolerance</dt>
                <dd>
                  <span className="row">
                    <NumberField value={rooms.values.balanceTolerance} suffix="%" min={0} max={100} testId="mep-room-balanceTolerance"
                      onCommit={(v) => void execute('mep.setRoomSettings', { settings: { balanceTolerance: v } })} />
                    {rooms.indicative.includes('balanceTolerance')
                      ? <span className="muted small" title="Lapin's value: indicative, yours to check and change">indicative</span>
                      : <button type="button" className="icon mini" title="Back to Lapin's value" aria-label="Back to Lapin's value" onClick={() => void execute('mep.setRoomSettings', { settings: { balanceTolerance: null } })}><RotateCcw size={11} /></button>}
                  </span>
                </dd>
              </dl>
              <RoomTable fields={ROOM_AIR_FIELDS} info={rooms} />
              <p className="muted small">A room takes the row of its function, else of its name, else Any other use. It needs the largest of its people × the supply a person, its floor × the supply a m² and its volume × the air changes, and the larger of the extract and the extract air changes; a room's own values win. Lapin's rows are cautious values of its own, indicative, not a standard's table: enter your norm's.</p>
            </>
          )}
        </div>
      </div>
    </div>
  );
}

export const ventilationSettings: ToolDef = { id: 'mep.ventilationSettings', label: 'Ventilation calculation…', icon: Wind, run: () => useUi.setState({ dialog: 'mepVentilation' }) };
export const ductSchedule = schedule('mep.scheduleDucts', 'Ducts', 'mep-ducts');
export const airRoomSchedule = schedule('mep.scheduleAirRooms', 'Room air flows', 'mep-air-rooms');

/** A room's section in Properties: its air. */
export function RoomAirSection({ node }: { node: NodeDto }) {
  return <div className="layers"><dl className="fields"><RoomAirRows node={node} /></dl></div>;
}
