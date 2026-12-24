/**
 * Drafting standards → Sheet numbering (in-app report #289): the project's scheme for new sheets' numbers. A pattern of
 * {discipline}, {type}, {number} and {seq} (formulas {= …} too), the disciplines' codes and the kinds of drawing with their
 * series, all the user's own; Lapin's tables are indicative. Off by default: sheets are numbered as before. Renumber sheets…
 * shows each sheet's number now and the one it would take, and renumbers those ticked in one step.
 */

import { useEffect, useState } from 'react';
import { Plus, Trash2 } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import { withDisciplineAdded, withTypeAdded, type RenumberRow, type SheetNumberingInfo, type SheetScheme } from './sheetNumbering';

const PATTERN_HELP = '{discipline}: the sheet\'s discipline code. {type}: the kind\'s code. {number}: the series plus a step for each sheet (101, 102…), as many digits as Digits says. {seq}: 1, 2, 3… within the series. Formulas work too: {= seq * 10}.';
const OFF_HELP = 'Off: a new sheet takes the number after the last sheet\'s, as before.';
const DEFAULTS_HELP = 'Lapin\'s codes and series are indicative: set them to your office\'s or your country\'s standard. Save them in a project template or a standards file to start other projects with them.';

/** A text field that sends its value when it is left or Enter is pressed. */
function Cell({ value, onDone, size, number, label }: { value: string | number; onDone: (v: string) => void; size?: number; number?: boolean; label: string }) {
  return (
    <input key={String(value)} defaultValue={String(value)} size={size} inputMode={number ? 'numeric' : undefined} aria-label={label} data-no-i18n
      onBlur={(e) => { if (e.target.value.trim() !== String(value)) onDone(e.target.value.trim()); }}
      onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
  );
}

