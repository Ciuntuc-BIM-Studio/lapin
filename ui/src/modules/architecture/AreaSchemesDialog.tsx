/**
 * Area schemes (Architecture → Area schemes; docs/plan-area-plans.md, forum topic 385, decision 1192): the project's sets of
 * areas (Gross floor area, FAR area, one's own), each independent of the others and of the rooms. Per scheme: its name,
 * whether IFC writes it as gross floor area, the tag its areas show, its types (how each counts: counted, exempt or
 * excluded; its colour and hatch in the area plans) with how many areas use each and their total, its checks (formulas
 * of counted, exempt, excluded and total, met or not), its area plans per storey and its schedule. Stage 2 (decision 1205):
 * schemes from a ready-made preset (indicative), types marked as the footprint, and the site, coefficients, cap, totals and
 * targets (AreaTargetsPanel). Stage 3: walls by role and groups (AreaRolesGroupsPanel).
 */

import { useState } from 'react';
import { Copy, Plus, Trash2, X } from 'lucide-react';
import { confirmAction } from '../../shell/prompts';
import { backdropClose } from '../../shell/Dialog';
import { ColourField } from '../../shell/ColourField';
import { NumberField } from '../../shell/cells';
import { notify, useUi } from '../../app/store';
import { activeStorey, execute, useSession } from '../../engine/session';
import { activate } from '../../platform/modules';
import { HatchSwatch } from '../core/HatchSwatch';
import { PendingDialog } from '../core/PendingDialog';
import { PatternOptions } from '../core/hatchUnits';
import { useHatchNames } from '../core/hatchCache';
import { areaText as area } from '../../engine/unitsStore';
import { useAreaSchemes, type AreaCategory } from './areas';
import { area as areaTool, areaLegend } from './areaTools';
import { AreaTargetsPanel } from './AreaTargetsPanel';
import { AreaRolesGroupsPanel } from './AreaRolesGroupsPanel';

const CATEGORY_LABEL: Record<AreaCategory, string> = { counted: 'Counted', exempt: 'Exempt', excluded: 'Excluded' };

