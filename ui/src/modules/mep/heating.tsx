/**
 * Heating in the open module (docs/plan-mep.md H1, H2, decisions 3415–3419): what the engine works out on every ask (mep.heatingOf)
 * shown in Properties for a heating pipe, an emitter, the source and a room (its heat loss), a room's own design temperature and air
 * changes edited there, a heating system's values, the project's heat values and each room use's temperature (every value the user's
 * own, Lapin's indicative) in Heating calculation…, the Room heat loss, Heating pipes and Emitters and valves schedules.
 */

import { useEffect, useState } from 'react';
import { RotateCcw, Thermometer, X } from 'lucide-react';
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
import { RoomAirRows, RoomTable, hasAir, useRoomSettings } from './ventilation';
import { t, useLang } from '../../i18n';

export interface HeatRunInfo {
  heat: number; emitters: number; flow: number; size: number; velocity: number; gradient: number; rate: number; limit: number; length: number;
  friction: number; fittings: number; suggested: number | null; velocityOk: boolean; frictionOk: boolean; ok: boolean;
}
interface EmitterInfo { rated: number; output: number; heat: number; flow: number; loss: number; needed: number; valve: number; kv: number }
export interface RoomHeatInfo {
  use: string; temperature: number | null; outdoor: number; heated: boolean; transmission: number; ventilation: number; load: number; missingArea: number; output: number;
  ok: boolean | null; emitters: string[];
}
export type HeatingOf =
  | { kind: 'pipe'; run: HeatRunInfo | null }
  | { kind: 'emitter'; emitter: EmitterInfo | null; critical?: boolean; room?: string | null }
  | { kind: 'source'; heat: number; flow: number; pumpHead: number; sourceDuty: number | null; sourceOk: boolean | null; critical: string | null }
  | { kind: 'room'; room: RoomHeatInfo; own?: Record<string, number> | null };

const mm = (m: number): string => fmt(m * 1000, 0);

/** A heating pipe in one line: "1925 W · 0.031 L/s · 20 mm · 0.1 m/s ≤ 0.7 · R 9.6 Pa/m ≤ 200 · 0.2 kPa". */
export const pipeText = (r: HeatRunInfo): string =>
  `${fmt(r.heat, 0)} W · ${fmt(r.flow, 3)} L/s · ${mm(r.size)} mm · ${fmt(r.velocity)} m/s ${r.velocityOk ? '≤' : '>'} ${fmt(r.limit, 1)} · R ${fmt(r.gradient, 1)} Pa/m${r.rate > 0 ? ` ${r.frictionOk ? '≤' : '>'} ${fmt(r.rate, 0)}` : ''} · ${fmt(r.friction + r.fittings, 2)} kPa`;

/** A room's heat loss in one line: "θi 20 °C · 812 + 290 = 1102 W · emitters 962 W". */
export const roomHeatText = (r: Pick<RoomHeatInfo, 'temperature' | 'transmission' | 'ventilation' | 'load' | 'output'>): string =>
  `θi ${fmt(r.temperature ?? 0, 1)} °C · ${fmt(r.transmission, 0)} + ${fmt(r.ventilation, 0)} = ${fmt(r.load, 0)} W · ${t('emitters')} ${fmt(r.output, 0)} W`;

/** An emitter's valve in one line: "962 W · 0.016 L/s · 10.2 kPa · Kv 0.18". */
export const emitterText = (e: EmitterInfo): string => `${fmt(e.output, 0)} W · ${fmt(e.flow, 3)} L/s · ${fmt(e.needed, 1)} kPa · ${t('valve')} ${fmt(e.valve, 1)} kPa · Kv ${fmt(e.kv, 2)}`;

function useHeatingOf(id: string): HeatingOf | null {
  const version = useSession((s) => s.version);
  const [info, setInfo] = useState<HeatingOf | null>(null);
  useEffect(() => {
    let live = true;
    void query<HeatingOf>('mep.heatingOf', { id }).then((r) => { if (live) setInfo(r); });
    return () => { live = false; };
  }, [id, version]);
  return info;
}