export function SheetNumberingTab() {
  const nodes = useSession((s) => s.nodes);
  const [info, setInfo] = useState<SheetNumberingInfo | null>(null);
  const [renumber, setRenumber] = useState<RenumberRow[] | null>(null);
  useEffect(() => {
    let live = true;
    void query<SheetNumberingInfo>('sheetNumbering.get').then((i) => { if (live && i) setInfo(i); }).catch(() => undefined);
    return () => { live = false; };
  }, [nodes]);
  if (!info) return null;
  const s = info.scheme;
  const save = (next: SheetScheme) => void execute('sheetNumbering.set', { scheme: next });
  const whole = (v: string, min: number) => { const n = Number(v); return Number.isInteger(n) && n >= min ? n : null; };
  const examples = s.types.slice(0, 4).map((t) => info.next?.[t.id]).filter(Boolean).join(', ');

  return (
    <div className="sheet-numbering" data-testid="sheet-numbering">
      <dl className="fields standards-options">
        <dt>Sheet numbering</dt>
        <dd><label><input type="checkbox" data-field="sheet-numbering-on" checked={s.on} onChange={(e) => save({ ...s, on: e.target.checked })} /> Number new sheets by discipline and kind of drawing</label></dd>
        <dt>Pattern</dt>
        <dd><Cell label="Pattern" value={s.pattern} size={28} onDone={(v) => save({ ...s, pattern: v })} />{s.on && examples && <span className="muted small" data-no-i18n>{` ${examples}…`}</span>}</dd>
        <dt>Digits</dt>
        <dd><Cell label="Digits" value={s.width} size={3} number onDone={(v) => { const n = whole(v, 1); if (n) save({ ...s, width: n }); }} /></dd>
      </dl>
      {!s.on && <p className="muted small">{OFF_HELP}</p>}
      <p className="muted small">{PATTERN_HELP}</p>

      <h4>Disciplines</h4>
      <table className="standards-table" data-testid="sheet-disciplines">
        <thead><tr><th>Discipline</th><th>Code</th><th /></tr></thead>
        <tbody>
          {s.disciplines.map((d, i) => (
            <tr key={`${i}:${d.name}`}>
              <td><Cell label="Discipline" value={d.name} onDone={(v) => { if (v) save({ ...s, disciplines: s.disciplines.map((x, j) => (j === i ? { ...x, name: v } : x)) }); }} /></td>
              <td><Cell label="Code" value={d.code} size={5} onDone={(v) => save({ ...s, disciplines: s.disciplines.map((x, j) => (j === i ? { ...x, code: v } : x)) })} /></td>
              <td className="row-tools"><button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => save({ ...s, disciplines: s.disciplines.filter((_, j) => j !== i) })}><Trash2 size={12} /></button></td>
            </tr>
          ))}
        </tbody>
      </table>
      <button type="button" className="btn compact" onClick={() => save(withDisciplineAdded(s))}><Plus size={13} />Discipline</button>

      <h4>Kinds of drawing</h4>
      <table className="standards-table" data-testid="sheet-kinds">
        <thead><tr><th>Kind</th><th title="What {type} writes">Code</th><th title="The series' start: its first sheet is the start plus one step">Series</th><th>Step</th>{s.on && <th>Next</th>}<th /></tr></thead>
        <tbody>
          {s.types.map((t, i) => (
            <tr key={t.id}>
              <td><Cell label="Kind" value={t.name} onDone={(v) => { if (v) save({ ...s, types: s.types.map((x, j) => (j === i ? { ...x, name: v } : x)) }); }} /></td>
              <td><Cell label="Code" value={t.code} size={4} onDone={(v) => save({ ...s, types: s.types.map((x, j) => (j === i ? { ...x, code: v } : x)) })} /></td>
              <td><Cell label="Series" value={t.series} size={6} number onDone={(v) => { const n = whole(v, 0); if (n != null) save({ ...s, types: s.types.map((x, j) => (j === i ? { ...x, series: n } : x)) }); }} /></td>
              <td><Cell label="Step" value={t.step} size={3} number onDone={(v) => { const n = whole(v, 1); if (n) save({ ...s, types: s.types.map((x, j) => (j === i ? { ...x, step: n } : x)) }); }} /></td>
              {s.on && <td data-no-i18n>{info.next?.[t.id] ?? ''}</td>}
              <td className="row-tools">{t.id !== 'general' && <button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => save({ ...s, types: s.types.filter((_, j) => j !== i) })}><Trash2 size={12} /></button>}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <button type="button" className="btn compact" onClick={() => save(withTypeAdded(s))}><Plus size={13} />Kind of drawing</button>
      <p className="muted small">A sheet made with a view takes the view's kind (plans, elevations, sections, details, 3D views, schedules); one made empty is General until its first view is placed. A number you type stays as you typed it.</p>
      <p className="muted small">{DEFAULTS_HELP}</p>

      <div className="row-buttons">
        <button type="button" className="btn" data-field="sheet-renumber" disabled={!s.on} title={s.on ? undefined : 'Turn sheet numbering on first'}
          onClick={() => void query<{ rows: RenumberRow[] }>('sheets.renumberPreview').then((r) => setRenumber(r?.rows ?? []))}>Renumber sheets…</button>
        {info.stored && <button type="button" className="btn" onClick={() => void execute('sheetNumbering.set', { scheme: null })}>Back to Lapin's</button>}
      </div>
      {renumber && <RenumberPanel rows={renumber} onDone={() => setRenumber(null)} />}
    </div>
  );
}

/** Each sheet's number now and the one it would take; those ticked (the ones that change, at first) renumbered in one step. */
function RenumberPanel({ rows, onDone }: { rows: RenumberRow[]; onDone: () => void }) {
  const [chosen, setChosen] = useState<Set<string>>(() => new Set(rows.filter((r) => r.from !== r.to).map((r) => r.id)));
  const [plan, setPlan] = useState<RenumberRow[]>(rows);
  useEffect(() => {
    let live = true;
    if (chosen.size === 0) { setPlan([]); return; }
    void query<{ rows: RenumberRow[] }>('sheets.renumberPreview', { ids: [...chosen] }).then((r) => { if (live && r) setPlan(r.rows); }).catch(() => undefined);
    return () => { live = false; };
  }, [chosen]);
  const to = new Map(plan.map((r) => [r.id, r.to]));
  const toggle = (id: string, on: boolean) => setChosen((c) => { const n = new Set(c); if (on) n.add(id); else n.delete(id); return n; });
  return (
    <div className="renumber-panel" data-testid="sheet-renumber">
      <table className="standards-table">
        <thead><tr><th /><th>Number</th><th>New number</th><th>Sheet</th></tr></thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.id}>
              <td><input type="checkbox" aria-label="Renumber" checked={chosen.has(r.id)} onChange={(e) => toggle(r.id, e.target.checked)} /></td>
              <td data-no-i18n>{r.from ?? ''}</td>
              <td data-no-i18n>{chosen.has(r.id) ? to.get(r.id) ?? '' : r.from ?? ''}</td>
              <td data-no-i18n>{r.name}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {rows.length === 0 && <p className="muted small">No sheets yet.</p>}
      <div className="row-buttons">
        <button type="button" className="btn primary" disabled={chosen.size === 0} onClick={() => void execute('sheets.renumber', { ids: [...chosen] }).then(onDone)}>Renumber</button>
        <button type="button" className="btn" onClick={onDone}>Cancel</button>
      </div>
    </div>
  );
}
