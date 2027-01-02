/**
 * Hosted devices (forum topic 329, docs/plan-mep-hosted-devices.md, decisions 1500–1507): lights, switches, outlets and the
 * ceiling terminals put on a wall's face, a ceiling or a floor with a click, kept there at their mounting height when the host
 * moves, turns, thickens or is split; switch legs from a switch to the lights it switches; their rows in Properties.
 */

import { HostFields } from '../../shell/HostRows';
import { create } from 'zustand';
import { ArrowLeftRight, Cable, Link, Lightbulb, RotateCcw, Unlink } from 'lucide-react';
import type { Grip3D, ToolDef } from '../../platform/module';
import { relatingOf } from '../../engine/model';
import { ScanFace } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { LengthField, NumberField } from '../../shell/cells';
import { LETTER_OFFSET_DEFAULT, LETTER_SIZE_DEFAULT, hasOwnLetterStyle, letterStyleArgs, ownLetterOffset, ownLetterSize } from './legLetter';
import { Shapes, Repeat, LayoutGrid, AlignHorizontalSpaceAround } from 'lucide-react';
import { promptText } from '../../shell/prompts';
import { sameKind } from '../../shell/params';
import { TYPE_CLASS, deviceKinds, useDeviceTypesDialog } from './DeviceTypesDialog';

/** The roles the Device tool places, by what they are on. */
export const DEVICE_ROLES: [string, string][] = [
  ['frame', 'Mounting box'], ['outlet', 'Outlet'], ['switch', 'Switch'], ['light', 'Light fixture'],
  ['diffuser', 'Diffuser'], ['grille', 'Extract grille'], ['sprinkler', 'Sprinkler'],
  ['smokeDetector', 'Smoke detector'], ['heatDetector', 'Heat detector'], ['callPoint', 'Manual call point'], ['sounder', 'Sounder'],
];
export const HOSTS: [string, string][] = [['auto', 'Auto'], ['wall', 'Wall'], ['ceiling', 'Ceiling'], ['floor', 'Floor'], ['none', 'None']];

interface DevicePrefs {
  /** What the Device tool places: `kind:<key>` (the project's type of that kind, made when missing), `type:<id>` or `role:<id>` (untyped). */
  role: string;
  host: string;
  /** The mounting height (m); null: the role's (a wall device), against its ceiling or floor (0). */
  mount: number | null;
  /** A flush box cut into its wall. */
  recess: boolean;
  /** Switch lights: the switch picked first, waiting for its lights. */
  pendingSwitch: string | null;
  /** Two-way switch: the first switch picked. */
  pendingTwoWay: string | null;
}

export const useDevicePrefs = create<DevicePrefs>(() => ({ role: 'kind:socket', host: 'auto', mount: null, recess: false, pendingSwitch: null, pendingTwoWay: null }));

/** The Device tool's bar: what it places, on what, how high, flush or not. */
function DeviceOptions() {
  const { role, host, mount, recess } = useDevicePrefs();
  const nodes = useSession((s) => s.nodes);
  const types = [...nodes.values()].filter((n) => n.type === TYPE_CLASS).sort((a, b) => a.name.localeCompare(b.name));
  const kinds = deviceKinds().filter((k) => k.key !== 'node' && !types.some((t) => (t.props.spec as { kind?: string } | undefined)?.kind === k.key));
  return (
    <span className="row" data-mep-device-options>
      <select value={role} data-testid="mep-device-role" title="What it places: a device type, or a device of a role with no type" onChange={(e) => useDevicePrefs.setState({ role: e.target.value })}>
        {types.length > 0 && <optgroup label="This project">{types.map((t) => <option key={t.id} value={`type:${t.id}`} data-no-i18n>{t.name}</option>)}</optgroup>}
        <optgroup label="Lapin">{kinds.map((k) => <option key={k.key} value={`kind:${k.key}`}>{k.label}</option>)}</optgroup>
        <optgroup label="No type">{DEVICE_ROLES.map(([id, label]) => <option key={id} value={`role:${id}`}>{label}</option>)}</optgroup>
      </select>
      <span className="muted small">Host</span>
      <select value={host} data-testid="mep-device-host" title="Auto: a light, terminal or detector under the ceiling over the click, any other device on the wall face nearest it" onChange={(e) => useDevicePrefs.setState({ host: e.target.value })}>
        {HOSTS.map(([id, label]) => <option key={id} value={id}>{label}</option>)}
      </select>
      <span className="muted small">Height</span>
      <LengthField metres={mount} placeholder="Default" title="To its centre over the finished floor (a wall device), or how far it hangs under its ceiling" onCommit={(v) => useDevicePrefs.setState({ mount: v })} />
      <label className="row small" title="A flush box cut into the wall behind it">
        <input type="checkbox" checked={recess} onChange={(e) => useDevicePrefs.setState({ recess: e.target.checked })} /> Flush box
      </label>
    </span>
  );
}

