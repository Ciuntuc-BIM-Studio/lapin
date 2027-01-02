/**
 * Family Types in the Parts editor window (docs/plan-parts-editor-window.md §4.3, stage P3; Revit's Family Types dialog): the part's
 * sizes as columns, its parameters as rows. A size is added, renamed, duplicated and deleted in its column's head; its cells are the
 * values it sets (empty: the defaults' value, shown faint); a formula's row is read-only, worked out for each size by the engine. The
 * Test column is Flex: the values of the window's placed part, the size it takes chosen above it, each change one undo step of the
 * part document, the part rebuilt at once; Reset puts it back to the defaults. Flex all sizes builds every size on a copy and tells
 * which do not build and why. Every change is one engine command; nothing is worked out here.
 */

import { useEffect, useState } from 'react';
import { Copy, Pencil, Plus, RotateCcw, Table2, Trash2, X } from 'lucide-react';
import { create } from 'zustand';
import { execute, query, useSession } from '../../../engine/session';
import { formatLength, parseLength, unitLabel } from '../../../engine/unitsStore';
import { t as tr } from '../../../i18n';
import { useScope } from '../../../platform/scope';
import { Cell } from '../../../shell/cells';
import { DialogFooter } from '../../../shell/Dialog';
import { editedPartId } from '../editMode';
import { usePartTree } from '../partTreeStore';
import { freeSizeName, renameDecision, sizeValue, type SizeDto } from '../partsEditorModel';
import type { ParamDto, ParamKind } from '../partParamModel';
import { duplicateName, duplicateValues, familyRows, flexReport, type FamilyCell, type FamilyRow, type FlexAnswer } from './familyTypesModel';

export const useFamilyTypes = create<{ open: boolean }>(() => ({ open: false }));

/** The button that opens Family Types (the Parts editor window's bar). */
export function FamilyTypesButton() {
  const open = useFamilyTypes((s) => s.open);
  return (
    <button type="button" className={`btn small${open ? ' on' : ''}`} data-field="part-family-types" aria-pressed={open}
      title="Family Types: the part's sizes side by side, the test values, Flex all sizes" onClick={() => useFamilyTypes.setState({ open: !open })}>
      <Table2 size={12} />Family Types…
    </button>
  );
}

const shown = (v: number | string | null | undefined, kind: ParamKind): string => {
  if (v == null) return '';
  if (typeof v === 'string') return v;
  if (kind === 'length') return formatLength(v);
  if (kind === 'bool') return tr(v ? 'yes' : 'no');
  return String(Math.round(v * 1e6) / 1e6);
};

/** Runs a command; its refusal is what the dialog says, plainly, and the answer is false. */
async function send(command: string, args: Record<string, unknown>, fail: (m: string) => void): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; fail(e ?? tr('The engine refused it.')); return false; }
  return true;
}

function ValueCell({ row, cell, editable, onCommit, testId, label }: { row: FamilyRow; cell: FamilyCell | null; editable: boolean; onCommit: (v: number | string | null) => boolean | void; testId: string; label: string }) {
  if (!cell) return <td />;
  const text = shown(cell.value, row.kind);
  const problem = cell.problem;
  if (!editable) {
    return <td className={`family-cell${cell.set ? '' : ' inherited'}${problem ? ' bad' : ''}`} title={problem ?? (row.formula ? `= ${row.formula}` : undefined)} data-field={testId}><span data-no-i18n>{text || '–'}</span></td>;
  }
  return (
    <td className={`family-cell${cell.set ? '' : ' inherited'}${problem ? ' bad' : ''}`} title={problem}>
      <Cell value={cell.set ? text : ''} placeholder={text || '–'} testId={testId} title={label} style={{ width: 76 }}
        suffix={row.kind === 'length' && cell.set ? unitLabel() : row.unit || undefined}
        onCommit={(typed) => {
          if (row.kind === 'text') return onCommit(typed.trim() ? typed : null);
          const v = sizeValue(typed, row.kind, parseLength);
          if (v === 'bad') return false;
          return onCommit(v);
        }} />
    </td>
  );
}

