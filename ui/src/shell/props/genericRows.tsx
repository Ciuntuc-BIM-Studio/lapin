/**
 * The rows any class's layout may name (forum topic 571): where the element stands — its storey, its offset from its level and
 * the elevation that follows, pinned, linked to an axis or a reference plane. The same commands as the Placement group of the
 * panel every other class keeps (element.moveToStorey, element.update, edit.batch, element.lockTo, the pin), each one undo step.
 */

import type { ComponentType } from 'react';
import { execute, useSession } from '../../engine/session';
import { ofClass, relatingOf, storeys, typeOf } from '../../engine/model';
import { elevationOf, offsetFor, raisedBy, type Elevation } from '../../engine/elevation';
import type { NodeDto } from '../../engine/protocol';
import type { PropRowProps } from '../../platform/module';
import { useUi } from '../../app/store';
import { useLiveRise } from '../../viewport/viewFrame';
import { isPinned, setPinned } from '../../modules/core/pinTools';
import { LengthCell } from '../cells';
import { sameKind } from '../params';
import { isOwn, PropRow } from './PropRow';
import { promptText } from '../prompts';
import { useLayers } from '../../viewport/cad/layers';

/** The selected elements a placement change reaches: the selection when the element is in it, else the element. */
const targetsOf = (node: NodeDto): string[] => (useUi.getState().selected.includes(node.id) ? useUi.getState().selected : [node.id]);

/** The keys of the class's fields (what decides which offset it keeps). */
const declaredOf = (type: string): string[] => useSession.getState().info?.nodeTypes.find((t) => t.type === type)?.fields.map((f) => f.key) ?? [];

/**
 * An absolute elevation typed (the top, the base or the bottom above ±0.00): every selected element of the kind moved there,
 * each by its own offset from its own level (topic #29: with several selected, only one moved), one undo step.
 */
export function toElevation(node: NodeDto, absolute: number, declared: readonly string[]) {
  const model = useSession.getState();
  const steps = sameKind(node).flatMap((id) => {
    const n = model.nodes.get(id);
    const level = n ? elevationOf(n, relatingOf(model, id, 'IfcRelContainedInSpatialStructure'), typeOf(model, id), declared) : null;
    return level ? [{ command: 'element.update', args: { ids: [id], attrs: { [level.key]: offsetFor(level, absolute) } } }] : [];
  });
  return steps.length ? execute('edit.batch', { steps }) : Promise.resolve(null);
}

/** Its elevation as Properties shows it: its level's and its offset, following a drag up or down (decision 454). */
export function useElevation(node: NodeDto): Elevation | null {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const rise = useLiveRise((s) => (s.ids.includes(node.id) ? s.dz : 0));
  if (!node.editable) return null;
  const model = { nodes, relations };
  const level = elevationOf(node, relatingOf(model, node.id, 'IfcRelContainedInSpatialStructure'), typeOf(model, node.id), declaredOf(node.type));
  return level ? raisedBy(level, rise) : null;
}

function StoreyRow({ node, name, d }: PropRowProps) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = { nodes, relations };
  const storey = relatingOf(model, node.id, 'IfcRelContainedInSpatialStructure');
  if (!node.editable || !storey || node.type === 'IfcBuildingStorey') return null;
  return (
    <PropRow d={d} name={name} title="Moves the selection there, with the level (Modify › Move to storey keeps it in place)">
      <select className="cell" data-field="storey" value={storey.id} onChange={(e) => void execute('element.moveToStorey', { ids: targetsOf(node), storeyId: e.target.value })}>
        {storeys(model).map((st) => <option key={st.id} value={st.id}>{st.name}</option>)}
      </select>
    </PropRow>
  );
}

function OffsetRow({ node, name, d, letter }: PropRowProps) {
  const elevation = useElevation(node);
  if (!elevation) return null;
  const beam = elevation.key === 'topOffset' && node.type === 'IfcBeam';
  return (
    <PropRow d={d} name={name} letter={letter} label={beam ? 'Top offset (from the level above)' : undefined}
      title={beam ? 'The beam\'s top stands at the top of its level (the level\'s Top level, where the level above starts) plus this offset: 0 puts its top there, a negative offset lowers it. The Top elevation below follows it' : 'The level\'s elevation and this offset from it: the figure below follows it'}
      differs={elevation.offset !== 0} onReset={() => void execute('element.update', { ids: sameKind(node), attrs: { [elevation.key]: 0 } })}>
      <LengthCell metres={elevation.offset} onCommit={(v) => void execute('element.update', { ids: sameKind(node), attrs: { [elevation.key]: v } })} />
    </PropRow>
  );
}

