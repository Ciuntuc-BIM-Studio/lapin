/**
 * Frames first (forum topic 451, docs/plan-mep.md E1, decisions 3255–3257): mounting boxes on the walls joined by conduits, the
 * devices in each box its parts (kept in it by the engine), an equipment plan that draws them beside their box, a list per box;
 * their rows in Properties.
 */

import { useEffect, useState } from 'react';
import { LayoutList, PanelsTopLeft, X } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { activeStorey, ensureStorey, execute, query, useSession } from '../../engine/session';
import { relatingOf } from '../../engine/model';
import { front2dView } from '../../viewport/viewTemporary';
import { deviceKinds, TYPE_CLASS } from './DeviceTypesDialog';
import { schedule } from './tools';

export const FRAME_ROLE = 'frame';

/** The roles that go into a box with no type: an electrical device (the engine says the same, Frames.Fits). */
export const FIT_ROLES: [string, string][] = [['outlet', 'Outlet'], ['switch', 'Switch'], ['light', 'Light fixture']];

export interface FitOption { value: string; label: string; group: 'project' | 'lapin' | 'role'; ownName?: boolean }

/**
 * What a box's Add device picker offers, as `type:<id>`, `kind:<key>` or `role:<id>`: the project's device types first (not the
 * boxes'), then Lapin's kinds the project has no type of yet (not boxes, not custom nodes), then the plain roles.
 */
export function fitOptions(kinds: { key: string; role: string; label: string }[], types: { id: string; name: string; kind?: string; role?: string }[]): FitOption[] {
  const fits = (role: string | undefined) => !!role && role !== FRAME_ROLE && role !== 'panel';
  const kindRole = (key?: string) => kinds.find((k) => k.key === key)?.role;
  const own = types.filter((t) => fits(t.role ?? kindRole(t.kind))).map((t): FitOption => ({ value: `type:${t.id}`, label: t.name, group: 'project', ownName: true }));
  const lapin = kinds.filter((k) => k.key !== 'node' && fits(k.role) && !types.some((t) => t.kind === k.key)).map((k): FitOption => ({ value: `kind:${k.key}`, label: k.label, group: 'lapin' }));
  return [...own, ...lapin, ...FIT_ROLES.map(([id, label]): FitOption => ({ value: `role:${id}`, label, group: 'role' }))];
}

/** A picker's value as mep.fitDevice's argument. */
export function fitArgs(value: string): Record<string, string> {
  const [by, id] = value.split(':');
  return { [by === 'type' ? 'typeId' : by === 'kind' ? 'kind' : 'role']: id };
}

/** The next equipment setting of a plan: frames ⇄ equipment. */
export const nextEquipmentMode = (now: unknown): 'frames' | 'equipment' => (now === 'equipment' ? 'frames' : 'equipment');

interface FrameInfo { modules: number; used: number; devices: { id: string; name: string; role: string; type?: string | null; modules: number; load: number }[] }