const whatOf = (role: string): [string, string] => (role.includes(':') ? role.split(':') as [string, string] : ['role', role]);

/** Device: a light, switch, outlet or terminal on the wall face, ceiling or floor at the click. */
export const device: ToolDef = {
  id: 'mep.device', label: 'Device', icon: Lightbulb, shortcut: 'DV',
  gesture: { kind: 'point' },
  options: DeviceOptions,
  complete: async ({ points: [p] }, ctx) => {
    const { role, host, mount, recess } = useDevicePrefs.getState();
    const [by, id] = whatOf(role);
    const args: Record<string, unknown> = { [by === 'type' ? 'typeId' : by === 'kind' ? 'kind' : 'role']: id, storeyId: ctx.storeyId, x: p.x, y: p.y, host };
    if (mount != null) args.mount = mount;
    if (recess) args.recess = true;
    const r = await ctx.execute('mep.placeDevice', args) as { id: string; host: string | null; typeId?: string | null } | null;
    // A kind placed: the next clicks place the project's type of it, made by the first.
    if (by === 'kind' && r?.typeId) useDevicePrefs.setState({ role: `type:${r.typeId}` });
    if (r?.id && !r.host && host === 'auto') notify('Nothing to host it there: it stands free. Click nearer a wall, or under a ceiling.');
  },
};

/**
 * Device on a face (decision 1530): in 3D, a wall's face, a ceiling's or a floor's surface clicked; the device goes there, on
 * that host, its height where the face was clicked (to 5 mm). In plan, the wall or floor picked, at the click.
 */
export const deviceOnFace: ToolDef = {
  id: 'mep.deviceOnFace', label: 'Device on a face', icon: ScanFace,
  gesture: { kind: 'face', types: ['IfcWall', 'IfcSlab', 'LapinCeiling'] },
  options: DeviceOptions,
  complete: async ({ entity, face, points }, ctx) => {
    if (!entity) return;
    const { role, mount, recess } = useDevicePrefs.getState();
    const [by, id] = whatOf(role);
    const at = face?.point ?? [points[0]?.x ?? 0, points[0]?.y ?? 0];
    const args: Record<string, unknown> = { [by === 'type' ? 'typeId' : by === 'kind' ? 'kind' : 'role']: id, host: entity.id, x: at[0], y: at[1] };
    if (entity.type !== 'IfcWall') args.face = (face?.normal?.[2] ?? -1) > 0.5 ? 'top' : 'under';
    if (mount != null) args.mount = mount;
    else if (face && at.length > 2 && entity.type === 'IfcWall') args.z = at[2];
    if (recess) args.recess = true;
    const r = await ctx.execute('mep.placeDevice', args) as { typeId?: string | null } | null;
    if (by === 'kind' && r?.typeId) useDevicePrefs.setState({ role: `type:${r.typeId}` });
  },
};

