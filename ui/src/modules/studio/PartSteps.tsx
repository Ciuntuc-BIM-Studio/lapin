/**
 * The steps of the browser (docs/plan-parts-editor.md §3 and §4): the part's own steps (`partFeature`, kept in the part: every object
 * of it, new ones and the library file have them), their numbers edited in place as a value or `=formula`, moved, switched off and
 * removed with `studio.updatePartStep` / `movePartStep` / `removePartStep`; and the object's own (`feature`), kept on the old
 * commands and labelled "this object only". The part's body steps are in the browser's bodies.
 */

import { ArrowDown, ArrowUp, Eye, EyeOff, Trash2 } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { showPropsTab } from '../../app/panels';
import { execute, useSession } from '../../engine/session';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import { cellOf, fieldInput, partStepRows, stepSet, type PartStepRow, type StepField } from './partsEditorModel';
import type { PartTree, TreeStep } from './partTreeModel';

async function send(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

/** One number of a step: a value or `=formula`, kept when Enter is pressed or the field is left; Esc puts it back. */
function FieldCell({ field, onSet }: { field: StepField; onSet: (value: number | string) => void }) {
  const shown = cellOf(field.value, field.kind, lengthText);
  return (
    <label className="part-step-field" title={tr('A number, or =formula of the parameters')}>
      <span className="muted small">{field.label}</span>
      <input key={shown} defaultValue={shown} data-field="part-step-value" data-step-key={field.key} aria-label={tr(field.label)} data-no-i18n
        onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); else if (e.key === 'Escape') { (e.target as HTMLInputElement).value = shown; (e.target as HTMLInputElement).blur(); } }}
        onBlur={(e) => {
          if (e.target.value === shown) return;
          const v = fieldInput(e.target.value, field.kind, parseLength);
          if (v == null) { e.target.value = shown; notify('A number, or =formula of the parameters'); return; }
          onSet(v);
        }} />
    </label>
  );
}

function StepItem({ tree, row, step }: { tree: PartTree; row: PartStepRow; step: TreeStep }) {
  const id = tree.id;
  const part = row.partFeature != null;
  const own = row.feature != null;
  const toggle = () => (part
    ? send('studio.updatePartStep', { partId: id, index: row.partFeature, set: { off: row.suppressed ? null : true } })
    : send('studio.updateFeature', { id, index: row.feature, set: { off: row.suppressed ? null : true } }));
  const move = (by: number) => (part
    ? send('studio.movePartStep', { partId: id, index: row.partFeature, to: row.partFeature! + by })
    : send('studio.moveFeature', { id, index: row.feature, to: row.feature! + by }));
  const remove = () => (part ? send('studio.removePartStep', { partId: id, index: row.partFeature }) : send('studio.removeFeature', { id, index: row.feature }));
  return (
    <li className={row.suppressed ? 'off' : ''} data-part-step={row.index} data-step-origin={row.origin}>
      <button type="button" className="link" onClick={() => { useUi.setState({ selection: id, selected: [id] }); showPropsTab('properties'); }}><span data-no-i18n>{row.label}</span></button>
      {own && <span className="badge small" title={tr('A step of this object only: the part and its other objects do not have it')}>this object only</span>}
      {row.when != null && <span className="muted small">off when not <span data-no-i18n>{row.when}</span></span>}
      <span className="grow" />
      {(part || own) && (
        <>
          <button type="button" className="icon mini" title={row.suppressed ? 'Switched off: switch it on' : 'Switch it off (kept, not done)'} aria-label={row.suppressed ? 'Switched off: switch it on' : 'Switch it off (kept, not done)'} onClick={() => void toggle()}>{row.suppressed ? <EyeOff size={11} /> : <Eye size={11} />}</button>
          <button type="button" className="icon mini" title="Earlier" aria-label="Earlier" disabled={!row.canUp} onClick={() => void move(-1)}><ArrowUp size={11} /></button>
          <button type="button" className="icon mini" title="Later" aria-label="Later" disabled={!row.canDown} onClick={() => void move(1)}><ArrowDown size={11} /></button>
          <button type="button" className="icon mini" title="Remove the step" aria-label="Remove the step" onClick={() => void remove()}><Trash2 size={11} /></button>
        </>
      )}
      {part && row.fields.length > 0 && (
        <div className="part-step-fields">
          {row.fields.map((f) => <FieldCell key={`${f.key}${f.index ?? ''}`} field={f}
            onSet={(v) => void send('studio.updatePartStep', { partId: id, index: row.partFeature, set: stepSet(step.data ?? {}, f, v) })} />)}
        </div>
      )}
    </li>
  );
}

/** The steps that are not bodies, in order. */
export function PartSteps({ tree, steps }: { tree: PartTree; steps: TreeStep[] }) {
  const rows = partStepRows(steps);
  return (
    <ol className="part-list" data-testid="part-steps">
      {rows.map((r, i) => <StepItem key={r.index} tree={tree} row={r} step={steps[i]!} />)}
    </ol>
  );
}
