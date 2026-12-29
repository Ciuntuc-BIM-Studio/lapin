/**
 * Drafting standards → Line types (docs/plan-user-extensibility.md §3.6): Lapin's line types and the project's own, each drawn;
 * a project's type edited as dashes and gaps with a live preview, renamed (every layer, axis style and object style that names it
 * follows), removed (what named it draws continuous); Import .lin… (AutoCAD's file: in millimetres or inches, the types shown
 * and chosen, a name the project has with other dashes asking update / keep both / skip) and Export .lin….
 */

import { parseDecimal } from '../../../shell/parseDecimal';
import { useEffect, useState } from 'react';
import { ArrowDown, ArrowUp, Copy, FileDown, FileUp, Plus, Trash2, X } from 'lucide-react';
import { notify } from '../../../app/store';
import { pickFile, safeFileName, saveFile } from '../../../engine/files';
import { t as tr } from '../../../i18n';
import { ChoiceAll, ChoiceSelect, ChoicesNote, tallySentence } from '../../../platform/ImportPreview';
import type { Choice } from '../../../platform/libraryFile';

/** A line type is the same thing by its name: replace by default, or keep both, or skip (LibraryMerge). */
const LIN_CHOICES: Choice[] = ['update', 'both', 'skip'];
import { LineSample } from './LineSample';
import { FrameBrowser } from '../../../shell/FrameBrowser';
import { useDialogFrames } from '../../../shell/dialogFrameState';
import { FirmFolderFiles } from '../FirmFolderFiles';
import { exportLin, importLin, readLin, removeLineType, setLineType, useLineTypes } from './lineTypes';
import {
  addPair, dashesText, defaultLineChoices, ELEMENT_LABELS, fromPairs, hasRun, isRun, lineConflicts, MARK_KINDS, MAX_ELEMENTS, moveElement, newElement,
  maxDash, parseDashes, removePair, RUN_KINDS, setElement, setPairValue, toPairs, validDashes, validPattern,
  type LineElement, type LineSizing, type OwnLineType, type ReadLineType,
} from './lineTypeModel';

interface Reading { text: string; units: 'mm' | 'in'; types: ReadLineType[]; skipped: string[]; chosen: Record<string, boolean>; choices: Record<string, string> }

/** The name a new type starts with: free among every name in use. */
function freeName(base: string, taken: string[]): string {
  const used = new Set(taken.map((n) => n.toLowerCase()));
  if (!used.has(base.toLowerCase())) return base;
  for (let n = 2; ; n++) if (!used.has(`${base} ${n}`.toLowerCase())) return `${base} ${n}`;
}

