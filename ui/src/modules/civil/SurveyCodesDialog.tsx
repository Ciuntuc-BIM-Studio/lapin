/**
 * Survey codes (issue #293, step 2): what a point surveyed under each code is, in this project: into the terrain's surface, drawn
 * beside it, or left out. Asked when a GNSS job is imported and kept here; saved as a preset file for the office's other projects.
 */

import { useEffect, useState } from 'react';
import { Trash2, X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { saveFile } from '../../engine/files';
import { execute, query, useSession } from '../../engine/session';
import { pickText } from './survey';
import { CODE_USES, codeLabel, type CodeUse, type SurveyCode } from './surveyCodes';

export function SurveyCodesDialog() {
  const version = useSession((s) => s.version);
  const [table, setTable] = useState<{ codes: SurveyCode[]; preset: string } | null>(null);
  const [code, setCode] = useState('');
  useEffect(() => {
    let live = true;
    void query<{ codes: SurveyCode[]; preset: string }>('civil.surveyCodes').then((r) => { if (live) setTable(r ?? null); });
    return () => { live = false; };
  }, [version]);
  const codes = table?.codes ?? [];
  const close = () => useUi.setState({ dialog: null });
  const set = (next: SurveyCode[]) => void execute('civil.setSurveyCodes', { codes: next.length > 0 ? next : null });
  const add = () => {
    const typed = code.trim();
    if (!typed) return;
    if (codes.some((c) => c.code.toUpperCase() === typed.toUpperCase())) { notify('This survey code is there already.'); return; }
    setCode('');
    set([...codes, { code: typed, use: 'ground' }]);
  };
  const open = () => void pickText('.json').then((f) => { if (f) void execute('civil.setSurveyCodes', { preset: f.text, merge: true }); });
  const save = () => { if (table) void saveFile(new TextEncoder().encode(table.preset), 'survey-codes.json', 'application/json'); };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" style={{ width: 460, maxWidth: '95vw' }} role="dialog" aria-label="Survey codes" data-testid="survey-codes" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Survey codes</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">What a point surveyed under each code is, in this project. Capitals do not matter. A code that ends in * is every code that begins so.</p>
          {codes.length === 0
            ? <p data-testid="survey-codes-none">No survey codes yet: add one, open a preset, or keep them when you import a job.</p>
            : (
              <table>
                <thead><tr><th>Survey code</th><th>Its points</th><th /></tr></thead>
                <tbody>
                  {codes.map((c, i) => (
                    <tr key={c.code} data-code={c.code}>
                      <td>{codeLabel(c.code)}</td>
                      <td>
                        <select value={c.use} data-field="survey-code-use" onChange={(e) => set(codes.map((x, k) => (k === i ? { ...x, use: e.target.value as CodeUse } : x)))}>
                          {CODE_USES.map((u) => <option key={u.value} value={u.value}>{u.label}</option>)}
                        </select>
                      </td>
                      <td><button type="button" className="icon" title="Remove" aria-label="Remove" data-field="survey-code-remove" onClick={() => set(codes.filter((_, k) => k !== i))}><Trash2 size={14} /></button></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          <div style={{ display: 'flex', gap: 6, marginTop: 8 }}>
            <input value={code} placeholder="New survey code" aria-label="New survey code" data-field="survey-code-new" onChange={(e) => setCode(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); add(); } }} />
            <button type="button" className="btn" disabled={!code.trim()} onClick={add}>Add</button>
          </div>
        </div>
        <DialogFooter mode="live" onClose={close}
          extra={<><button type="button" className="btn" data-field="survey-codes-open" onClick={open}>Open preset…</button><button type="button" className="btn" data-field="survey-codes-save" disabled={codes.length === 0} onClick={save}>Save preset…</button></>} />
      </div>
    </div>
  );
}