/** A box's rows in Properties (its modules, the devices in it, Add device), or a device's box. */
export function FrameRows({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const isFrame = node.props.role === FRAME_ROLE;
  const box = isFrame ? null : relatingOf(useSession.getState(), node.id, 'IfcRelAggregates');
  const [info, setInfo] = useState<FrameInfo | null>(null);
  useEffect(() => {
    let live = true;
    if (!isFrame) { setInfo(null); return; }
    void query<FrameInfo>('mep.frame', { id: node.id }).then((r) => { if (live) setInfo(r); });
    return () => { live = false; };
  }, [isFrame, node.id, version]);
  if (box && box.props.role === FRAME_ROLE) {
    return (
      <>
        <dt>In box</dt>
        <dd>
          <span className="row" data-mep-in-box>
            <button type="button" className="link" data-no-i18n onClick={() => useUi.setState({ selected: [box.id], selection: box.id })}>{box.name}</button>
            <button type="button" className="icon" title="Take out of the box" aria-label="Take out of the box" disabled={!node.editable} onClick={() => void execute('mep.takeOutDevice', { ids: [node.id] })}><X size={13} /></button>
          </span>
        </dd>
      </>
    );
  }
  if (!isFrame) return null;
  const types = [...nodes.values()].filter((n) => n.type === TYPE_CLASS).map((t) => {
    const spec = (t.props.spec ?? {}) as { kind?: string; role?: string };
    return { id: t.id, name: t.name, kind: spec.kind, role: spec.role };
  });
  const options = fitOptions(deviceKinds(), types);
  const over = info ? info.used > info.modules : false;
  return (
    <>
      <dt>Modules</dt>
      <dd data-mep-frame-modules className={over ? 'warn' : ''}>{info ? <span data-no-i18n>{info.used} / {info.modules}</span> : '—'}{over && <span className="muted small"> · over</span>}</dd>
      <dt>Equipment</dt>
      <dd>
        <ul className="plain" data-mep-frame-devices>
          {(info?.devices ?? []).map((d) => (
            <li key={d.id}>
              <button type="button" className="link" data-no-i18n onClick={() => useUi.setState({ selected: [d.id], selection: d.id })}>{d.name}</button>
              <span className="muted small" data-no-i18n> · {d.modules} M{d.load > 0 ? ` · ${d.load} W` : ''}</span>
              <button type="button" className="icon mini" title="Take out of the box" aria-label="Take out of the box" disabled={!node.editable} onClick={() => void execute('mep.takeOutDevice', { ids: [d.id] })}><X size={11} /></button>
            </li>
          ))}
        </ul>
        <select value="" data-testid="mep-fit-device" disabled={!node.editable} title="A device into this box: a type of the project, one of Lapin's, or a device of a role with no type"
          onChange={(e) => { if (e.target.value) void execute('mep.fitDevice', { frameId: node.id, ...fitArgs(e.target.value) }); }}>
          <option value="">Add device…</option>
          {(['project', 'lapin', 'role'] as const).map((g) => {
            const list = options.filter((o) => o.group === g);
            if (list.length === 0) return null;
            return <optgroup key={g} label={g === 'project' ? 'This project' : g === 'lapin' ? 'Lapin' : 'No type'}>{list.map((o) => <option key={o.value} value={o.value} data-no-i18n={o.ownName || undefined}>{o.label}</option>)}</optgroup>;
          })}
        </select>
      </dd>
    </>
  );
}

/** Equipment plan: a plan of the storey that draws each box's devices beside it (the frames' plan stays as it is). */
export const equipmentPlan: ToolDef = {
  id: 'mep.equipmentPlan', label: 'Equipment plan', icon: PanelsTopLeft,
  run: () => void ensureStorey().then(async (storeyId) => {
    if (!storeyId) return;
    const storey = activeStorey();
    const r = await execute('view.create', { kind: 'plan', storeyId, discipline: 'MEP', name: `${storey?.name ?? 'Plan'} – Equipment` }) as { id: string } | null;
    if (!r?.id) return;
    await execute('mep.setEquipmentView', { viewId: r.id, mode: 'equipment' });
    useUi.setState({ view: 'plan', storeyId, planViewId: r.id });
  }),
};

/** Frames or equipment: the plan in front between drawing the boxes alone and drawing the devices in them (one click each). */
export const equipmentToggle: ToolDef = {
  id: 'mep.equipmentToggle', label: 'Frames or equipment', icon: LayoutList,
  run: () => {
    const viewId = front2dView();
    if (!viewId || useUi.getState().view !== 'plan') { notify('Open a plan first.'); return; }
    const next = nextEquipmentMode(useSession.getState().nodes.get(viewId)?.props.mepEquipment);
    void execute('mep.setEquipmentView', { viewId, mode: next }).then(() => notify(next === 'equipment' ? 'This plan draws the equipment in the boxes.' : 'This plan draws the boxes and conduits only.'));
  },
};

/**
 * What the Mounting box button sets the Device tool to (forum topic 451, decision 3268), as `type:<id>`, `kind:<key>` or
 * `role:<id>`: what it places now when that is already a box; else the project's first box type, Lapin's 3-module flush box
 * (the first box kind when that is gone), or a box with no type.
 */
export function boxChoice(current: string, kinds: { key: string; role: string }[], types: { id: string; kind?: string; role?: string }[]): string {
  const isBoxKind = (key?: string) => kinds.some((k) => k.key === key && k.role === FRAME_ROLE);
  const isBoxType = (t: { kind?: string; role?: string }) => t.role === FRAME_ROLE || isBoxKind(t.kind);
  const [by, id] = current.split(':');
  if ((by === 'role' && id === FRAME_ROLE) || (by === 'kind' && isBoxKind(id)) || (by === 'type' && types.some((t) => t.id === id && isBoxType(t)))) return current;
  const own = types.find(isBoxType);
  if (own) return `type:${own.id}`;
  const kind = kinds.find((k) => k.key === 'box3' && k.role === FRAME_ROLE) ?? kinds.find((k) => k.role === FRAME_ROLE);
  return kind ? `kind:${kind.key}` : `role:${FRAME_ROLE}`;
}

export const frameSchedule = schedule('mep.scheduleFrames', 'Frames and their equipment', 'mep-frames');