/** The calculation's rows in the MEP section (a heating pipe, an emitter, the source). */
export function HeatRows({ node }: { node: NodeDto }) {
  useLang((s) => s.lang);
  const info = useHeatingOf(node.id);
  if (!info || info.kind === 'room') return null;
  if (info.kind === 'pipe') {
    const r = info.run;
    return (
      <>
        <dt title="The heat of the emitters beyond the pipe's entry and the water's flow at the system's ΔT; the velocity and friction against their limits, its losses (flow and return)">Heat</dt>
        {r ? (
          <dd data-mep-heat="pipe" className={r.ok ? 'small' : 'small warn'} data-no-i18n>
            {pipeText(r)}{r.suggested != null ? ` · ${mm(r.suggested)} mm ${t(r.ok ? 'would do' : 'needed')}` : r.flow > 0 ? ` · ${t('over the list')}` : ''}
          </dd>
        ) : <dd className="muted small">Not reached from a source</dd>}
      </>
    );
  }
  if (info.kind === 'emitter') {
    const e = info.emitter;
    return e ? (
      <>
        <dt title="Its output at the design temperatures in its room, its flow, the pressure it needs at the source, what its valve takes and the valve's Kv">Emitter</dt>
        <dd data-mep-heat="emitter" className="small" data-no-i18n>{emitterText(e)} {info.critical ? '★' : ''}{info.room ? ` · ${info.room}` : ''}</dd>
      </>
    ) : null;
  }
  return (
    <>
      <dt title="The heat of its emitters against its own duty, the water's flow, the pump's head on the critical circuit with the reserve">Heating duty</dt>
      <dd data-mep-heat="source" className={info.sourceOk === false ? 'small warn' : 'small'} data-no-i18n>
        {fmt(info.heat, 0)} W{info.sourceDuty != null ? ` ${info.sourceOk ? '≤' : '>'} ${fmt(info.sourceDuty, 0)}` : ''} · {fmt(info.flow, 3)} L/s · {t('pump')} {fmt(info.pumpHead, 1)} kPa
        {info.critical ? ` · ★ ${info.critical}` : ''}
      </dd>
    </>
  );
}

/** Whether the project has a heating system: the room section shows then. */
export const hasHeating = (): boolean => systemsOf(useSession.getState().nodes).some((s) => s.props.service === 'heating');

/** A room's heat loss in Properties: its temperature, transmission and ventilation losses against its emitters; its own temperature and air changes. */
export function RoomHeatRows({ node }: { node: NodeDto }) {
  useLang((s) => s.lang);
  const info = useHeatingOf(node.id);
  if (!info || info.kind !== 'room') return null;
  const r = info.room;
  const own = info.own ?? {};
  const ro = !node.editable;
  return (
    <>
      <dt title="Transmission through its envelope (U A Δθ) and the outdoor air (0.34 n V Δθ) at its design temperature, against its emitters' output">Heat loss</dt>
      {r.heated
        ? <dd data-mep-room="heat" className={r.ok === false || r.missingArea > 0 ? 'small warn' : 'small'} data-no-i18n>
          {roomHeatText(r)}{r.missingArea > 0 ? ` · ${fmt(r.missingArea, 1)} m² ${t('without U')}` : ''}
        </dd>
        : <dd className="muted small">Not heated</dd>}
      <dt title="The room's own design temperature (°C) and air changes of outdoor air (1/h); empty: its use's and the project's">Room's own heat</dt>
      <dd data-mep-room="heatOwn">
        <span className="row small">
          <NumberField value={own.temperature ?? null} placeholder="θi" suffix="°C" readOnly={ro} min={-30} max={40} title="Design temperature" onCommit={(v) => void execute('mep.setRoom', { id: node.id, temperature: v })} />
          <NumberField value={own.airChanges ?? null} placeholder="n" suffix="1/h" readOnly={ro} min={0} max={20} title="Air changes" onCommit={(v) => void execute('mep.setRoom', { id: node.id, airChanges: v })} />
        </span>
      </dd>
    </>
  );
}

