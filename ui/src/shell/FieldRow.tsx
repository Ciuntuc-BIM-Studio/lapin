/**
 * One field of an element's class (the engine's FieldDescriptor) as a row of Properties: its control by its kind, "varies" when
 * the selection differs, a change sent to every selected element of the kind (element.update, one undo step). Compact (decision
 * 2660), the dialog frame's row with a dot and a reset where the value differs from its type's. Taken out of PropertiesPanel so
 * the panels built from descriptor files (forum topic 571) draw the same row.
 */

import { ColourField } from './ColourField';
import { Cell, LengthCell, SlopeField } from './cells';
import { parseNumber } from './cellKeys';
import { useUi } from '../app/store';
import { FrameRow } from './DialogFrame';
import { execute, useSession } from '../engine/session';
import { storeys, typeOf } from '../engine/model';
import type { FieldDescriptor, NodeDto } from '../engine/protocol';
import { sameKind } from './params';
import { MaterialPicker } from '../modules/core/MaterialPicker';
import { MaterialPick } from '../modules/architecture/MaterialPick';

export function FieldRow({ node, field, compact }: { node: NodeDto; field: FieldDescriptor; compact?: boolean }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const typeNode = useSession((s) => (compact ? typeOf(s, node.id) : undefined));
  useUi((s) => s.selected);
  const v = node.props[field.key];
  // Several selected: a value they share is shown, otherwise "varies"; a change goes to all of them.
  const others = sameKind(node).map((id) => nodes.get(id)?.props[field.key]);
  const varies = others.some((x) => JSON.stringify(x ?? null) !== JSON.stringify(v ?? null));
  const update = (value: unknown) => void execute('element.update', { ids: sameKind(node), attrs: { [field.key]: value } });
  const ph = varies ? 'varies' : undefined;
  let input;
  if (field.kind === 'length') {
    input = <LengthCell metres={varies ? null : (v as number | undefined)} placeholder={ph} onCommit={update} />;
  } else if (field.kind === 'angle' && field.slope) {
    // A roof's pitch (forum topic 646): typed in the project's slope unit, degrees or percent, kept in degrees.
    input = <SlopeField degrees={varies ? null : (v as number | undefined)} placeholder={ph} testId={`slope-${field.key}`} min={field.min ?? undefined} max={field.max ?? undefined} blank onCommit={update} />;
  } else if (field.kind === 'number' || field.kind === 'angle') {
    input = <Cell className="num" value={!varies && typeof v === 'number' ? String(v) : ''} placeholder={ph} suffix={field.kind === 'angle' ? '°' : undefined}
      onCommit={(t) => { if (!t.trim()) { update(null); return; } const n = parseNumber(t); if (n != null) update(n); }} />;
  } else if (field.kind === 'bool') {
    input = <input type="checkbox" checked={v === true} ref={(el) => { if (el) el.indeterminate = varies; }} onChange={(e) => update(e.target.checked)} />;
  } else if (field.kind === 'choice') {
    input = <select className="cell" value={!varies && typeof v === 'string' ? v : ''} onChange={(e) => update(e.target.value)}>{varies && <option value="">varies</option>}{!varies && typeof v !== 'string' && <option value="" disabled>—</option>}{(field.choices ?? []).map((c) => <option key={c} value={c}>{c}</option>)}</select>;
  } else if (field.kind === 'storeyTop') {
    // Where its top goes (a column's top level, decision 4980): the storey above, a storey of the project, or unconnected (its own height).
    const cur = varies ? '' : storeyTopValue(node);
    input = (
      <select className="cell" data-field={field.key} value={cur} onChange={(e) => update(e.target.value === 'unconnected' ? null : e.target.value)}
        title="Where its top goes: the storey above its own, a storey of the project, or unconnected (its own height). Its height follows the storeys when they move">
        {varies && <option value="">varies</option>}
        <option value="above">Storey above</option>
        {storeys({ nodes, relations }).map((st) => <option key={st.id} value={st.id} data-no-i18n>{st.name}</option>)}
        <option value="unconnected">Unconnected height</option>
      </select>
    );
  } else if (field.kind === 'material') {
    // A project material by name (a roof's covering, decision 328): picked from the project's, or a new one made.
    input = <MaterialPicker value={!varies && typeof v === 'string' ? v : ''} placeholder={varies ? 'varies' : 'none'} allowEmpty onChange={(name) => update(name)} />;
  } else if (field.kind === 'materialRef') {
    // A project material by its id (a Studio solid's, forum topic 60); none clears it (a solid then takes its type's).
    input = <MaterialPicker byId value={!varies && typeof v === 'string' ? v : ''} placeholder={varies ? 'varies' : 'none'} allowEmpty onChange={(id) => update(id || null)} />;
  } else if (field.kind === 'color') {
    input = <ColourField value={typeof v === 'string' ? v : '#c9ced6'} onChange={(v) => update(v)} />;
  } else {
    input = <Cell value={!varies && typeof v === 'string' ? v : ''} placeholder={ph} onCommit={(t) => update(t)} />;
  }
  if (compact) {
    // The compact panel's row (decision 2660): the dialog frame's row, with a dot and a reset where the value differs from its type's.
    const tv = typeNode?.props[field.key];
    const differs = !field.readOnly && tv !== undefined && !varies && JSON.stringify(tv) !== JSON.stringify(v ?? null);
    // A material field also gets the frame's Pick and Edit (T2, decision 2741): the panel stays open, so Materials needs no way back.
    const byId = field.kind === 'materialRef';
    const matName = typeof v === 'string' && !varies ? (byId ? nodes.get(v)?.name ?? '' : v) : '';
    const material = !field.readOnly && (field.kind === 'material' || byId);
    const pick = material ? <MaterialPick value={matName} onChange={(name) => update(byId ? (name ? [...nodes.values()].find((n) => n.type === 'IfcMaterial' && n.name === name)?.id ?? null : null) : name)} /> : undefined;
    const edit = material ? { onClick: () => useUi.setState({ materialFocus: { name: matName, tab: 'graphics' }, dialog: 'materials' }), title: 'Open in Materials…', disabled: !matName } : undefined;
    return <FrameRow label={field.label} title={field.key} differs={differs} differsLabel="Differs from its type" resetLabel="Back to the type’s value" onReset={differs ? () => update(tv) : undefined} pickNode={pick} edit={edit}>{field.readOnly ? <span className="num">{String(v ?? '—')}</span> : input}</FrameRow>;
  }
  return <><dt title={field.key}>{field.label}</dt><dd className={field.readOnly ? 'ro' : ''}>{field.readOnly ? <span className="num">{String(v ?? '—')}</span> : input}</dd></>;
}

/** A top level as its select shows it: the one held, else the storey above when a top offset says so (decision 4931), else unconnected. */
export function storeyTopValue(node: NodeDto, key = 'top'): string {
  const v = node.props[key];
  if (typeof v === 'string' && v) return v;
  return typeof node.props.topOffset === 'number' ? 'above' : 'unconnected';
}