/** A hosted device's height in 3D (decision 1531): its centre dragged up or down changes its mounting height (a ceiling device's drop). */
export function deviceGrips3d(n: NodeDto): Grip3D[] {
  if (typeof n.props.host !== 'string') return [];
  const s = useSession.getState();
  const storey = relatingOf(s, n.id, 'IfcRelContainedInSpatialStructure');
  const base = Number(storey?.props.elevation ?? 0) + Number(n.props.elevation ?? 0);
  const h = Number(n.props.height ?? 0.08);
  return [{
    key: 'mount', kind: 'height', at: { x: Number(n.props.x ?? 0), y: Number(n.props.y ?? 0), z: base + h / 2 }, dir: { x: 0, y: 0, z: 1 },
    title: 'Mounting height: drag up or down',
    step: (by: number) => ({ command: 'element.transform', args: { ids: [n.id], op: 'move', by: [0, 0], up: by } }),
  }];
}

/** Device types…: the project's light, switch and outlet types. */
export const deviceTypes: ToolDef = {
  id: 'mep.deviceTypes', label: 'Device types…', icon: Shapes,
  run: () => useUi.setState({ dialog: 'mepDeviceTypes' }),
};
export const editDeviceType = (id: string) => { useDeviceTypesDialog.setState({ typeId: id }); useUi.setState({ dialog: 'mepDeviceTypes' }); };

const isSwitch = (n: NodeDto | undefined) => n?.type === 'IfcSwitchingDevice';
const isLight = (n: NodeDto | undefined) => n?.type === 'IfcLightFixture';

/** Switch lights: a switch, then the lights it switches, one click each (Esc ends); its leg's arcs are drawn on the plan. */
export const switchLights: ToolDef = {
  id: 'mep.switchLights', label: 'Switch lights', icon: Cable, shortcut: 'SWL',
  gesture: { kind: 'pick', types: ['IfcSwitchingDevice', 'IfcLightFixture'] },
  complete: async ({ entity }) => {
    if (!entity) return;
    const node = useSession.getState().nodes.get(entity.id);
    if (isSwitch(node)) { useDevicePrefs.setState({ pendingSwitch: entity.id }); notify('Now pick the lights it switches (Esc ends).'); return; }
    const sw = useDevicePrefs.getState().pendingSwitch;
    if (!sw) { notify('Pick the switch first.'); return; }
    if (!isLight(node)) { notify('A switch switches lights only.'); return; }
    await execute('mep.switchLights', { switchId: sw, lightIds: [entity.id] });
  },
};

/** A hosted device in Properties: what it is mounted on (Flip side, Unhost) or Pick host; a switch's leg (Unswitch). */
/** The classes devices are placed as (sockets, switches, lights, air terminals, sprinklers, sensors, alarms). */
export const DEVICE_CLASSES = ['IfcOutlet', 'IfcSwitchingDevice', 'IfcLightFixture', 'IfcAirTerminal', 'IfcFireSuppressionTerminal', 'IfcSensor', 'IfcAlarm'];

/** The role a device type is for: a node type's own, or its device kind's (a socket's, a switch's…). */
export function deviceTypeRole(t: NodeDto): string | null {
  const spec = (t.props.spec ?? {}) as { kind?: unknown; role?: unknown };
  if (spec.kind === 'node') return typeof spec.role === 'string' ? spec.role : null;
  return deviceKinds().find((k) => k.key === spec.kind)?.role ?? null;
}

/** The device types a node may take: those of its role. */
export const typesForDevice = (nodes: Map<string, NodeDto>, node: NodeDto): NodeDto[] =>
  typeof node.props.role === 'string' ? [...nodes.values()].filter((t) => t.type === TYPE_CLASS && deviceTypeRole(t) === node.props.role) : [];

/** Devices given another type of their role (Properties' picker, Match Type): one undo step. */
export const setDeviceType = (ids: string[], typeId: string) => execute('mep.setDeviceType', { ids, typeId });

