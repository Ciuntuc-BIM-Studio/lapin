/**
 * Earth walls (experimental, docs/plan-earth-buildings.md S1): the walls of earth with their prescriptive rules and their checks
 * over the analysis, the project's earth materials, and the project's earth values (the safety format and its factors, the Φ
 * method, the rules' limits). Each change is one earth.setProject or earth.setMaterial. The notice is always shown.
 */

import { Fragment, useState } from 'react';
import { X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute } from '../../engine/session';
import { useAnalysis } from '../analysis/hooks';
import { Field, UtilisationBar } from '../analysis/ChecksSection';
import {
  EARTH_NOTICE, FORMAT_LABEL, PHI_LABEL, TECHNIQUE_LABEL, earthSummary, indicativeWallTypes, parseNumber, presetArgs, ruleText, ruleVerdict,
  type EarthChecksDto, type EarthMaterialDto, type EarthMaterialsDto, type EarthSettingsDto,
} from './earth';

export function EarthNotice() {
  return <p className="warn-text small" role="note" data-testid="earth-notice">{EARTH_NOTICE}</p>;
}

/** Selects a wall in the model and closes the dialog so it can be seen. */
function select(id: string): void { useUi.setState({ selected: [id], selection: id, dialog: null }); }

export function EarthDialog() {
  const [tab, setTab] = useState<'walls' | 'materials' | 'project'>('walls');
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Earth walls">
      <div className="dialog wide">
        <header className="dialog-head">
          <span className="panel-title">Earth walls</span>
          <span className="badge small">Experimental</span>
          <button type="button" className="icon" onClick={() => useUi.setState({ dialog: null })} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body" data-testid="earth-dialog">
          <EarthNotice />
          <div className="row" role="tablist">
            <button type="button" role="tab" className={tab === 'walls' ? 'btn active' : 'btn'} aria-selected={tab === 'walls'} onClick={() => setTab('walls')} data-testid="earth-tab-walls">Walls</button>
            <button type="button" role="tab" className={tab === 'materials' ? 'btn active' : 'btn'} aria-selected={tab === 'materials'} onClick={() => setTab('materials')} data-testid="earth-tab-materials">Materials</button>
            <button type="button" role="tab" className={tab === 'project' ? 'btn active' : 'btn'} aria-selected={tab === 'project'} onClick={() => setTab('project')} data-testid="earth-tab-project">Earth values</button>
          </div>
          {tab === 'walls' && <WallsTab />}
          {tab === 'materials' && <MaterialsTab />}
          {tab === 'project' && <ProjectTab />}
        </div>
      </div>
    </div>
  );
}