/** A room's section in Properties: its air and its heat, as the project has air or heating systems. */
export function RoomHvacSection({ node }: { node: NodeDto }) {
  return (
    <div className="layers">
      <dl className="fields">
        {hasAir() && <RoomAirRows node={node} />}
        {hasHeating() && <RoomHeatRows node={node} />}
      </dl>
    </div>
  );
}

/** The heating system's values the dialog lists: key, label, unit. */
export const HEATING_SETTINGS: [string, string, string][] = [
  ['flowTemperature', 'Flow temperature', '°C'], ['returnTemperature', 'Return temperature', '°C'], ['ratingFlow', 'Emitters rated at: flow', '°C'],
  ['ratingReturn', 'Emitters rated at: return', '°C'], ['ratingRoom', 'Emitters rated at: room', '°C'], ['exponent', 'Emitter exponent n', ''],
  ['maxVelocity', 'Velocity limit', 'm/s'], ['frictionRate', 'Friction rate (0: by velocity alone)', 'Pa/m'], ['density', 'Density', 'kg/m³'],
  ['viscosity', 'Kinematic viscosity', 'mm²/s'], ['specificHeat', 'Specific heat', 'kJ/kg K'], ['roughness', 'Pipe roughness', 'mm'],
  ['zetaBend', 'Loss factor ζ, a bend', ''], ['zetaTee', 'Loss factor ζ, a tee', ''], ['terminalLoss', 'Pressure an emitter and its valve take', 'kPa'], ['pumpReserve', 'Pump reserve', '%'],
];

/** The project's heat values: key, label, unit. */
export const HEAT_PROJECT: [string, string, string][] = [
  ['outdoorTemperature', 'Outdoor design temperature', '°C'], ['groundFactor', 'Ground factor', ''], ['bridgeAllowance', 'Thermal bridges ΔU', 'W/m²K'],
  ['airChanges', 'Outdoor air changes', '1/h'], ['heatRecovery', 'Heat recovery of the supply air', ''],
];

export const ROOM_HEAT_FIELDS: [string, string, string][] = [['temperature', 'Design temperature (empty: outdoors)', '°C']];

interface SettingsInfo { values: Record<string, unknown>; indicative: string[] }

