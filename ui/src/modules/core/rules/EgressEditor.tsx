/**
 * The rules' Escape routes tab (docs/plan-escape-routes.md, stage E1; decisions 1870–1876): the floor area a person takes by
 * room function (typed or pasted from a table), the clear width the occupants need (per person and in steps), the least widths,
 * a large room's doors, how the exits are counted (the widest taken as blocked by default, as long as the routes are not traced),
 * how distances will be measured, the building's fire classes and route categories, and the travel limits each class reads.
 * Lapin's own pack holds none of it. Every value is the pack writer's, indicative.
 */

import { useState } from 'react';
import { ClipboardPaste, Plus, X } from 'lucide-react';
import { LengthField, NumberField } from '../../../shell/cells';
import {
  EGRESS_VALUES, addTravel, mergeUses, namesFrom, parseUses, removeTravel, removeUse, requiredWidth, setEgressValue, setTravel, setUse, travelProblem, usesProblem,
  type EgressSection, type EgressValueKey, type TravelRow,
} from './egressModel';

type Props = { values: EgressSection; readOnly: boolean; onChange: (s: EgressSection) => void; setProblem: (p: string | null) => void };

export function EgressEditor({ values, readOnly, onChange, setProblem }: Props) {
  const [paste, setPaste] = useState<string | null>(null);
  const [fn, setFn] = useState('');
  const put = (next: EgressSection) => {
    const p = usesProblem(next.uses) ?? travelProblem(next.travel);
    if (p) { setProblem(`${p}.`); return; }
    setProblem(null);
    onChange(next);
  };
  const value = (key: EgressValueKey) => {
    const f = EGRESS_VALUES.find((x) => x.key === key)!;
    const commit = (v: number | null) => { const next = setEgressValue(values, key, v); if (!next) { setProblem(`${f.label}: between ${f.min} and ${f.max}${f.kind === 'persons' ? ', a whole number' : ''}.`); return; } put(next); };
    return (
      <tr key={key} title={f.title}><td>{f.label}</td>
        <td data-rule={`egress.${key}`}>{f.kind === 'length'
          ? <LengthField metres={values[key]} readOnly={readOnly} placeholder="not checked" min={f.min} max={f.max} onCommit={commit} />
          : <NumberField value={values[key]} readOnly={readOnly} placeholder="not checked" min={f.min} max={f.max} suffix={f.kind === 'persons' ? 'persons' : f.key === 'distanceFactor' ? '×' : 'm²'} onCommit={commit} />}</td></tr>
    );
  };
  const list = (key: 'fireClasses' | 'routeCategories', label: string, title: string) => {
    const text = values[key].join(', ');
    return (
      <label className="field-line" title={title || undefined}><span className="eyebrow">{label}</span>
        <input key={text} data-field={`rules-egress-${key}`} defaultValue={text} readOnly={readOnly} placeholder="A, B, C, D, E" data-no-i18n
          onBlur={(e) => { const next = namesFrom(e.target.value); if (next.join(', ') !== text) put({ ...values, [key]: next }); }} /></label>
    );
  };
  const example = [50, 100, 101, 250].map((n) => [n, requiredWidth(values, n)] as const).filter(([, w]) => w != null);
  const travelCell = (r: TravelRow, i: number, k: 'oneWay' | 'moreWays' | 'deadEnd') => (
    <td data-rule={`egress.travel.${i}.${k}`}><NumberField value={r[k]} suffix="m" readOnly={readOnly} min={1} max={500} onCommit={(n) => put(setTravel(values, i, { [k]: n ?? undefined }))} /></td>
  );
  const textCell = (r: TravelRow, i: number, k: 'fireClass' | 'routeCategory') => (
    <td><input key={`${i}-${r[k] ?? ''}`} className="cell" defaultValue={r[k] ?? ''} readOnly={readOnly} style={{ width: 60 }} data-no-i18n
      onBlur={(e) => { const v = e.target.value.trim(); if (v !== (r[k] ?? '')) put(setTravel(values, i, { [k]: v || undefined })); }} /></td>
  );
  return (
    <div data-testid="rules-egress">
      <h4 className="eyebrow">Occupants by room function</h4>
      <table className="layer-table rules-table" data-testid="rules-egress-uses">
        <thead><tr><th>Function</th><th>m² per person</th><th>Or persons</th><th /></tr></thead>
        <tbody>
          {values.uses.map((u, i) => (
            <tr key={u.function + i} data-use={u.function}>
              <td data-no-i18n>{u.function}</td>
              <td><NumberField value={u.areaPerPerson} suffix="m²" readOnly={readOnly} min={0.1} max={1000} onCommit={(n) => put(setUse(values, i, { areaPerPerson: n ?? undefined }))} /></td>
              <td><NumberField value={u.persons} readOnly={readOnly} min={0} max={100000} integer onCommit={(n) => put(setUse(values, i, { persons: n ?? undefined }))} /></td>
              <td>{!readOnly && <button type="button" className="icon mini" title="Remove this function" aria-label="Remove this function" onClick={() => put(removeUse(values, i))}><X size={11} /></button>}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {values.uses.length === 0 && <p className="muted small">No functions listed: rooms count no one until their function is listed here, or a count is typed on the room.</p>}
      {!readOnly && (
        <div className="row wrap">
          <input placeholder="Function" value={fn} data-field="rules-egress-new-use" onChange={(e) => setFn(e.target.value)} />
          <button type="button" className="btn small" disabled={!fn.trim()} data-field="rules-egress-add-use"
            onClick={() => { put(mergeUses(values, [{ function: fn.trim(), areaPerPerson: 10 }])); setFn(''); }}><Plus size={12} />Function</button>
          <button type="button" className="btn small" data-field="rules-egress-paste" title="Function; m² per person; or persons, a line each" onClick={() => setPaste(paste == null ? '' : null)}><ClipboardPaste size={12} />Paste a list…</button>
        </div>
      )}
      {!readOnly && paste != null && (
        <div className="rules-paste">
          <textarea rows={5} data-field="rules-egress-uses-text" value={paste} placeholder={'Office\t10\nAssembly\t0.5\nPlant room\t\t2'} onChange={(e) => setPaste(e.target.value)} data-no-i18n />
          <div className="row">
            <button type="button" className="btn small primary" data-field="rules-egress-uses-add" disabled={!paste.trim()}
              onClick={() => { const r = parseUses(paste); if (r.problem) { setProblem(`${r.problem}.`); return; } put(mergeUses(values, r.uses)); setPaste(null); }}>Add the functions</button>
            <span className="muted small">A function already listed takes the pasted values.</span>
          </div>
        </div>
      )}

      <h4 className="eyebrow">Widths</h4>
      <table className="layer-table rules-table">
        <tbody>
          {(['widthPerPerson', 'widthBase', 'widthBaseUpTo', 'widthStep', 'widthStepPersons', 'doorClearWidth', 'stairClearWidth', 'roomDoorsFrom', 'largeRoomPersons', 'largeRoomDoorHeight', 'defaultAreaPerPerson'] as EgressValueKey[]).map(value)}
          <tr><td>The exits of a storey</td>
            <td><select data-field="rules-egress-discount" value={values.discount} disabled={readOnly} onChange={(e) => put({ ...values, discount: e.target.value as EgressSection['discount'] })}>
              <option value="largest">The widest taken as blocked (two or more)</option>
              <option value="none">All counted</option>
            </select></td></tr>
        </tbody>
      </table>
      {example.length > 0 && <p className="muted small" data-testid="rules-egress-example">Needed: {example.map(([n, w]) => <span key={n} data-no-i18n>{n} → {Math.round(w! * 1000)} mm · </span>)}</p>}

      <h4 className="eyebrow">Distances (traced from stage 3)</h4>
      <table className="layer-table rules-table">
        <tbody>
          <tr><td>Measured</td>
            <td><select data-field="rules-egress-method" value={values.distanceMethod} disabled={readOnly} onChange={(e) => put({ ...values, distanceMethod: e.target.value as EgressSection['distanceMethod'] })}>
              <option value="walking">Along the walk line</option>
              <option value="straight">Straight × factor</option>
            </select></td></tr>
          {value('distanceFactor')}
          {value('clearance')}
        </tbody>
      </table>

      <h4 className="eyebrow">The building's classes and their travel limits</h4>
      {list('fireClasses', 'Fire classes', "The classes a project picks from; the travel limits below are read by them")}
      {list('routeCategories', 'Route categories', '')}
      <table className="layer-table rules-table" data-testid="rules-egress-travel">
        <thead><tr><th>Fire class</th><th>Route category</th><th>One way out</th><th>More ways out</th><th>Dead end</th><th /></tr></thead>
        <tbody>
          {values.travel.map((r, i) => (
            <tr key={i}>
              {textCell(r, i, 'fireClass')}{textCell(r, i, 'routeCategory')}
              {travelCell(r, i, 'oneWay')}{travelCell(r, i, 'moreWays')}{travelCell(r, i, 'deadEnd')}
              <td>{!readOnly && <button type="button" className="icon mini" title="Remove this row" aria-label="Remove this row" onClick={() => put(removeTravel(values, i))}><X size={11} /></button>}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {!readOnly && <button type="button" className="btn small" data-field="rules-egress-add-travel" onClick={() => put(addTravel(values, values.fireClasses[0]))}><Plus size={12} />Travel limit</button>}
      <p className="muted small">An empty value is not checked; nothing is refused. Until the routes are traced, the widest exit is taken as blocked unless you say otherwise. The values are yours, from the edition in force: indicative.</p>
    </div>
  );
}