/** A placed device's type, changed to another of its role (decision 2325's types): its body, ports and symbol follow. */
export function DeviceTypeRow({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const types = typesForDevice(nodes, node);
  if (!types.length) return null;
  const current = relatingOf({ nodes, relations }, node.id, 'IfcRelDefinesByType');
  return (
    <>
      <dt>Type</dt>
      <dd>
        <select className="cell" data-field="mep-device-type" value={current?.id ?? ''} disabled={!node.editable} title="Another type of the same role: the device takes its body, ports and symbol"
          onChange={(e) => { if (e.target.value) void setDeviceType(sameKind(node), e.target.value); }}>
          {!current && <option value="">—</option>}
          {types.map((t) => <option key={t.id} value={t.id} data-no-i18n>{t.name}</option>)}
        </select>
      </dd>
    </>
  );
}

export function DeviceRows({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const hostId = typeof node.props.host === 'string' ? node.props.host : null;
  const host = hostId ? nodes.get(hostId) : undefined;
  const face = String(node.props.hostFace ?? '');
  const lights = Array.isArray(node.props.lights) ? (node.props.lights as string[]) : [];
  const device = DEVICE_ROLES.some(([id]) => id === node.props.role);
  if (!device && !hostId) return null;
  return (
    <>
      <dt>Mounted on</dt>
      <dd>
        <span className="row" data-mep-host>
          {host ? <button type="button" className="link" data-no-i18n onClick={() => useUi.setState({ selected: [host.id], selection: host.id })}>{host.name}</button> : <span className="muted">—</span>}
          {host && <span className="muted small">{face === 'left' || face === 'right' ? 'wall face' : face === 'under' ? 'under' : 'on top'}</span>}
          {host && (face === 'left' || face === 'right') && (
            <button type="button" className="icon" title="Flip side" aria-label="Flip side" disabled={!node.editable} onClick={() => void execute('mep.flipHostFace', { ids: [node.id] })}><ArrowLeftRight size={13} /></button>
          )}
          {host
            ? <button type="button" className="icon" title="Unhost" aria-label="Unhost" disabled={!node.editable} onClick={() => void execute('mep.unhost', { ids: [node.id] })}><Unlink size={13} /></button>
            : <button type="button" className="icon" title="Pick host" aria-label="Pick host" disabled={!node.editable} onClick={() => void execute('mep.setHost', { ids: [node.id], host: 'auto' })}><Link size={13} /></button>}
        </span>
      </dd>
      <HostFields node={node} />
      {isSwitch(node) && lights.length > 0 && (
        <>
          <dt>Switch leg</dt>
          <dd>
            <span className="row" data-mep-switch-leg>
              <span data-no-i18n>{String(node.props.legLetter ?? '')}</span>
              <span className="muted small" data-no-i18n>× {lights.length}</span>
              <button type="button" className="icon" title="Unswitch" aria-label="Unswitch" disabled={!node.editable} onClick={() => void execute('mep.unswitch', { switchId: node.id })}><Unlink size={13} /></button>
            </span>
          </dd>
          <dt>Letter size</dt>
          <dd><NumberField testId="leg-letter-size" value={ownLetterSize(node)} placeholder={String(LETTER_SIZE_DEFAULT)} suffix="mm" blank min={0.5} max={20} readOnly={!node.editable}
            onCommit={(v) => void execute('mep.legLetterStyle', letterStyleArgs(node, { size: v }))} /></dd>
          <dt>Letter offset</dt>
          <dd>
            <span className="row" data-mep-letter-offset>
              <NumberField testId="leg-letter-dx" value={ownLetterOffset(node)?.[0]} placeholder={String(LETTER_OFFSET_DEFAULT[0])} suffix="mm" blank min={-50} max={50} readOnly={!node.editable}
                onCommit={(v) => void execute('mep.legLetterStyle', letterStyleArgs(node, { axis: 0, value: v }))} />
              <NumberField testId="leg-letter-dy" value={ownLetterOffset(node)?.[1]} placeholder={String(LETTER_OFFSET_DEFAULT[1])} suffix="mm" blank min={-50} max={50} readOnly={!node.editable}
                onCommit={(v) => void execute('mep.legLetterStyle', letterStyleArgs(node, { axis: 1, value: v }))} />
              {hasOwnLetterStyle(node) && <button type="button" className="icon" data-action="leg-letter-reset" title="Reset the letter to the default" aria-label="Reset the letter to the default" disabled={!node.editable}
                onClick={() => void execute('mep.legLetterStyle', letterStyleArgs(node, { reset: true }))}><RotateCcw size={13} /></button>}
            </span>
          </dd>
        </>
      )}
    </>
  );
}

/** What the bar's picker names, as placeDevice's arguments. */
const whatArgs = (): Record<string, unknown> => {
  const { role, mount, recess } = useDevicePrefs.getState();
  const [by, id] = whatOf(role);
  const o: Record<string, unknown> = { [by === 'type' ? 'typeId' : by === 'kind' ? 'kind' : 'role']: id };
  if (mount != null) o.mount = mount;
  if (recess) o.recess = true;
  return o;
};

/** Two-way switch (decision 1533): a switch, then a second one switching the same lights; an arc joins them. */
export const twoWay: ToolDef = {
  id: 'mep.twoWay', label: 'Two-way switch', icon: Repeat,
  gesture: { kind: 'pick', types: ['IfcSwitchingDevice'] },
  complete: async ({ entity }) => {
    if (!entity) return;
    const first = useDevicePrefs.getState().pendingTwoWay;
    if (!first || first === entity.id) { useDevicePrefs.setState({ pendingTwoWay: entity.id }); notify('Now pick the second switch.'); return; }
    useDevicePrefs.setState({ pendingTwoWay: null });
    await execute('mep.twoWay', { switchId: first, otherId: entity.id });
  },
};

/** Along a wall (decision 1536): the bar's device, a number of them spread along the wall's face picked (the side clicked). */
export const alongWall: ToolDef = {
  id: 'mep.devicesAlongWall', label: 'Devices along a wall', icon: AlignHorizontalSpaceAround,
  gesture: { kind: 'pick', types: ['IfcWall'] },
  options: DeviceOptions,
  complete: async ({ entity, points: [p] }) => {
    if (!entity) return;
    const answer = await promptText('How many, or a spacing in metres (e.g. 4 or @1.5)', '3');
    if (!answer) return;
    const spacing = answer.trim().startsWith('@') ? Number(answer.trim().slice(1).replace(',', '.')) : null;
    const count = spacing == null ? Math.round(Number(answer)) : null;
    if ((spacing == null || !(spacing > 0)) && !(count != null && count > 0)) { notify('Give a number of devices, or @ and a spacing.'); return; }
    const a = entity.props.start as number[] | undefined, b = entity.props.end as number[] | undefined;
    // The side clicked: left of the wall's axis when the click is.
    const face = a && b && p ? ((b[0] - a[0]) * (p.y - a[1]) - (b[1] - a[1]) * (p.x - a[0]) >= 0 ? 'left' : 'right') : 'left';
    await execute('mep.devicesAlongWall', { ...whatArgs(), wallId: entity.id, face, ...(spacing != null ? { spacing } : { count }) });
  },
};

/** Lights in a room (decision 1536): rows × columns of the bar's light, in the middle of their cells, under the room's ceiling. */
export const lightsInRoom: ToolDef = {
  id: 'mep.lightsInRoom', label: 'Lights in a room', icon: LayoutGrid,
  gesture: { kind: 'point' },
  options: DeviceOptions,
  complete: async ({ points: [p] }, ctx) => {
    const answer = await promptText('Rows × columns (e.g. 2x3)', '2x2');
    const m = answer ? /^\s*(\d+)\s*[x×*]\s*(\d+)\s*$/i.exec(answer) : null;
    if (!m) { if (answer) notify('Give rows × columns, as 2x3.'); return; }
    const what = whatArgs();
    if (what.role && !['light', 'diffuser', 'grille', 'sprinkler', 'smokeDetector', 'heatDetector'].includes(String(what.role))) what.role = 'light';
    await ctx.execute('mep.lightsInRoom', { ...what, storeyId: ctx.storeyId, x: p.x, y: p.y, rows: Number(m[1]), columns: Number(m[2]) });
  },
};
