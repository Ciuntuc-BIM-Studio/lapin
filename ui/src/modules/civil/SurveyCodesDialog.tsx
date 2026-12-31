/**
 * Survey codes (issue #293, step 2): what a point surveyed under each code is, in this project: into the terrain's surface, drawn
 * beside it, or left out; and what of the lines surveyed under each name goes into it, with the letters of their top and foot. Asked when a GNSS job is imported and kept here; saved as a preset file for the office's other projects.
 */

import { useCallback, useEffect, useState } from 'react';
import { Trash2, X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { saveFile } from '../../engine/files';
import { execute, query, useSession } from '../../engine/session';
import { pickText } from './survey';
import { LINE_USES, lettersOf, lettersOk, type Letters, type LineUse, type SurveyLineTable } from './lineCodes';
import { useLang } from '../../i18n';
import { CODE_USES, PRESET_MAX_CHARS, codeKey, codeLabel, type CodeUse, type SurveyCode } from './surveyCodes';

interface Table { codes: SurveyCode[]; lines: SurveyLineTable | null; preset: string }

export function SurveyCodesDialog() {
  const version = useSession((s) => s.version);
  const [table, setTable] = useState<Table | null>(null);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [letters, setLetters] = useState<Partial<Letters>>({});
  const lang = useLang((s) => s.lang);
  // A change sends the whole table, so none is made on one not read yet or not read again since the last change.
  const [writing, setWriting] = useState(false);
  const read = useCallback(() => query<Table>('civil.surveyCodes'), []);
  useEffect(() => {
    let live = true;
    void read().then((r) => { if (live) setTable(r ?? null); });
    return () => { live = false; };
  }, [version, read]);
  const ready = table !== null && !writing;
  const codes = table?.codes ?? [];
  const close = () => useUi.setState({ dialog: null });
  /** Sends a change and reads the table again, whether it was taken or refused (the session says why); true when it was taken. */
  const send = async (args: Record<string, unknown>) => {
    setWriting(true);
    try {
      const taken = await execute('civil.setSurveyCodes', args);
      setTable(await read() ?? null);
      return taken != null;
    } finally { setWriting(false); }
  };
  const set = (next: SurveyCode[]) => send({ codes: next.length > 0 ? next : null });
  const add = () => {
    const typed = code.trim();
    if (!typed || !ready) return;
    if (codes.some((c) => codeKey(c.code) === codeKey(typed))) { notify('This survey code is there already.'); return; }
    void set([...codes, { code: typed, use: 'ground' }]).then((taken) => { if (taken) setCode((now) => (now.trim() === typed ? '' : now)); });
  };
  // The lines go apart from the codes: a change of one leaves the other as the project has it.
  const lines: SurveyLineTable = table?.lines ?? { ...lettersOf(lang), names: [] };
  const setLines = (next: SurveyLineTable) => send({ lines: next });
  const addName = () => {
    const typed = name.trim();
    if (!typed || !ready) return;
    if (lines.names.some((n) => codeKey(n.name) === codeKey(typed))) { notify('This line name is there already.'); return; }
    void setLines({ ...lines, names: [...lines.names, { name: typed, use: 'foot' }] }).then((taken) => { if (taken) setName((now) => (now.trim() === typed ? '' : now)); });
  };
  /** A letter typed is kept when the field is left; the two are sent together, once they are ones the engine takes. */
  const keepLetters = () => {
    const next = { top: (letters.top ?? lines.top).trim(), foot: (letters.foot ?? lines.foot).trim() };
    if (!ready || (next.top === lines.top && next.foot === lines.foot)) { setLetters({}); return; }
    if (!lettersOk(next)) { notify('The top and the foot take one to three letters each, not the same ones.'); return; }
    void setLines({ ...lines, ...next }).then((taken) => { if (taken) setLetters({}); });
  };
  // A preset file is untrusted input: one past the engine's limit is not sent (the engine refuses it too).
  const open = () => void pickText('.json').then((f) => {
    if (!f) return;
    if (f.text.length > PRESET_MAX_CHARS) { notify('The survey codes preset is too large (over 1 MB).'); return; }
    void send({ preset: f.text, merge: true });
  });
  const save = () => { if (table) void saveFile(new TextEncoder().encode(table.preset), 'survey-codes.json', 'application/json'); };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" style={{ width: 520, maxWidth: '95vw' }} role="dialog" aria-label="Survey codes" data-testid="survey-codes" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Survey codes</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">What a point surveyed under each code is, in this project. Capitals do not matter. A code that ends in * is every code that begins so.</p>
          {table === null ? null : codes.length === 0
            ? <p data-testid="survey-codes-none">No survey codes yet: add one, open a preset, or keep them when you import a job.</p>
            : (
              <table>
                <thead><tr><th>Survey code</th><th>Its points</th><th /></tr></thead>
                <tbody>
                  {codes.map((c, i) => (
                    <tr key={c.code} data-code={c.code}>
                      <td data-no-i18n>{codeLabel(c.code)}</td>
                      <td>
                        <select value={c.use} disabled={!ready} data-field="survey-code-use" onChange={(e) => void set(codes.map((x, k) => (k === i ? { ...x, use: e.target.value as CodeUse } : x)))}>
                          {CODE_USES.map((u) => <option key={u.value} value={u.value}>{u.label}</option>)}
                        </select>
                      </td>
                      <td><button type="button" className="icon" title="Remove" aria-label="Remove" data-field="survey-code-remove" disabled={!ready} onClick={() => void set(codes.filter((_, k) => k !== i))}><Trash2 size={14} /></button></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          <div style={{ display: 'flex', gap: 6, marginTop: 8 }}>
            <input value={code} placeholder="New survey code" aria-label="New survey code" data-field="survey-code-new" onChange={(e) => setCode(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); add(); } }} />
            <button type="button" className="btn" disabled={!code.trim() || !ready} onClick={add}>Add</button>
          </div>
          <p className="muted small" style={{ marginTop: 14 }}>A line's code is a name, a number and a letter: the number tells one line from another, the letter its top from its foot. Its points join in the order they were shot.</p>
          <div style={{ display: 'flex', gap: 10, marginBottom: 6 }}>
            {(['top', 'foot'] as const).map((k) => (
              <label key={k} style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                <span>{k === 'top' ? 'Letter of the top' : 'Letter of the foot'}</span>
                <input value={letters[k] ?? lines[k]} disabled={!ready} maxLength={3} style={{ width: 44 }} data-field={`survey-line-${k}`}
                  onChange={(e) => setLetters({ ...letters, [k]: e.target.value })} onBlur={keepLetters}
                  onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); keepLetters(); } }} />
              </label>
            ))}
          </div>
          {lines.names.length > 0 && (
            <table data-testid="survey-lines">
              <thead><tr><th>Line name</th><th>Its lines</th><th /></tr></thead>
              <tbody>
                {lines.names.map((n, i) => (
                  <tr key={n.name} data-line={n.name}>
                    <td data-no-i18n>{n.name}</td>
                    <td>
                      <select value={n.use} disabled={!ready} data-field="survey-line-use" onChange={(e) => void setLines({ ...lines, names: lines.names.map((x, k) => (k === i ? { ...x, use: e.target.value as LineUse } : x)) })}>
                        {LINE_USES.map((u) => <option key={u.value} value={u.value}>{u.label}</option>)}
                      </select>
                    </td>
                    <td><button type="button" className="icon" title="Remove" aria-label="Remove" data-field="survey-line-remove" disabled={!ready} onClick={() => void setLines({ ...lines, names: lines.names.filter((_, k) => k !== i) })}><Trash2 size={14} /></button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <div style={{ display: 'flex', gap: 6, marginTop: 8 }}>
            <input value={name} placeholder="New line name" aria-label="New line name" data-field="survey-line-new" onChange={(e) => setName(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); addName(); } }} />
            <button type="button" className="btn" disabled={!name.trim() || !ready} onClick={addName}>Add</button>
          </div>
        </div>
        <DialogFooter mode="live" onClose={close}
          extra={<><button type="button" className="btn" data-field="survey-codes-open" disabled={!ready} onClick={open}>Open preset…</button><button type="button" className="btn" data-field="survey-codes-save" disabled={(codes.length === 0 && !table?.lines) || !ready} onClick={save}>Save preset…</button></>} />
      </div>
    </div>
  );
}