function SizeHead({ size, sizes, partId, fail }: { size: SizeDto; sizes: SizeDto[]; partId: string; fail: (m: string) => void }) {
  const [renaming, setRenaming] = useState(false);
  const [text, setText] = useState(size.name);
  const finish = (key: 'Enter' | 'Escape' | 'blur') => {
    setRenaming(false);
    if (renameDecision(size.name, text, key) === 'commit') void send('studio.updatePartSize', { partId, name: size.name, newName: text.trim() }, fail);
  };
  return (
    <th data-family-size={size.name}>
      {renaming
        ? <input className="cell" value={text} autoFocus aria-label={tr('Name')} data-field="family-size-rename" style={{ width: 90 }} data-no-i18n
            onFocus={(e) => e.target.select()} onChange={(e) => setText(e.target.value)} onBlur={() => finish('blur')}
            onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') finish('Enter'); else if (e.key === 'Escape') finish('Escape'); }} />
        : <span className="family-size-name" data-no-i18n onDoubleClick={() => { setText(size.name); setRenaming(true); }}>{size.name}</span>}
      <span className="family-size-tools">
        <button type="button" className="icon mini" title="Rename the size" aria-label="Rename the size" data-field="family-size-rename-button" onClick={() => { setText(size.name); setRenaming(true); }}><Pencil size={11} /></button>
        <button type="button" className="icon mini" title="Duplicate the size" aria-label="Duplicate the size" data-field="family-size-duplicate"
          onClick={() => void send('studio.addPartSize', { partId, name: duplicateName(sizes, size.name), values: duplicateValues(sizes, size.name) }, fail)}><Copy size={11} /></button>
        <button type="button" className="icon mini" title="Delete the size" aria-label="Delete the size" data-field="family-size-delete"
          onClick={() => void send('studio.removePartSize', { partId, name: size.name }, fail)}><Trash2 size={11} /></button>
      </span>
    </th>
  );
}

