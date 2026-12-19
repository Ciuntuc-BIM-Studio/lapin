/**
 * Preferences → Quad → Quad editor… (in-app idea #296, decision 3950): which commands each part of the Quad shows, at which level,
 * for each class of element. The default table is what the Quad showed before; only the differences are saved (as a user
 * preference file kept on this computer, exported and imported as JSON), and Reset goes back to the table. The commands listed
 * for a class are the Quad's built-in ones and those its Quad has shown; the vocabulary's commands can be added.
 */

import { useRef, useState } from 'react';
import { X } from 'lucide-react';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { VOCABULARY } from '../viewport/cad/vocabulary';
import { classLabel } from './quad';
import {
  addedFor, ALL_CLASSES, COMMON_CLASSES, levelOf, withAdded, withLevel, withoutAdded, withoutClass, type QuadLevel, type QuadShown, type QuadTab,
} from './quadSets';
import { exportQuadSettings, importQuadSettings, resetQuadSettings, saveQuadSettings, useQuadUser, type Seen } from './quadStore';

const BUILT_IN: Seen[] = [
  { id: 'quad.move', label: 'Move', tab: 'edit' }, { id: 'quad.copy', label: 'Copy', tab: 'edit' }, { id: 'quad.rotate', label: 'Rotate', tab: 'edit' },
  { id: 'quad.mirror', label: 'Mirror', tab: 'edit' }, { id: 'quad.scale', label: 'Scale', tab: 'edit' }, { id: 'quad.delete', label: 'Delete', tab: 'edit' },
];

const LEVELS: { value: QuadLevel; label: string }[] = [{ value: 0, label: 'Hidden' }, { value: 1, label: 'Level 1' }, { value: 2, label: 'Level 2' }, { value: 3, label: 'Level 3' }];

export function QuadEditorDialog() {
  const settings = useQuadUser((u) => u.settings);
  const seen = useQuadUser((u) => u.seen);
  const info = useSession((s) => s.info);
  const [type, setType] = useState<string>(ALL_CLASSES);
  const [word, setWord] = useState('');
  const [addTab, setAddTab] = useState<QuadTab>('edit');
  const [addLevel, setAddLevel] = useState<QuadShown>(2);
  const [note, setNote] = useState('');
  const file = useRef<HTMLInputElement>(null);
  const close = () => useUi.setState({ dialog: null });

  const classes = [...new Set([...COMMON_CLASSES, ...(info?.nodeTypes.map((t) => t.type).filter((t) => /^(Ifc|Lapin)/.test(t)) ?? []), ...Object.keys(seen)])];
  const rows: Seen[] = [...BUILT_IN, ...(seen[ALL_CLASSES] ?? []), ...(type === ALL_CLASSES ? [] : seen[type] ?? [])]
    .filter((r, i, a) => a.findIndex((x) => x.id === r.id) === i && !r.id.startsWith('cad.'));
  const added = addedFor(settings, type);

  const exportFile = () => {
    const url = URL.createObjectURL(new Blob([exportQuadSettings()], { type: 'application/json' }));
    const a = document.createElement('a');
    a.href = url; a.download = 'lapin-quad.json'; a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  };
  const importFile = async (f: File | undefined) => {
    if (!f) return;
    setNote(importQuadSettings(await f.text()) ? 'Imported.' : 'That file is not a Quad settings file.');
  };

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Quad editor" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div className="dialog quad-editor-dialog" data-testid="quad-editor">
        <header className="dialog-head">
          <span className="panel-title">Quad editor</span>
          <button type="button" className="icon" onClick={close} title="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <p className="muted small">Which commands each part of the Quad shows, for each class of element. Level 1 is what opens near the pointer; levels 2 and 3 come as the pointer stays or hovers (when the Quad opens in levels). Hidden takes a command out. Only your changes are saved; Reset returns to what the Quad showed before.</p>
          <label className="row small">Class <select value={type} data-field="quad-class" onChange={(e) => setType(e.target.value)}>
            <option value={ALL_CLASSES}>All classes</option>
            {classes.map((c) => <option key={c} value={c} data-no-i18n="">{classLabel(c, info?.nodeTypes)}</option>)}
          </select></label>
          <div className="quad-editor-table" role="table">
            <span className="quad-editor-head">Command</span><span className="quad-editor-head">Part</span><span className="quad-editor-head">Level</span><span />
            {rows.map((r) => (
              <Row key={r.id} label={r.label} tab={r.tab} level={levelOf(settings, type, r.id, r.tab)} onLevel={(l) => saveQuadSettings(withLevel(settings, type, r.id, r.tab, l))} />
            ))}
            {added.map((a) => {
              const w = VOCABULARY.find((v) => v.command === a.command);
              return (
                <Row key={a.command} label={w?.label ?? a.command} tab={a.tab} level={a.level} onLevel={(l) => {
                  if (l === 0) return saveQuadSettings(withoutAdded(settings, type, a.command));
                  saveQuadSettings(withAdded(settings, type, { ...a, level: l }));
                }} />
              );
            })}
          </div>
          {rows.length === BUILT_IN.length && type !== ALL_CLASSES && <p className="muted small">Open the Quad on an element of this class once to list the commands it offers here.</p>}
          <div className="row small">
            <select aria-label="Add a command" value={word} data-field="quad-add-word" onChange={(e) => setWord(e.target.value)}>
              <option value="">Add a command…</option>
              {VOCABULARY.map((v) => <option key={v.command} value={v.command} data-no-i18n="">{v.label}</option>)}
            </select>
            <select aria-label="Part" value={addTab} onChange={(e) => setAddTab(e.target.value === 'selection' ? 'selection' : 'edit')}>
              <option value="edit">Edit</option><option value="selection">Selection</option>
            </select>
            <select aria-label="Level" value={addLevel} onChange={(e) => setAddLevel(Number(e.target.value) as QuadShown)}>
              <option value={1}>Level 1</option><option value={2}>Level 2</option><option value={3}>Level 3</option>
            </select>
            <button type="button" className="btn small" disabled={!word} data-field="quad-add" onClick={() => { saveQuadSettings(withAdded(settings, type, { command: word, tab: addTab, level: addLevel })); setWord(''); }}>Add</button>
          </div>
          {note && <p className="muted small" role="status">{note}</p>}
        </div>
        <footer className="dialog-foot">
          <button type="button" className="btn" data-field="quad-reset-class" onClick={() => saveQuadSettings(withoutClass(settings, type))}>Reset this class</button>
          <button type="button" className="btn" data-field="quad-reset-all" onClick={resetQuadSettings}>Reset all</button>
          <button type="button" className="btn" onClick={exportFile}>Export…</button>
          <button type="button" className="btn" onClick={() => file.current?.click()}>Import…</button>
          <input ref={file} type="file" accept=".json,application/json" hidden onChange={(e) => { void importFile(e.target.files?.[0]); e.target.value = ''; }} />
          <span className="grow" />
          <button type="button" className="btn primary" onClick={close}>Done</button>
        </footer>
      </div>
    </div>
  );
}

function Row({ label, tab, level, onLevel }: { label: string; tab: QuadTab; level: QuadLevel; onLevel: (l: QuadLevel) => void }) {
  return (
    <>
      <span>{label}</span>
      <span>{tab === 'edit' ? 'Edit' : 'Selection'}</span>
      <select aria-label={label} value={level} onChange={(e) => onLevel(Number(e.target.value) as QuadLevel)}>
        {LEVELS.map((l) => <option key={l.value} value={l.value}>{l.label}</option>)}
      </select>
      <span />
    </>
  );
}