/** Heating calculation…: the current heating system's values, the project's heat values and each use's design temperature. */
export function HeatingDialog() {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const systems = systemsOf(nodes).filter((s) => s.props.service === 'heating');
  const current = useMep((s) => s.systemId);
  const systemId = systems.find((s) => s.id === current)?.id ?? systems[0]?.id ?? null;
  const [info, setInfo] = useState<SettingsInfo | null>(null);
  const [sizes, setSizes] = useState('');
  const rooms = useRoomSettings();
  useEffect(() => {
    let live = true;
    if (!systemId) { setInfo(null); return; }
    void query<SettingsInfo>('mep.heatingSettings', { systemId }).then((r) => { if (!live) return; setInfo(r); if (r) setSizes(plumbingText(r.values.pipeSizes)); });
    return () => { live = false; };
  }, [systemId, version]);
  const close = () => useUi.setState({ dialog: null });
  const save = (key: string, value: unknown) => { if (systemId) void execute('mep.setHeatingSettings', { systemId, settings: { [key]: value } }); };
  const mark = (indicative: boolean, back: () => void) => (indicative
    ? <span className="muted small" title="Lapin's value: indicative, yours to check and change">indicative</span>
    : <button type="button" className="icon mini" title="Back to Lapin's value" aria-label="Back to Lapin's value" onClick={back}><RotateCcw size={11} /></button>);
  const saveRoom = (key: string, value: unknown) => void execute('mep.setRoomSettings', { settings: { [key]: value } });
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Heating calculation" data-dialog="mep-heating" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Heating calculation</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <h4>Pipes and emitters</h4>
          {!systemId && <p className="muted">The project has no heating system yet.</p>}
          {systemId && info && (
            <>
              {systems.length > 1 && (
                <select value={systemId} onChange={(e) => setMep({ systemId: e.target.value })}>
                  {systems.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
                </select>
              )}
              <dl className="fields" data-mep-heating-settings>
                {HEATING_SETTINGS.map(([key, label, unit]) => (
                  <div key={key} style={{ display: 'contents' }}>
                    <dt>{label}</dt>
                    <dd><span className="row"><NumberField value={info.values[key] as number} suffix={unit || undefined} onCommit={(v) => save(key, v)} testId={`mep-heating-${key}`} />{mark(info.indicative.includes(key), () => save(key, null))}</span></dd>
                  </div>
                ))}
                <dt title="The bores (mm) the suggested size is chosen from">Pipe sizes</dt>
                <dd>
                  <span className="row">
                    <input type="text" value={sizes} data-no-i18n data-testid="mep-heating-pipeSizes" onChange={(e) => setSizes(e.target.value)}
                      onBlur={() => { const list = parsePlumbing(sizes, 'list'); if (list) save('pipeSizes', list); else notify('Write the sizes as numbers, e.g. 16, 20, 25.'); }} />
                    {mark(info.indicative.includes('pipeSizes'), () => save('pipeSizes', null))}
                  </span>
                </dd>
              </dl>
              <p className="muted small">An emitter gives Φn (ΔTlm / ΔTlm,n)^n at the design temperatures; its flow carries its share of its room's load at the system's ΔT. R = f ρ v² / 2d (Colebrook–White), flow and return both; fittings Σζ ρ v² / 2. The pump takes the critical emitter's circuit with its reserve; every other valve throttles what is left, its Kv = Q / √Δp. Lapin's values are indicative, its own: enter your norm's.</p>
            </>
          )}
          <h4>Rooms</h4>
          {rooms && (
            <>
              <dl className="fields" data-mep-heat-project>
                {HEAT_PROJECT.map(([key, label, unit]) => (
                  <div key={key} style={{ display: 'contents' }}>
                    <dt>{label}</dt>
                    <dd><span className="row"><NumberField value={(rooms.values as unknown as Record<string, number>)[key]} suffix={unit || undefined} testId={`mep-room-${key}`} onCommit={(v) => saveRoom(key, v)} />{mark(rooms.indicative.includes(key), () => saveRoom(key, null))}</span></dd>
                  </div>
                ))}
              </dl>
              <RoomTable fields={ROOM_HEAT_FIELDS} info={rooms} />
              <p className="muted small">A room loses U A (θi − θ across) through each part of its envelope (the energy model's: walls, floors, roofs, windows and doors; the ground at its factor, + ΔU where it faces outdoors or the ground; nothing to a warmer room) and 0.34 (n V + its mechanical supply less the heat recovered) (θi − θe) to its air. A room with no temperature is not heated and is at the outdoor temperature. Lapin's values are cautious values of its own, indicative: enter your norm's.</p>
            </>
          )}
        </div>
      </div>
    </div>
  );
}

export const heatingSettings: ToolDef = { id: 'mep.heatingSettings', label: 'Heating calculation…', icon: Thermometer, run: () => useUi.setState({ dialog: 'mepHeating' }) };
export const heatLossSchedule = schedule('mep.scheduleHeatLoss', 'Room heat loss', 'mep-heat-loss');
export const heatingSchedule = schedule('mep.scheduleHeating', 'Heating pipes', 'mep-heating');
export const emitterSchedule = schedule('mep.scheduleEmitters', 'Emitters and valves', 'mep-emitters');
