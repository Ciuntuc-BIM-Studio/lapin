/**
 * The part's sizes (docs/plan-parts-editor.md §2 and §3; Revit's family types, Inventor's iPart rows): named sets of instance values.
 * The one the edited object takes is chosen here (`studio.setPartSize`), sizes are added, renamed and deleted, and their values
 * are edited in a small matrix (a row for each instance parameter, a column for each size). Each change is one engine command.
 */

import { useState } from 'react';
import { Pencil, Plus, Table2, Trash2 } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { formatLength, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import { freeSizeName, renameDecision, sizeMatrix, sizeValue, type SizeDto } from './partsEditorModel';
import type { PartTree } from './partTreeModel';

async function send(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

const cellText = (v: number | string | null, kind: string): string => (v == null ? '' : typeof v === 'string' ? `=${v}` : kind === 'length' ? formatLength(v) : String(Math.round(v * 1e6) / 1e6));

/** The size names as the rename field edits them: Esc leaves the name as it was. */
function RenameSize({ size, partId, onDone }: { size: string; partId: string; onDone: () => void }) {
  const [text, setText] = useState(size);
  const finish = (key: 'Enter' | 'Escape' | 'blur') => {
    onDone();
    if (renameDecision(size, text, key) === 'commit') void send('studio.updatePartSize', { partId, name: size, newName: text.trim() });
  };
  return (
    <input className="cell" value={text} autoFocus data-field="part-size-rename" aria-label={tr('Name')} style={{ width: 100 }} data-no-i18n
      onFocus={(e) => e.target.select()} onChange={(e) => setText(e.target.value)} onBlur={() => finish('blur')}
      onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') finish('Enter'); else if (e.key === 'Escape') finish('Escape'); }} />
  );
}

export function PartSizes({ tree }: { tree: PartTree }) {
  const sizes: SizeDto[] = tree.sizes ?? [];
  const [renaming, setRenaming] = useState(false);
  const [matrix, setMatrix] = useState(false);
  const chosen = tree.size && sizes.some((s) => s.name === tree.size) ? tree.size : '';
  const rows = sizeMatrix(tree);
  const add = () => {
    // A size holds only what sets it apart (the rest follows the part): a new one starts as the size chosen, or with nothing.
    const values = sizes.find((z) => z.name === chosen)?.values ?? {};
    const name = freeSizeName(sizes);
    // Made, taken and named: its values are the Value column's from then on.
    void send('studio.addPartSize', { partId: tree.id, name, values }).then((ok) => ok && send('studio.setPartSize', { ids: [tree.id], size: name })).then((ok) => { if (ok) setRenaming(true); });
  };
  return (
    <div className="part-sizes" data-testid="part-sizes">
      <div className="row">
        <span className="muted small">Size</span>
        {renaming && chosen
          ? <RenameSize size={chosen} partId={tree.id} onDone={() => setRenaming(false)} />
          : (
            <select value={chosen} data-field="part-size" aria-label={tr('Size')} onChange={(e) => void send('studio.setPartSize', { ids: [tree.id], size: e.target.value || null })}>
              <option value="">{tr('Defaults')}</option>
              {sizes.map((s) => <option key={s.name} value={s.name} data-no-i18n>{s.name}</option>)}
            </select>
          )}
        <button type="button" className="icon mini" data-field="part-size-add" title="Add a size" aria-label="Add a size" onClick={add}><Plus size={12} /></button>
        <button type="button" className="icon mini" data-field="part-size-rename-button" disabled={!chosen} title="Rename the size" aria-label="Rename the size" onClick={() => setRenaming(true)}><Pencil size={11} /></button>
        <button type="button" className="icon mini" data-field="part-size-delete" disabled={!chosen} title="Delete the size" aria-label="Delete the size" onClick={() => void send('studio.removePartSize', { partId: tree.id, name: chosen })}><Trash2 size={11} /></button>
        <button type="button" className={`icon mini${matrix ? ' on' : ''}`} data-field="part-size-matrix" disabled={!sizes.length} title="The values of every size" aria-label="The values of every size" onClick={() => setMatrix((m) => !m)}><Table2 size={12} /></button>
      </div>
      {matrix && sizes.length > 0 && (
        <table className="part-params part-size-table">
          <thead><tr><th>Name</th>{sizes.map((s) => <th key={s.name} data-no-i18n>{s.name}</th>)}</tr></thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.key} data-size-row={r.key}>
                <td><span data-no-i18n>{r.label}</span></td>
                {sizes.map((s, i) => {
                  const shown = cellText(r.cells[i] ?? null, r.kind);
                  return (
                    <td key={s.name}>
                      <input key={shown} defaultValue={shown} placeholder="–" data-field="part-size-value" aria-label={`${r.label} ${s.name}`} data-no-i18n
                        onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); else if (e.key === 'Escape') { (e.target as HTMLInputElement).value = shown; (e.target as HTMLInputElement).blur(); } }}
                        onBlur={(e) => {
                          if (e.target.value === shown) return;
                          const v = sizeValue(e.target.value, r.kind, parseLength);
                          if (v === 'bad') { e.target.value = shown; notify('That is not a value of this kind.'); return; }
                          void send('studio.updatePartSize', { partId: tree.id, name: s.name, values: { [r.key]: v } });
                        }} />
                    </td>
                  );
                })}
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}