function WallsTab() {
  const data = useAnalysis<EarthChecksDto>('earth.checks');
  const [open, setOpen] = useState<string | null>(null);
  if (!data) return <p className="muted small">Checking…</p>;
  if (data.walls.length === 0) return <p className="muted small" data-testid="earth-none">No wall of an earth material: give a wall type a core of rammed earth, adobe, cob or CSEB (or add the indicative types under Earth values).</p>;
  const sum = earthSummary(data.walls);
  const ruleKeys = data.walls[0]!.rules.map((r) => r.key);
  return (
    <>
      <p className="small" data-testid="earth-summary"><span>Walls</span>: <b data-no-i18n>{sum.walls}</b> · <span>Failing</span>: <b data-no-i18n>{sum.failing}</b></p>
      {data.analysis === false && <p className="warn-text small">The analysis did not run: only the rules are measured. Run the analysis for the checks.</p>}
      <div className="table-scroll">
        <table className="standards-table" data-testid="earth-walls">
          <thead>
            <tr>
              <th>Wall</th><th>Technique</th>
              {data.walls[0]!.rules.map((r) => <th key={r.key}>{r.name}</th>)}
              <th>Utilisation</th><th>Governing</th><th>Verdict</th>
            </tr>
          </thead>
          <tbody>
            {data.walls.map((w) => (
              <Fragment key={w.id}>
                <tr data-testid="earth-wall-row" onClick={() => setOpen(open === w.id ? null : w.id)}>
                  <td><button type="button" className="link" onClick={(e) => { e.stopPropagation(); select(w.id); }} data-no-i18n>{w.name}</button></td>
                  <td>{TECHNIQUE_LABEL[w.technique] ?? w.technique}</td>
                  {ruleKeys.map((k) => {
                    const r = w.rules.find((x) => x.key === k);
                    return <td key={k} className={r?.ok === false ? 'warn-text' : undefined} title={r?.note} data-no-i18n>{r ? ruleText(r) : '–'}</td>;
                  })}
                  <td><UtilisationBar u={w.utilisation} /></td>
                  <td>{w.governing?.name ?? '–'}</td>
                  <td className={w.ok ? undefined : 'warn-text'}>{w.ok ? 'Pass' : 'Fail'}</td>
                </tr>
                {open === w.id && (
                  <tr><td colSpan={ruleKeys.length + 5}><WallDetail checks={w.checks} rules={w.rules} notes={w.notes} /></td></tr>
                )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </div>
      {data.storeys.map((s) => (
        <p key={s.id ?? ''} className="small" data-testid="earth-density"><span>Wall density</span> <span data-no-i18n>{s.name ?? ''}: X {s.densityX?.toFixed(1) ?? '–'} % · Y {s.densityY?.toFixed(1) ?? '–'} % ({s.floor.toFixed(1)} m²)</span></p>
      ))}
      {data.notes.length > 0 && <details className="small"><summary>Notes</summary><ul>{data.notes.map((n) => <li key={n}>{n}</li>)}</ul></details>}
      <EarthNotice />
    </>
  );
}

export function WallDetail({ checks, rules, notes }: { checks: EarthChecksDto['walls'][number]['checks']; rules: EarthChecksDto['walls'][number]['rules']; notes: string[] }) {
  return (
    <div className="small" data-testid="earth-wall-detail">
      <b>Prescriptive rules</b>
      <ul>{rules.map((r) => <li key={r.key}><span>{r.name}</span>: <span data-no-i18n>{ruleText(r)}</span> · <span>{ruleVerdict(r)}</span> <span className="muted" data-no-i18n>({r.note})</span></li>)}</ul>
      <b>Design checks</b>
      {checks.length === 0 ? <p className="muted">None: run the analysis, or give the format's factors.</p> : (
        <ul>{checks.map((c) => (
          <li key={c.key}>
            <span>{c.name}</span> <UtilisationBar u={c.done ? c.utilisation : null} />
            <span className="muted" data-no-i18n> {c.clause}{c.combinationName ? ` · ${c.combinationName}` : ''}</span>
            <div className="muted" data-no-i18n>{c.values.map((v) => `${v.name} = ${+v.value.toPrecision(4)}${v.unit ? ` ${v.unit}` : ''}`).join(' · ')}</div>
            {c.note && <div className="muted" data-no-i18n>{c.note}</div>}
          </li>
        ))}</ul>
      )}
      {notes.length > 0 && <ul className="muted">{notes.map((n) => <li key={n} data-no-i18n>{n}</li>)}</ul>}
    </div>
  );
}

/** The material's numbers: compressive strength fc, flexural tension ft (0: none), cohesion c and friction μ on the beds or lifts, E (empty: K_E · fc), density. */
const MATERIAL_FIELDS: { key: keyof EarthMaterialDto & string; arg: string; label: string }[] = [
  { key: 'fc', arg: 'fc', label: 'fc (MPa)' }, { key: 'ft', arg: 'ft', label: 'ft (MPa)' }, { key: 'c', arg: 'c', label: 'c (MPa)' },
  { key: 'mu', arg: 'mu', label: 'μ' }, { key: 'E', arg: 'E', label: 'E (MPa)' }, { key: 'density', arg: 'density', label: 'Density (kg/m³)' },
];

function MaterialsTab() {
  const data = useAnalysis<EarthMaterialsDto>('earth.materials');
  if (!data) return <p className="muted small">Loading…</p>;
  if (data.materials.length === 0) return <p className="muted small">No earth material yet: a material named rammed earth, adobe, cob, CSEB (or carrying Lapin_Earth) is one.</p>;
  return (
    <div data-testid="earth-materials">
      {data.materials.map((m) => (
        <fieldset key={m.id} className="small" data-testid="earth-material">
          <legend data-no-i18n>{m.name}</legend>
          <div className="row wrap">
            <label className="row small"><span>Technique</span>
              <select value={m.technique} aria-label="Technique" onChange={(e) => void execute('earth.setMaterial', { id: m.id, technique: e.target.value })}>
                {data.techniques.map((t) => <option key={t.key} value={t.key}>{t.label}</option>)}
              </select>
            </label>
            <button type="button" className="btn"
              onClick={() => { const t = data.techniques.find((x) => x.key === m.technique); if (t) void execute('earth.setMaterial', presetArgs(t, m.id)); }}>Indicative values</button>
          </div>
          <div className="row wrap">
            {MATERIAL_FIELDS.map((f) => (
              <Field key={f.key} label={f.label} title={f.label} test={`earth-${f.arg}`} value={m[f.key] == null ? '' : String(m[f.key])}
                onApply={(t) => { const v = parseNumber(t); if (v === undefined) return false; void execute('earth.setMaterial', { id: m.id, [f.arg]: v }); return true; }} />
            ))}
            <label className="row small"><span>Stabiliser</span>
              <select value={m.stabiliser ?? ''} aria-label="Stabiliser" onChange={(e) => void execute('earth.setMaterial', { id: m.id, stabiliser: e.target.value || null })}>
                <option value="">–</option>{['none', 'cement', 'lime', 'other'].map((s) => <option key={s} value={s}>{s}</option>)}
              </select>
            </label>
            <label className="row small"><input type="checkbox" checked={m.tested} onChange={(e) => void execute('earth.setMaterial', { id: m.id, tested: e.target.checked })} />Tested</label>
          </div>
          <p className="muted small" data-no-i18n>fc: {m.fcSource} · E: {m.eSource} · ρ: {m.densitySource}</p>
        </fieldset>
      ))}
      <EarthNotice />
    </div>
  );
}

const NUMBER_LABEL: Record<string, string> = {
  gammaM: 'γM', phiC: 'φ compression', phiV: 'φ shear', phiF: 'φ flexure', fs: 'FS', simpleA: 'a', simpleB: 'b', KE: 'K_E', alpha: 'α',
  shearCap: 'Shear cap (MPa)', rho: 'ρ (hef = ρ h)', ea: 'ea (m)', bearingLength: 'Bearing length (m)', crossWallMin: 'Bracing wall length (m)',
};

function ProjectTab() {
  const s = useAnalysis<EarthSettingsDto>('earth.settings');
  if (!s) return <p className="muted small">Loading…</p>;
  const own = (s.project ?? {}) as Record<string, unknown>;
  const limits = (own.limits ?? {}) as Record<string, number>;
  const set = (args: Record<string, unknown>) => void execute('earth.setProject', args);
  const num = (k: string) => (typeof own[k] === 'number' ? String(own[k]) : '');
  return (
    <div data-testid="earth-project">
      <p className="muted small">Lapin ships no code&apos;s values: enter your code&apos;s factors and limits. Empty takes Lapin&apos;s indicative default, or no limit.</p>
      <div className="row wrap">
        <label className="row small"><span>Safety format</span>
          <select aria-label="Safety format" data-testid="earth-format" value={(own.format as string) ?? s.defaults.format} onChange={(e) => set({ format: e.target.value })}>
            {s.formats.map((f) => <option key={f} value={f}>{FORMAT_LABEL[f] ?? f}</option>)}
          </select>
        </label>
        <label className="row small"><span>Φ method</span>
          <select aria-label="Φ method" value={(own.phiMethod as string) ?? s.defaults.phiMethod} onChange={(e) => set({ phiMethod: e.target.value })}>
            {s.phiMethods.map((f) => <option key={f} value={f}>{PHI_LABEL[f] ?? f}</option>)}
          </select>
        </label>
      </div>
      <div className="row wrap">
        {s.numbers.map((n) => (
          <Field key={n.key} label={NUMBER_LABEL[n.key] ?? n.key} title={NUMBER_LABEL[n.key] ?? n.key} test={`earth-${n.key}`} value={num(n.key)}
            placeholder={n.key in s.defaults ? String((s.defaults as unknown as Record<string, number>)[n.key]) : ''}
            onApply={(t) => { const v = parseNumber(t); if (v === undefined) return false; set({ [n.key]: v }); return true; }} />
        ))}
      </div>
      <div className="row wrap">
        <label className="row small"><input type="checkbox" checked={own.dpcAtFoot === true} onChange={(e) => set({ dpcAtFoot: e.target.checked })} />Damp-proof course at the foot (no friction)</label>
        <label className="row small"><input type="checkbox" checked={own.useFt === true} onChange={(e) => set({ useFt: e.target.checked })} />Let a tested ft count</label>
        <label className="row small"><input type="checkbox" checked={own.bondBeam === true} onChange={(e) => set({ bondBeam: e.target.checked })} />A bond beam is required</label>
      </div>
      <b className="small">Limits of the prescriptive rules</b>
      <div className="row wrap">
        {s.rules.map((r) => (
          <Field key={r.key} label={r.label} title={r.label} test={`earth-limit-${r.key}`} placeholder={`${r.max ? '≤' : '≥'}${r.unit ? ` ${r.unit}` : ''}`}
            value={limits[r.key] != null ? String(limits[r.key]) : ''}
            onApply={(t) => { const v = parseNumber(t); if (v === undefined) return false; set({ limits: { [r.key]: v } }); return true; }} />
        ))}
      </div>
      <div className="row">
        <button type="button" className="btn" data-testid="earth-add-types"
          onClick={() => void execute('edit.batch', { steps: indicativeWallTypes().map((args) => ({ command: 'architecture.createWallType', args })) })}>Add the indicative wall types</button>
      </div>
      <EarthNotice />
    </div>
  );
}
