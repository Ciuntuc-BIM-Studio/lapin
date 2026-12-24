/**
 * Remarks → Lists…: the project's remark lists (forum topic 500): the people remarks are assigned to (a name, an e-mail address, a
 * role) and the types, statuses, priorities, labels and stages offered, one per line. Saved with the project in one undo step; written
 * to every BCF file the project exports (its extensions) and read back from one. Save as BCF… writes the lists alone (no remark), to
 * reuse the team in another project; Import BCF… in that project reads them.
 */

import { useState } from 'react';
import { Download, Plus, Trash2, X } from 'lucide-react';
import { notify } from '../../../app/store';
import { backdropClose } from '../../../shell/Dialog';
import { cleanPeople, exportRemarkLists, linesOf, setRemarkLists, type Person, type RemarkLists } from './remarks';

const LISTS = [['types', 'Types'], ['statuses', 'Statuses'], ['priorities', 'Priorities'], ['labels', 'Labels'], ['stages', 'Stages']] as const;

export function RemarkListsDialog({ lists, version, onClose, onSaved }: { lists: RemarkLists; version: '2.1' | '3.0'; onClose: () => void; onSaved: () => void }) {
  const [text, setText] = useState<Record<string, string>>(() => Object.fromEntries(LISTS.map(([k]) => [k, lists[k].join('\n')])));
  const [people, setPeople] = useState<Person[]>(() => lists.people.map((p) => ({ name: p.name, email: p.email ?? '', role: p.role ?? '' })));
  const [busy, setBusy] = useState(false);

  const row = (i: number, patch: Partial<Person>) => setPeople(people.map((p, j) => (j === i ? { ...p, ...patch } : p)));

  const save = async (after?: () => Promise<void>) => {
    setBusy(true);
    try {
      await setRemarkLists({ ...Object.fromEntries(LISTS.map(([k]) => [k, linesOf(text[k])])), people: cleanPeople(people) });
      onSaved();
      if (after) await after();
      else onClose();
    } catch (e) { notify(e instanceof Error ? e.message : String(e)); } finally { setBusy(false); }
  };

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(onClose)}>
      <div className="dialog wide" role="dialog" aria-label="Remark lists" data-remark-lists="" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Remark lists</span><button type="button" className="icon" onClick={onClose} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">The choices this project's remarks offer. They are written to the BCF files it exports and read from those it imports, so other programs offer the same. An empty list of types, statuses or priorities gives Lapin's own back.</p>
          <h4>People</h4>
          <table className="table small" data-remark-people="">
            <thead><tr><th>Name</th><th>E-mail</th><th>Role</th><th /></tr></thead>
            <tbody>
              {people.map((p, i) => (
                <tr key={i}>
                  <td><input value={p.name} onChange={(e) => row(i, { name: e.target.value })} aria-label="Name" /></td>
                  <td><input type="email" value={p.email ?? ''} onChange={(e) => row(i, { email: e.target.value })} aria-label="E-mail" /></td>
                  <td><input value={p.role ?? ''} onChange={(e) => row(i, { role: e.target.value })} aria-label="Role" /></td>
                  <td><button type="button" className="icon" onClick={() => setPeople(people.filter((_, j) => j !== i))} title="Remove" aria-label="Remove"><Trash2 size={12} /></button></td>
                </tr>
              ))}
            </tbody>
          </table>
          <button type="button" className="btn" onClick={() => setPeople([...people, { name: '', email: '', role: '' }])}><Plus size={13} /> Add person</button>
          <div className="row" style={{ alignItems: 'flex-start', flexWrap: 'wrap', gap: 8, marginTop: 8 }}>
            {LISTS.map(([k, label]) => (
              <label key={k} className="column small" style={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
                <span className="muted">{label}</span>
                <textarea value={text[k]} onChange={(e) => setText({ ...text, [k]: e.target.value })} rows={6} cols={16} placeholder="One per line" aria-label={label} data-remark-list={k} />
              </label>
            ))}
          </div>
        </div>
        <footer className="dialog-foot row">
          <button type="button" className="btn" onClick={() => void save(() => exportRemarkLists(version))} disabled={busy} title="Saved, then written alone as a BCF file (no remark): Import BCF… in another project reads the team and the choices"><Download size={13} /> Save as BCF…</button>
          <span className="grow" />
          <button type="button" className="btn" onClick={onClose}>Cancel</button>
          <button type="button" className="btn primary" onClick={() => void save()} disabled={busy}>Save</button>
        </footer>
      </div>
    </div>
  );
}