export function AreaSchemesDialog() {
  const error = useSession((s) => s.error);
  const planViewId = useUi((x) => x.planViewId);
  const s = useAreaSchemes(planViewId);
  const [picked, setPicked] = useState<string | null>(null);
  const [newType, setNewType] = useState('');
  const hatches = useHatchNames();
  const close = () => useUi.setState({ dialog: null });
  if (!s) return <PendingDialog title="Area schemes" />;
  const scheme = s.schemes.find((x) => x.id === (picked ?? s.viewScheme ?? s.schemes[0]?.id)) ?? null;
  const storey = activeStorey();

  const setType = (name: string, patch: Record<string, string | number | boolean | null>) => scheme && void execute('architecture.setAreaType', { id: scheme.id, name, ...patch });
  const create = async (from?: string, preset?: string) => {
    const r = await execute('architecture.createAreaScheme', preset ? { preset } : from ? { from } : {}) as { id?: string } | null;
    if (r?.id) setPicked(r.id);
  };
  const openPlan = (id: string, storeyId: string) => { useUi.setState({ view: 'plan', storeyId, planViewId: id, selection: id, selected: [id] }); };
  const newPlan = async () => {
    if (!scheme || !storey) return;
    const r = await execute('architecture.createAreaPlan', { schemeId: scheme.id, storeyId: storey.id }) as { id?: string } | null;
    if (r?.id) { openPlan(r.id, storey.id); close(); activate(areaTool); }
  };
  const newSchedule = async () => {
    if (!scheme) return;
    const r = await execute('architecture.createSchedule', { kind: 'areas', areaScheme: scheme.id, name: `Area schedule – ${scheme.name}` }) as { id?: string } | null;
    if (r?.id) { useUi.setState({ view: 'schedule', scheduleId: r.id, selection: r.id, selected: [r.id] }); close(); notify('Area schedule made: it is in the project browser, under Schedules.'); }
  };
  const plans = scheme ? s.plans.filter((p) => p.scheme === scheme.id) : [];
  const usedOf = (name: string) => scheme?.used.find((u) => u.type.toLowerCase() === name.toLowerCase());

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div data-enter="own" className="dialog wide room-colors" role="dialog" aria-label="Area schemes" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head">
          <span className="panel-title">Area schemes</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <div className="row vv-set">
            <span className="eyebrow">Scheme</span>
            <select value={scheme?.id ?? ''} onChange={(e) => setPicked(e.target.value)}>
              {s.schemes.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
            </select>
            <button type="button" className="btn" title="A new area scheme, independent of the others" onClick={() => void create()}><Plus size={13} />New</button>
            {scheme && <button type="button" className="btn" title="A copy of this scheme's types and checks" onClick={() => void create(scheme.id)}><Copy size={13} />Duplicate</button>}
            {s.presets.length > 0 && (
              <select value="" title="A new scheme from a ready-made one: its types, coefficients, cap, totals and targets, indicative (the norms are yours: check them)" onChange={(e) => { if (e.target.value) void create(undefined, e.target.value); }}>
                <option value="">From a preset…</option>
                {s.presets.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
              </select>
            )}
            {scheme && <button type="button" className="btn" title="Delete the scheme and its areas: its area plans become ordinary plans"
              onClick={async () => { if (await confirmAction('Delete the area scheme {name} and its areas?', { name: scheme.name })) { void execute('architecture.deleteAreaScheme', { id: scheme.id }); setPicked(null); } }}><Trash2 size={13} />Delete</button>}
          </div>
          {scheme && (
            <div className="room-colors-head">
              <label>Name
                <input key={scheme.id + scheme.name} defaultValue={scheme.name} onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== scheme.name) void execute('architecture.updateAreaScheme', { id: scheme.id, name: v }); }} />
              </label>
              <label title="The tag each area shows, a line per bar: {name}, {number}, {areaType}, {category}, {area}, {perimeter}, {scheme}, and formulas {= …}">Tag
                <input key={scheme.id + scheme.tag} defaultValue={scheme.tag} onBlur={(e) => { const v = e.target.value.trim(); if (v !== scheme.tag) void execute('architecture.updateAreaScheme', { id: scheme.id, tag: v }); }} />
              </label>
              <label className="row" title="IFC writes this scheme's areas as gross floor area spaces (IfcSpace GFA); otherwise user-defined, named by the scheme">
                <input type="checkbox" checked={scheme.gross} onChange={(e) => void execute('architecture.updateAreaScheme', { id: scheme.id, gross: e.target.checked })} />Gross floor area in IFC
              </label>
            </div>
          )}
          {scheme && (
            <table className="layer-table room-colors-table">
              <thead><tr><th>Type</th><th title="How the type's areas count in the totals and checks">Counts as</th><th title="Areas of this type">Areas</th><th>Area</th><th>Colour</th><th>Hatch</th><th title="Hatch scale">Scale</th><th title="Hatch colour">Ink</th><th>Looks</th><th title="Its areas are the building's footprint (the site coverage ratio's), instead of the walls' outline on the ground storey">Footprint</th><th /></tr></thead>
              <tbody>
                {scheme.types.map((t) => {
                  const used = usedOf(t.name);
                  return (
                    <tr key={t.name}>
                      <td><input key={t.name} defaultValue={t.name} onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== t.name) setType(t.name, { rename: v }); }} /></td>
                      <td>
                        <select value={t.category} onChange={(e) => setType(t.name, { category: e.target.value })}>
                          {s.categories.map((c) => <option key={c} value={c}>{CATEGORY_LABEL[c]}</option>)}
                        </select>
                      </td>
                      <td className="num">{used?.count ?? 0}</td>
                      <td className="num">{used ? area(used.area) : ''}</td>
                      <td><ColourField value={t.color ?? '#ffffff'} onChange={(v) => setType(t.name, { color: v })} /></td>
                      <td>
                        <select value={t.hatch ?? ''} onChange={(e) => setType(t.name, { hatch: e.target.value || null })}>
                          <option value="">none</option>
                          <PatternOptions patterns={hatches} current={t.hatch ?? undefined} />
                        </select>
                      </td>
                      <td><NumberField className="narrow" title="Hatch scale" min={0.1} readOnly={!t.hatch} value={t.hatchScale ?? 1} onCommit={(v) => { if (v != null) setType(t.name, { hatchScale: v }); }} /></td>
                      <td><ColourField disabled={!t.hatch} value={t.hatchColor ?? '#555555'} onChange={(v) => setType(t.name, { hatchColor: v })} /></td>
                      <td><HatchSwatch hatch={t.hatch ?? null} scale={t.hatchScale ?? 1} fill={t.color ?? (t.hatch ? '#ffffff' : null)} size={28} /></td>
                      <td><input type="checkbox" checked={!!t.footprint} onChange={(e) => setType(t.name, { footprint: e.target.checked })} /></td>
                      <td><button type="button" className="icon mini" title="Take the type out of the scheme (its areas keep its name)" aria-label="Take the type out of the scheme (its areas keep its name)" onClick={() => setType(t.name, { remove: true })}><Trash2 size={11} /></button></td>
                    </tr>
                  );
                })}
                <tr>
                  <td colSpan={11}>
                    <span className="row">
                      <input value={newType} placeholder="New type (e.g. Exempt: shelter)" onChange={(e) => setNewType(e.target.value)}
                        onKeyDown={(e) => { if (e.key === 'Enter' && newType.trim()) { setType(newType.trim(), {}); setNewType(''); } }} />
                      <button type="button" className="btn small" disabled={!newType.trim()} onClick={() => { setType(newType.trim(), {}); setNewType(''); }}><Plus size={12} />Add type</button>
                    </span>
                  </td>
                </tr>
              </tbody>
            </table>
          )}
          {scheme && (
            <div className="area-totals">
              <dl className="fields">
                <dt>Counted</dt><dd>{area(scheme.totals.counted)}</dd>
                <dt>Exempt</dt><dd>{area(scheme.totals.exempt)}{scheme.totals.counted > 0 && scheme.totals.exempt > 0 ? ` (${(scheme.totals.exempt / scheme.totals.counted * 100).toFixed(1)} %)` : ''}</dd>
                <dt>Excluded</dt><dd>{area(scheme.totals.excluded)}</dd>
              </dl>
              <span className="eyebrow" title="Formulas of counted, exempt, excluded and total that must hold (exempt <= 0.3 * counted); the schedule and the legends say whether they do">Checks</span>
              {scheme.checks.map((c, i) => {
                const result = scheme.results[i];
                const save = (next: { name: string; formula: string }[]) => void execute('architecture.updateAreaScheme', { id: scheme.id, checks: next });
                return (
                  <div key={i} className="row">
                    <span title={result?.error ?? undefined}>{result?.holds === true ? '✓' : result?.holds === false ? '✗' : '?'}</span>
                    <input key={c.name} defaultValue={c.name} onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== c.name) save(scheme.checks.map((x, j) => (j === i ? { ...x, name: v } : x))); }} />
                    <input key={c.formula} className="mono" defaultValue={c.formula} onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== c.formula) save(scheme.checks.map((x, j) => (j === i ? { ...x, formula: v } : x))); }} />
                    <button type="button" className="icon mini" title="Remove the check" aria-label="Remove the check" onClick={() => save(scheme.checks.filter((_, j) => j !== i))}><Trash2 size={11} /></button>
                  </div>
                );
              })}
              <button type="button" className="btn small" onClick={() => void execute('architecture.updateAreaScheme', { id: scheme.id, checks: [...scheme.checks, { name: 'Exempt areas up to 30 % of the counted area', formula: 'exempt <= 0.3 * counted' }] })}><Plus size={12} />Add check</button>
            </div>
          )}
          {scheme && <AreaTargetsPanel s={s} scheme={scheme} />}
          {scheme && <AreaRolesGroupsPanel s={s} scheme={scheme} />}
          {scheme && (
            <div className="area-plans">
              <span className="eyebrow">Area plans</span>
              {plans.length === 0 && <p className="muted small">No area plan of this scheme yet.</p>}
              {plans.map((p) => (
                <button key={p.id} type="button" className="btn small" onClick={() => { openPlan(p.id, p.storeyId); close(); }}>{p.name}</button>
              ))}
            </div>
          )}
        </div>
        <footer className="dialog-foot">{error && <p className="error-text" role="alert">{error}</p>}
          {scheme && storey && <button type="button" className="btn" title="A plan of this storey showing this scheme's areas; then click inside the building to place one" onClick={() => void newPlan()}>New area plan</button>}
          {scheme && <button type="button" className="btn" title="A schedule of this scheme's areas with totals per storey, type and category, and its checks" onClick={() => void newSchedule()}>Area schedule</button>}
          {scheme && s.viewScheme === scheme.id && <button type="button" className="btn" title="Click where the legend goes on the area plan" onClick={() => { close(); activate(areaLegend); }}>Place a legend</button>}
          <span className="grow" />
          <button type="button" className="btn primary" onClick={close}>Done</button>
        </footer>
      </div>
    </div>
  );
}
