/**
 * Hosted devices (forum topic 329, docs/plan-mep-hosted-devices.md, decisions 1500–1507): lights, switches, outlets and the
 * ceiling terminals put on a wall's face, a ceiling or a floor with a click, kept there at their mounting height when the host
 * moves, turns, thickens or is split; switch legs from a switch to the lights it switches; their rows in Properties.
 */

import { create } from 'zustand';
import { ArrowLeftRight, Cable, Link, Lightbulb, Unlink } from 'lucide-react';
import type { ToolDef } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { LengthField } from '../../shell/cells';

/** The roles the Device tool places, by what they are on. */
export const DEVICE_ROLES: [string, string][] = [
  ['outlet', 'Outlet'], ['switch', 'Switch'], ['light', 'Light fixture'],
  ['diffuser', 'Diffuser'], ['grille', 'Extract grille'], ['sprinkler', 'Sprinkler'],
  ['smokeDetector', 'Smoke detector'], ['heatDetector', 'Heat detector'], ['callPoint', 'Manual call point'], ['sounder', 'Sounder'],
];
export const HOSTS: [string, string][] = [['auto', 'Auto'], ['wall', 'Wall'], ['ceiling', 'Ceiling'], ['floor', 'Floor'], ['none', 'None']];

interface DevicePrefs {
  role: string;
  host: string;
  /** The mounting height (m); null: the role's (a wall device), against its ceiling or floor (0). */
  mount: number | null;
  /** A flush box cut into its wall. */
  recess: boolean;
  /** Switch lights: the switch picked first, waiting for its lights. */
  pendingSwitch: string | null;
}

export const useDevicePrefs = create<DevicePrefs>(() => ({ role: 'outlet', host: 'auto', mount: null, recess: false, pendingSwitch: null }));

/** The Device tool's bar: what it places, on what, how high, flush or not. */
function DeviceOptions() {
  const { role, host, mount, recess } = useDevicePrefs();
  return (
    <span className="row" data-mep-device-options>
      <select value={role} data-testid="mep-device-role" title="What it places" onChange={(e) => useDevicePrefs.setState({ role: e.target.value })}>
        {DEVICE_ROLES.map(([id, label]) => <option key={id} value={id}>{label}</option>)}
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

/** Device: a light, switch, outlet or terminal on the wall face, ceiling or floor at the click. */
export const device: ToolDef = {
  id: 'mep.device', label: 'Device', icon: Lightbulb, shortcut: 'DV',
  gesture: { kind: 'point' },
  options: DeviceOptions,
  complete: async ({ points: [p] }, ctx) => {
    const { role, host, mount, recess } = useDevicePrefs.getState();
    const args: Record<string, unknown> = { role, storeyId: ctx.storeyId, x: p.x, y: p.y, host };
    if (mount != null) args.mount = mount;
    if (recess) args.recess = true;
    const r = await ctx.execute('mep.placeDevice', args) as { id: string; host: string | null } | null;
    if (r?.id && !r.host && host === 'auto') notify('Nothing to host it there: it stands free. Click nearer a wall, or under a ceiling.');
  },
};

const isSwitch = (n: NodeDto | undefined) => n?.type === 'IfcSwitchingDevice';
const isLight = (n: NodeDto | undefined) => n?.type === 'IfcLightFixture';

/** Switch lights: a switch, then the lights it switches, one click each (Esc ends); its leg's arcs are drawn on the plan. */
export const switchLights: ToolDef = {
  id: 'mep.switchLights', label: 'Switch lights', icon: Cable, shortcut: 'SL',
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
            <button type="button" className="icon" title="Flip side" disabled={!node.editable} onClick={() => void execute('mep.flipHostFace', { ids: [node.id] })}><ArrowLeftRight size={13} /></button>
          )}
          {host
            ? <button type="button" className="icon" title="Unhost" disabled={!node.editable} onClick={() => void execute('mep.unhost', { ids: [node.id] })}><Unlink size={13} /></button>
            : <button type="button" className="icon" title="Pick host" disabled={!node.editable} onClick={() => void execute('mep.setHost', { ids: [node.id], host: 'auto' })}><Link size={13} /></button>}
        </span>
      </dd>
      {isSwitch(node) && lights.length > 0 && (
        <>
          <dt>Switch leg</dt>
          <dd>
            <span className="row" data-mep-switch-leg>
              <span data-no-i18n>{String(node.props.legLetter ?? '')}</span>
              <span className="muted small" data-no-i18n>× {lights.length}</span>
              <button type="button" className="icon" title="Unswitch" disabled={!node.editable} onClick={() => void execute('mep.unswitch', { switchId: node.id })}><Unlink size={13} /></button>
            </span>
          </dd>
        </>
      )}
    </>
  );
}