function ElevationRow({ node, name, d, letter }: PropRowProps) {
  const elevation = useElevation(node);
  if (!elevation) return null;
  const label = elevation.of === 'top' ? 'Top elevation' : elevation.of === 'bottom' ? 'Bottom elevation' : 'Base elevation';
  const title = elevation.of === 'top' ? 'The top of the element, above ±0.00: type it to move the element there' : elevation.of === 'bottom' ? 'The bottom of the element, above ±0.00: type it to move the element there' : 'The base of the element, above ±0.00: type it to move the element there';
  return (
    <PropRow d={d} name={name} letter={letter} label={label} title={title}>
      <LengthCell metres={elevation.absolute} onCommit={(v) => { if (v != null) void toElevation(node, v, declaredOf(node.type)); }} />
    </PropRow>
  );
}

function PinnedRow({ node, name, d }: PropRowProps) {
  if (!node.editable) return null;
  const pinned = isPinned(node);
  return (
    <PropRow d={d} name={name} differs={pinned} onReset={() => void setPinned(targetsOf(node), false)}
      title="A pinned element stays where it is: it is not moved, turned, mirrored, sent to another storey nor deleted until it is unpinned. Its other fields still change">
      <input type="checkbox" data-field="pinned" checked={pinned} onChange={(e) => void setPinned(targetsOf(node), e.target.checked)} />
    </PropRow>
  );
}

function LinkedToRow({ node, name, d }: PropRowProps) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  if (!node.editable) return null;
  const model = { nodes, relations };
  const targets = [
    ...ofClass(model, 'IfcGrid').flatMap((g) => ((g.props.axes as { tag: string }[] | undefined) ?? []).map((ax) => ({
      key: `axis:${g.id}:${ax.tag}`, label: `Axis ${ax.tag}`, target: { kind: 'axis', gridId: g.id, tag: ax.tag },
    }))),
    ...ofClass(model, 'LapinView').filter((v) => v.props.kind === 'plane' && v.props.free !== true).map((v) => ({
      key: `plane:${v.id}`, label: `Ref plane · ${v.name}`, target: { kind: 'plane', id: v.id },
    })),
  ];
  const lt = node.props.lockedTo as { kind?: string; gridId?: string; tag?: string; id?: string; face?: string; label?: string } | undefined;
  // Locked to a named face (Align in 3D with Lock, decision 4150): shown as it is, None lets go of it.
  const faceTarget = lt?.kind === 'face' && lt.id && lt.face ? { key: `face:${lt.id}:${lt.face}`, label: `${nodes.get(lt.id)?.name ?? lt.id} · ${lt.label ?? lt.face}`, target: { kind: 'face', id: lt.id, face: lt.face } } : null;
  const all: { key: string; label: string; target: Record<string, unknown> }[] = faceTarget ? [...targets, faceTarget] : targets;
  if (all.length === 0) return null;
  const lockKey = lt?.kind === 'axis' && lt.gridId && lt.tag ? `axis:${lt.gridId}:${lt.tag}` : lt?.kind === 'plane' && lt.id ? `plane:${lt.id}` : faceTarget?.key ?? '';
  return (
    <PropRow d={d} name={name} differs={isOwn(lockKey)} onReset={() => void execute('element.lockTo', { ids: targetsOf(node), target: null })}
      title="Link this locked element to a grid axis or reference plane so it moves or stretches when that axis or plane moves">
      <select className="cell" data-field="locked-to" value={lockKey} onChange={(e) => {
        const hit = all.find((x) => x.key === e.target.value);
        void execute('element.lockTo', { ids: targetsOf(node), target: hit?.target ?? null });
      }}>
        <option value="">None</option>
        {all.map((x) => <option key={x.key} value={x.key}>{x.label}</option>)}
      </select>
    </PropRow>
  );
}


const NEW_LAYER = '\u0000new';

/** Its CAD layer (decision 1400), as the core's Layer section has it: one of the project's, a new one by name, or none. */
function LayerRow({ node, name, d }: PropRowProps) {
  const layers = useLayers();
  const current = typeof node.props.layer === 'string' ? node.props.layer : '';
  const names = layers.map((l) => l.name).filter((n) => n !== '0');
  if (current && !names.includes(current)) names.push(current);
  const pick = async (value: string) => {
    if (value === NEW_LAYER) {
      const n = await promptText('New layer');
      if (n?.trim()) void execute('layers.set', { ids: [node.id], layer: n.trim() });
      return;
    }
    void execute('layers.set', { ids: [node.id], layer: value || null });
  };
  return (
    <PropRow d={d} name={name} differs={isOwn(current)} onReset={() => void pick('')}>
      <select className="cell" value={current} aria-label="Layer" data-testid="element-layer" onChange={(e) => void pick(e.target.value)}>
        <option value="">None</option>
        {names.map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
        <option value={NEW_LAYER}>New layer…</option>
      </select>
    </PropRow>
  );
}

/** The rows the shell draws for any class's layout; a module's own row of the same name stands in their place. */
export const GENERIC_ROWS: Readonly<Record<string, ComponentType<PropRowProps>>> = {
  layer: LayerRow, storey: StoreyRow, baseOffset: OffsetRow, baseElevation: ElevationRow, pinned: PinnedRow, linkedTo: LinkedToRow,
};