export function FamilyTypesDialog() {
  const open = useFamilyTypes((s) => s.open);
  const scope = useScope((s) => s.scope);
  const id = editedPartId(scope);
  const tree = usePartTree(open ? id : null);
  const version = useSession((s) => s.version);
  const [flex, setFlex] = useState<FlexAnswer | null>(null);
  const [report, setReport] = useState<ReturnType<typeof flexReport> | null>(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  // The values of every size, worked out again by the engine on each change (no body built: Flex all sizes does that).
  useEffect(() => {
    if (!open || !id) return;
    let live = true;
    void query<FlexAnswer>('studio.flexSizes', { partId: id, build: false }).then((r) => { if (live && r) setFlex(r); });
    return () => { live = false; };
  }, [open, id, version]);
  // A change since Flex all sizes ran: its report is no longer what the part is.
  useEffect(() => { setReport(null); }, [version]);
  if (!open || !id) return null;
  const close = () => { useFamilyTypes.setState({ open: false }); setReport(null); setError(''); };
  const sizes: SizeDto[] = tree?.sizes ?? [];
  const params = (tree?.params ?? []) as unknown as ParamDto[];
  const rows = familyRows(params, sizes, flex);
  const fail = (m: string) => setError(m);
  const run = (command: string, args: Record<string, unknown>) => { setError(''); void send(command, args, fail); };
  const test = flex?.test;
  const testSize = test?.name ?? '';
  const flexAll = async () => {
    setBusy(true); setError('');
    const r = await query<FlexAnswer>('studio.flexSizes', { partId: id, build: true });
    setBusy(false);
    if (!r) { setError(useSession.getState().error ?? tr('The engine could not flex the part.')); return; }
    setFlex(r);
    setReport(flexReport(r, tr('Defaults')));
  };
  const statusOf = (name: string | null) => report && flex?.sizes.find((s) => s.name === name);
  const Status = ({ name }: { name: string | null }) => {
    const s = statusOf(name);
    if (!s) return null;
    return <span className={`family-status ${s.ok ? 'ok' : 'bad'}`} data-family-status={s.ok ? 'ok' : 'failed'} title={s.reason ?? (s.problems ?? []).join('\n')}>{s.ok ? 'OK' : tr('Does not build')}</span>;
  };
  return (
    <div className="dialog-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div className="dialog family-types" role="dialog" aria-label="Family Types" data-dialog="family-types">
        <header className="dialog-head">
          <span className="panel-title">Family Types</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          {!tree && <p className="muted small">Reading the part…</p>}
          {tree && (
            <div className="family-table-wrap">
              <table className="part-params family-table" data-testid="family-types-table">
                <thead>
                  <tr>
                    <th>Parameter</th>
                    <th>Formula</th>
                    <th className="family-test-head" title="The values the part is shown with in this window (Flex): a size, and values of its own">
                      <span>Test</span>
                      <select value={testSize} aria-label={tr('Test with the size')} data-field="family-test-size"
                        onChange={(e) => run('studio.setPartSize', { ids: [id], size: e.target.value || null })}>
                        <option value="">{tr('Defaults')}</option>
                        {sizes.map((s) => <option key={s.name} value={s.name} data-no-i18n>{s.name}</option>)}
                      </select>
                    </th>
                    <th>Defaults</th>
                    {sizes.map((s) => <SizeHead key={s.name} size={s} sizes={sizes} partId={id} fail={fail} />)}
                  </tr>
                  {report && (
                    <tr className="family-status-row"><td colSpan={3} /><td><Status name={null} /></td>{sizes.map((s) => <td key={s.name}><Status name={s.name} /></td>)}</tr>
                  )}
                </thead>
                <tbody>
                  {rows.map((r) => (
                    <tr key={r.key} data-family-row={r.key} className={r.mode === 'derived' ? 'derived' : undefined}>
                      <td title={r.mode === 'type' ? tr('A type parameter: one value for every size') : undefined}>
                        <span data-no-i18n>{r.label}</span>{r.mode === 'type' && <span className="badge small">type</span>}
                      </td>
                      <td className="mono small" data-no-i18n>{r.formula ? `= ${r.formula}` : ''}</td>
                      <ValueCell row={r} cell={r.test} editable={r.mode === 'size'} testId="family-test-value" label={`${r.label} (${tr('Test')})`}
                        onCommit={(v) => run('studio.setPartValues', { ids: [id], values: { [r.key]: v } })} />
                      <ValueCell row={r} cell={r.defaults} editable={r.mode !== 'derived'} testId="family-default-value" label={`${r.label} (${tr('Defaults')})`}
                        onCommit={(v) => { if (v == null) return false; run('studio.updatePartParam', { partId: id, key: r.key, changes: { default: v } }); }} />
                      {r.sizes.map((c, i) => (
                        <ValueCell key={sizes[i]!.name} row={r} cell={c} editable={r.mode === 'size'} testId="family-size-value" label={`${r.label} (${sizes[i]!.name})`}
                          onCommit={(v) => run('studio.updatePartSize', { partId: id, name: sizes[i]!.name, values: { [r.key]: v } })} />
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
              {!rows.length && <p className="muted small">The part has no parameters yet: add them in Parameters.</p>}
            </div>
          )}
          {test && !test.ok && <p className="part-param-error" role="alert" data-testid="family-test-reason"><span>The part does not build with the test values:</span> <span data-no-i18n>{test.reason}</span></p>}
          {error && <p className="part-param-error" role="alert" data-testid="family-error" data-no-i18n>{error}</p>}
          {report && (
            <div className="family-report" data-testid="family-flex-report">
              {report.failed.length === 0
                ? <p className="small"><span>Every size builds.</span> <span data-no-i18n>({report.ok})</span></p>
                : <ul className="small">{report.failed.map((f) => <li key={f.name} data-family-failed={f.name}><b data-no-i18n>{f.name}</b>: <span data-no-i18n>{f.reason}</span></li>)}</ul>}
              {report.warned.map((w) => <p key={w.name} className="muted small" data-no-i18n>{w.name}: {w.problems.join(' ')}</p>)}
            </div>
          )}
        </div>
        <DialogFooter className="row">
          <button type="button" className="btn small" data-field="family-size-add" disabled={!tree}
            onClick={() => run('studio.addPartSize', { partId: id, name: freeSizeName(sizes), values: {} })}><Plus size={12} />Add size</button>
          <button type="button" className="btn small" data-field="family-reset" disabled={!test || (!test.name && !test.own)} title="Put the test values back to the part's defaults"
            onClick={() => run('studio.resetPartValues', { ids: [id] })}><RotateCcw size={12} />Reset</button>
          <span className="grow" />
          <button type="button" className="btn small" data-field="family-flex-all" disabled={busy || !tree} title="Build the part with every size, and tell which do not build and why (nothing is changed)"
            onClick={() => void flexAll()}>Flex all sizes</button>
          <button type="button" className="btn small primary" onClick={close}>Close</button>
        </DialogFooter>
      </div>
    </div>
  );
}