export function LineTypesTab() {
  const lt = useLineTypes();
  const [selected, setSelected] = useState<string | null>(null);
  const [reading, setReading] = useState<Reading | null>(null);
  // The frame's rail browser in the tab's list (View → Interface…; T2, decision 2742): searched, grouped, with a live sample.
  const frameOn = useDialogFrames((st) => st.newFrame);
  const [search, setSearch] = useState('');
  const own = lt?.own ?? [];
  const builtin = lt?.builtin ?? [];
  const taken = [...builtin.map((b) => b.name), 'continuous', 'solid', ...own.map((o) => o.name)];
  const current: Current | null = (() => {
    const o = own.find((x) => x.name === selected);
    if (o) return { name: o.name, dashes: o.dashes, elements: o.elements ?? null, repeat: o.repeat ?? null, sizing: o.sizing ?? null, own: o };
    const b = builtin.find((x) => x.name === selected);
    return b ? { name: b.name, dashes: b.dashes, elements: b.elements ?? null, repeat: b.repeat ?? null, sizing: b.sizing ?? null, own: null } : null;
  })();

  const make = async (name: string, dashes: number[], description?: string, elements?: LineElement[] | null, repeat?: number | null, sizing?: LineSizing) => {
    const r = await setLineType({ name, dashes, ...(description ? { description } : {}), ...(elements?.length ? { elements, repeat: repeat ?? null } : {}), ...(sizing ? { sizing } : {}) });
    if (r) setSelected(r.name);
  };

  const importFile = async (units: 'mm' | 'in', again?: { text: string }, given?: { bytes: Uint8Array }) => {
    let text = again?.text;
    if (text == null) {
      const f = given ?? await pickFile('AutoCAD line types (.lin)', 'lin');
      if (!f) return;
      text = new TextDecoder().decode(f.bytes);
    }
    const r = await readLin(text, units);
    if (!r) return;
    if (r.lineTypes.length === 0) { notify('The file has no line types Lapin can read (a .lin file: *NAME, then A, dash, -gap, …).'); return; }
    setReading({ text, units, types: r.lineTypes, skipped: r.skipped, chosen: Object.fromEntries(r.lineTypes.map((l) => [l.name, true])), choices: defaultLineChoices(r.lineTypes) });
  };

  const applyImport = async () => {
    if (!reading) return;
    const names = reading.types.filter((l) => reading.chosen[l.name]).map((l) => l.name);
    if (names.length === 0) { setReading(null); return; }
    const r = await importLin({ text: reading.text, units: reading.units, names, choices: reading.choices });
    setReading(null);
    if (r) notify(tallySentence(r));
  };

  const exportAll = async () => {
    const r = await exportLin();
    if (!r) return;
    const saved = await saveFile(new TextEncoder().encode(r.text), safeFileName(r.file, 'lapin.lin'), 'text/plain');
    if (saved) notify(`Exported ${saved}.`);
  };

  if (!lt) return <p className="muted">Reading…</p>;

  if (reading) {
    const conflicts = lineConflicts(reading.types);
    return (
      <div className="line-types-import" data-testid="lin-import">
        <h4 className="eyebrow">Line types in the file</h4>
        <div className="row">
          <label className="small muted">Dashes in the file are in
            <select value={reading.units} data-field="lin-units" onChange={(e) => void importFile(e.target.value as 'mm' | 'in', reading)}>
              <option value="mm">millimetres</option><option value="in">inches</option>
            </select>
          </label>
        </div>
        <table className="layer-table">
          <thead><tr><th /><th>Name</th><th>Pattern</th><th>In the project</th><th>
            {conflicts.length > 0 && (
              <ChoiceAll choices={LIN_CHOICES} title="The same choice for every line type that differs" data-choice-all="lineTypes"
                onChoose={(v) => setReading({ ...reading, choices: Object.fromEntries(conflicts.map((c) => [c.name, v])) })} />
            )}
          </th></tr></thead>
          <tbody>
            {reading.types.map((l) => (
              <tr key={l.name}>
                <td><input type="checkbox" checked={reading.chosen[l.name] ?? false} data-lin-choose={l.name} onChange={(e) => setReading({ ...reading, chosen: { ...reading.chosen, [l.name]: e.target.checked } })} /></td>
                <td><span data-no-i18n>{l.name}</span>{l.description && <span className="muted small" data-no-i18n> · {l.description}</span>}
                  {(l.unknown?.length ?? 0) > 0 && <span className="muted small" title="Shapes Lapin has no drawing for are left out; the line keeps its dashes"> · {tr('shapes left out')}: <span data-no-i18n>{l.unknown!.join(', ')}</span></span>}</td>
                <td><LineSample dashes={l.dashes} elements={l.elements} repeat={l.repeat} /></td>
                <td className="small">
                  {l.builtin ? <span className="muted">comes in beside Lapin's, named (file)</span> : !l.exists ? <span className="muted">new</span> : l.same ? <span className="muted">the same</span>
                    : <ChoiceSelect choices={LIN_CHOICES} value={(reading.choices[l.name] ?? 'update') as Choice} data-choice-lintype={l.name} onChange={(c) => setReading({ ...reading, choices: { ...reading.choices, [l.name]: c } })} />}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {reading.skipped.length > 0 && <p className="muted small" data-no-i18n>{reading.skipped.join(' · ')}</p>}
        <ChoicesNote />
        <div className="row">
          <button type="button" className="btn primary" data-field="lin-import-apply" onClick={() => void applyImport()}>Import</button>
          <button type="button" className="btn" onClick={() => setReading(null)}>Cancel</button>
        </div>
      </div>
    );
  }

  return (
    <div className="line-types" data-testid="line-types">
      <div className="row">
        <button type="button" className="btn" data-field="lt-new" onClick={() => void make(freeName(tr('Line type'), taken), [6, 2, 1, 2])}><Plus size={13} />New</button>
        <button type="button" className="btn" data-field="lt-import" title="An AutoCAD line type file: its dashes, gaps and texts are kept, and AutoCAD's own shapes (zigzag, batting, box, circle, track) are drawn as Lapin's" onClick={() => void importFile('mm')}><FileUp size={13} />Import .lin…</button>
        <button type="button" className="btn" data-field="lt-export" disabled={own.length === 0} onClick={() => void exportAll()}><FileDown size={13} />Export .lin…</button>
      </div>
      <div className="line-types-body" style={{ display: 'flex', gap: 16, alignItems: 'flex-start' }}>
        <div style={{ minWidth: 260 }}>
          {frameOn ? (
            <FrameBrowser id="lineTypes" label="Line types" selected={selected} onSelect={setSelected} search={search} onSearch={setSearch} searchLabel="Search line types" empty="None of your own yet: make one, or import a .lin file." itemData="lt"
              items={[...own.map((o) => ({ id: o.name, label: o.name, group: "This project's" })), { id: 'continuous', label: 'continuous', group: "Lapin's" }, ...builtin.map((b) => ({ id: b.name, label: b.name, group: "Lapin's", note: b.description }))]}
              preview={(name) => { const x = own.find((o) => o.name === name) ?? builtin.find((b) => b.name === name); return <LineSample dashes={x?.dashes ?? []} elements={x?.elements} repeat={x?.repeat} sizing={x?.sizing} width={200} />; }} />
          ) : <>
          <h4 className="eyebrow">This project's</h4>
          {own.length === 0 && <p className="muted small">None of your own yet: make one, or import a .lin file.</p>}
          <ul className="doc-templates lt-list">
            {own.map((o) => (
              <li key={o.id} className={o.name === selected ? 'active' : undefined}>
                <button type="button" data-lt={o.name} onClick={() => setSelected(o.name)}><strong data-no-i18n>{o.name}</strong><LineSample dashes={o.dashes} elements={o.elements} repeat={o.repeat} sizing={o.sizing} width={120} /></button>
              </li>
            ))}
          </ul>
          <h4 className="eyebrow">Lapin's</h4>
          <ul className="doc-templates lt-list">
            <li><span className="small"><span>continuous</span></span></li>
            {builtin.map((b) => (
              <li key={b.name} className={b.name === selected ? 'active' : undefined}>
                <button type="button" data-lt={b.name} onClick={() => setSelected(b.name)}><strong data-no-i18n>{b.name}</strong>{b.description && <span className="muted small">{b.description}</span>}<LineSample dashes={b.dashes} elements={b.elements} repeat={b.repeat} sizing={b.sizing} width={120} /></button>
              </li>
            ))}
          </ul>
          </>}
          <FirmFolderFiles ext="lin" onPick={(f) => importFile('mm', undefined, f)}
            save={{ disabled: own.length === 0, get: async () => { const r = await exportLin(); return r ? { text: r.text, name: r.file.replace(/\.[^.]+$/, '') } : null; } }} />
        </div>
        <div className="grow">
          {!current && selected === 'continuous' ? <p className="muted" data-testid="lt-continuous">continuous is a plain solid line: there is nothing to edit. Choose another line type, or make one.</p>
            : !current ? <p className="muted">Choose a line type, or make one. Layers, grid axes, object styles and linework take it by its name.</p>
            : <LineTypeEditor key={current.name} cur={current} taken={taken} onSelect={setSelected} onCopy={(name, c) => void make(name, c.dashes, undefined, c.elements, c.repeat, c.sizing)} />}
        </div>
      </div>
    </div>
  );
}

interface Current { name: string; dashes: number[]; elements: LineElement[] | null; repeat: number | null; sizing: LineSizing; own: OwnLineType | null }

function LineTypeEditor({ cur, taken, onSelect, onCopy }: {
  cur: Current; taken: string[]; onSelect: (name: string | null) => void; onCopy: (name: string, cur: Current) => void;
}) {
  const o = cur.own;
  const [pairs, setPairs] = useState(() => toPairs(cur.dashes));
  const [text, setText] = useState('');
  useEffect(() => { setPairs(toPairs(cur.dashes)); }, [cur.dashes.join(',')]);
  const elements = cur.elements ?? [];
  // A complex type may have no dashes: a solid line under its marks, or none under a run (decision 1110).
  const solid = elements.length > 0 && cur.dashes.length === 0;
  const dashes = solid ? [] : fromPairs(pairs);
  // Sized on the model (forum topic 372, decision 2371): its millimetres grow and shrink with the view's scale.
  const model = cur.sizing === 'model' && elements.length > 0;
  const most = maxDash(model ? 'model' : null);
  const valid = validPattern(dashes, elements, most);
  const commit = (next: [number, number][]) => { setPairs(next); if (o && validDashes(fromPairs(next), most)) void setLineType({ name: o.name, dashes: fromPairs(next) }); };
  const commitElements = (next: LineElement[]) => {
    if (!o) return;
    // The last element gone: dashes again, the ones shown (or Lapin's dashed).
    const back = next.length === 0 && cur.dashes.length === 0 ? (validDashes(fromPairs(pairs), most) ? fromPairs(pairs) : [3, 1.5]) : undefined;
    void setLineType({ name: o.name, elements: next, ...(back ? { dashes: back } : {}) });
  };
  return (
    <div data-testid="line-type-editor">
      {o ? (
        <label className="field-line"><span className="eyebrow">Name</span>
          <input data-field="lt-name" defaultValue={o.name} key={o.name}
            onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== o.name) void setLineType({ name: o.name, newName: v }).then((r) => { if (r) onSelect(r.name); else e.target.value = o.name; }); }} />
        </label>
      ) : <h3 className="tpl-title" data-no-i18n>{cur.name}</h3>}
      {o && (
        <label className="field-line"><span className="eyebrow">Description</span>
          <input data-field="lt-description" defaultValue={o.description ?? ''} key={`${o.name}d${o.description ?? ''}`}
            onBlur={(e) => { const v = e.target.value.trim(); if (v !== (o.description ?? '')) void setLineType({ name: o.name, description: v }); }} />
        </label>
      )}
      <div className="lt-preview"><LineSample dashes={valid ? dashes : []} elements={elements} repeat={cur.repeat} sizing={model ? 'model' : null} width={300} scale={6} stroke={2} corner={elements.length > 0} /></div>
      {elements.length > 0 && (
        <>
          <label className="field-line"><span className="eyebrow">Sizes</span>
            <select data-field="lt-sizing" disabled={!o} value={model ? 'model' : 'paper'}
              onChange={(e) => o && void setLineType({ name: o.name, sizing: e.target.value === 'model' ? 'model' : 'paper' })}>
              <option value="paper">On paper</option>
              <option value="model">On the model</option>
            </select>
          </label>
          <p className="muted small">{model
            ? "On the model: millimetres of the model, so the pattern grows and shrinks with the view's scale (a batting as wide as its insulation). The preview shows it at 1:100."
            : 'On paper: printed the same size at every scale, as pens are.'}</p>
        </>
      )}
      {elements.length > 0 && (
        <label className="small">
          <input type="checkbox" disabled={!o || hasRun(elements)} checked={solid} data-field="lt-solid"
            onChange={(e) => o && void setLineType({ name: o.name, dashes: e.target.checked ? [] : (validDashes(fromPairs(pairs), most) ? fromPairs(pairs) : [6, 2]) })} />
          {' '}Solid line under the marks
        </label>
      )}
      {hasRun(elements) && <p className="muted small">A run takes the line's place: its dashes are not drawn.</p>}
      {solid && !hasRun(elements) && (
        <label className="field-line"><span className="eyebrow">Repeat mm</span>
          <input className="num" disabled={!o} data-field="lt-repeat" key={`rep${cur.repeat ?? ''}`} defaultValue={String(cur.repeat ?? 20)}
            onBlur={(e) => { const n = parseDecimal(e.target.value); if (o && n !== null && n > 0 && n !== cur.repeat) void setLineType({ name: o.name, repeat: n }); }} />
        </label>
      )}
      {!solid && <table className="layer-table lt-pairs">
        <thead><tr><th>Dash mm</th><th>Gap mm</th><th /></tr></thead>
        <tbody>
          {pairs.map(([d, g], i) => (
            <tr key={i}>
              {([d, g] as number[]).map((v, part) => (
                <td key={part}>
                  <input className="num" disabled={!o} data-lt-value={`${i}-${part}`} key={`${i}${part}${v}`} defaultValue={String(v)}
                    onBlur={(e) => { const n = parseDecimal(e.target.value); if (n !== null && n !== v) commit(setPairValue(pairs, i, part as 0 | 1, n)); else e.target.value = String(v); }} />
                </td>
              ))}
              <td>{o && pairs.length > 1 && <button type="button" className="icon mini" title="Remove this dash and gap" aria-label="Remove this dash and gap" onClick={() => commit(removePair(pairs, i))}><X size={11} /></button>}</td>
            </tr>
          ))}
        </tbody>
      </table>}
      {!valid && <p className="error-text small">{model ? 'Each dash and gap is above 0 and under 10000 mm.' : 'Each dash and gap is above 0 and under 100 mm.'}</p>}
      {o && !solid && (
        <div className="row">
          <button type="button" className="btn small" data-field="lt-add-pair" onClick={() => commit(addPair(pairs))}><Plus size={12} />Dash and gap</button>
          <input placeholder="Or type them: 6 2 1 2" value={text} aria-label="Dashes and gaps" data-field="lt-dashes-text" onChange={(e) => setText(e.target.value)}
            onKeyDown={(e) => { if (e.key === 'Enter') { const d = parseDashes(text, most); if (d) { commit(toPairs(d)); setText(''); } else notify(model ? 'Dashes and gaps are numbers in mm, above 0 and under 10000.' : 'Dashes and gaps are numbers in mm, above 0 and under 100.'); } }} />
        </div>
      )}
      {!solid && <p className="muted small">{model ? 'Millimetres of the model, a dash then its gap, repeated along the line:' : 'Paper millimetres, a dash then its gap, repeated along the line:'} <span data-no-i18n>{dashesText(dashes)}</span></p>}
      <ElementsEditor elements={elements} dashes={dashes} editable={!!o} model={model} onChange={commitElements} />
      <div className="row">
        <button type="button" className="btn" data-field="lt-duplicate" title="A copy of this type in the project, to change" onClick={() => onCopy(freeName(`${cur.name} copy`, taken), cur)}><Copy size={13} />Duplicate</button>
        {o && <button type="button" className="btn danger" data-field="lt-remove" title="What names it draws continuous" onClick={() => void removeLineType(o.name).then(() => onSelect(null))}><Trash2 size={13} />Remove</button>}
      </div>
    </div>
  );
}

/** A number field that commits when it loses focus (a decimal comma read too); empty: `undefined`. */
function NumCell({ value, onSet, disabled, field, title }: { value: number | null | undefined; onSet: (v: number) => void; disabled: boolean; field: string; title?: string }) {
  return (
    <input className="num" disabled={disabled} data-lt-element={field} title={title} key={`${field}${value ?? ''}`} defaultValue={value == null ? '' : String(value)}
      onBlur={(e) => { const n = parseDecimal(e.target.value); if (n !== null && n !== value) onSet(n); else e.target.value = value == null ? '' : String(value); }} />
  );
}

/**
 * A line type's elements (decision 1110), in order: a text or a mark laid at its place along each repeat, a run along the whole
 * line; each with its size, offsets and turn. Lapin's own types are shown, not edited (Duplicate makes one of the project's).
 */
function ElementsEditor({ elements, dashes, editable, model, onChange }: { elements: LineElement[]; dashes: number[]; editable: boolean; model: boolean; onChange: (next: LineElement[]) => void }) {
  if (!editable && elements.length === 0) return null;
  const set = (i: number, patch: Partial<LineElement>) => onChange(setElement(elements, i, patch));
  return (
    <div className="lt-elements" data-testid="line-type-elements">
      <h4 className="eyebrow">Elements</h4>
      <p className="muted small">{model
        ? "Texts, marks and runs along the line, in millimetres of the model. A mark is laid once per repeat, at its place along the pattern; a run (zigzag, wave, batting, band) takes the line's place along its whole length."
        : "Texts, marks and runs along the line, in paper mm. A mark is laid once per repeat, at its place along the pattern; a run (zigzag, wave, batting, band) takes the line's place along its whole length."}</p>
      {elements.length > 0 && (
        <table className="layer-table lt-element-rows">
          <thead><tr><th>Kind</th><th>Text</th><th>Place mm</th><th>Size mm</th><th>Length mm</th><th>Along</th><th>Across</th><th>Rotation</th><th /><th>Fill</th><th /></tr></thead>
          <tbody>
            {elements.map((e, i) => {
              const run = isRun(e.kind);
              return (
                <tr key={i} data-lt-element-row={i}>
                  <td>
                    <select value={e.kind} disabled={!editable} data-lt-element={`${i}-kind`} onChange={(ev) => onChange(elements.map((x, j) => (j === i ? newElement(ev.target.value, dashes) : x)))}>
                      {[...MARK_KINDS, ...RUN_KINDS].map((k) => <option key={k} value={k}>{ELEMENT_LABELS[k]}</option>)}
                    </select>
                  </td>
                  <td>{e.kind === 'text' && (
                    <input disabled={!editable} data-lt-element={`${i}-text`} key={`t${e.text}`} defaultValue={e.text ?? ''} maxLength={32} size={6} data-no-i18n
                      onBlur={(ev) => { const v = ev.target.value.trim(); if (v && v !== e.text) set(i, { text: v }); else ev.target.value = e.text ?? ''; }} />
                  )}</td>
                  <td>{!run && <NumCell value={e.at ?? 0} disabled={!editable} field={`${i}-at`} title="How far along the pattern it is laid (mm)" onSet={(v) => set(i, { at: Math.max(0, v) })} />}</td>
                  <td><NumCell value={e.size} disabled={!editable} field={`${i}-size`} onSet={(v) => v > 0 && set(i, { size: v })} /></td>
                  <td>{(run && e.kind !== 'batting' || e.kind === 'box') && <NumCell value={e.length ?? null} disabled={!editable} field={`${i}-length`} onSet={(v) => v > 0 && set(i, { length: v })} />}</td>
                  <td>{!run && <NumCell value={e.x ?? 0} disabled={!editable} field={`${i}-x`} title="Moved along the line (mm)" onSet={(v) => set(i, { x: v })} />}</td>
                  <td><NumCell value={e.y ?? 0} disabled={!editable} field={`${i}-y`} title="Moved to the left of the line (mm)" onSet={(v) => set(i, { y: v })} /></td>
                  <td>{!run && <NumCell value={e.rotation ?? 0} disabled={!editable} field={`${i}-rotation`} onSet={(v) => set(i, { rotation: v })} />}</td>
                  <td>{!run && (
                    <select value={e.rotate ?? 'relative'} disabled={!editable} data-lt-element={`${i}-rotate`} onChange={(ev) => set(i, { rotate: ev.target.value as LineElement['rotate'] })}>
                      <option value="relative">With the line</option><option value="upright">Upright</option><option value="absolute">From the paper</option>
                    </select>
                  )}</td>
                  <td>{(e.kind === 'circle' || e.kind === 'box') && <input type="checkbox" disabled={!editable} checked={!!e.fill} data-lt-element={`${i}-fill`} onChange={(ev) => set(i, { fill: ev.target.checked })} />}</td>
                  <td>{editable && (
                    <span className="row" style={{ gap: 2 }}>
                      <button type="button" className="icon mini" title="Move up" aria-label="Move up" disabled={i === 0} onClick={() => onChange(moveElement(elements, i, -1))}><ArrowUp size={11} /></button>
                      <button type="button" className="icon mini" title="Move down" aria-label="Move down" disabled={i === elements.length - 1} onClick={() => onChange(moveElement(elements, i, 1))}><ArrowDown size={11} /></button>
                      <button type="button" className="icon mini" title="Remove this element" aria-label="Remove this element" data-lt-element={`${i}-remove`} onClick={() => onChange(elements.filter((_, j) => j !== i))}><X size={11} /></button>
                    </span>
                  )}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
      {editable && elements.length < MAX_ELEMENTS && (
        <select value="" data-field="lt-add-element" aria-label="Add an element…" onChange={(ev) => { if (ev.target.value) onChange([...elements, newElement(ev.target.value, dashes)]); }}>
          <option value="">Add an element…</option>
          {[...MARK_KINDS, ...RUN_KINDS].map((k) => <option key={k} value={k}>{ELEMENT_LABELS[k]}</option>)}
        </select>
      )}
    </div>
  );
}
