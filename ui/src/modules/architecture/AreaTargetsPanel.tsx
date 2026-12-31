/**
 * The area schemes dialog's targets (docs/plan-area-plans.md stage 2, forum topic 385, decision 1205): nothing hard-coded, the
 * scheme's formulas decide. Its site (an area typed, or a parcel's, which it follows), its coefficients (max FAR, the exempt
 * cap, max coverage), a cap on one status (the pool, and what goes over it, the overflow), totals of its own and targets
 * (allowed and used, both formulas: what is left and whether it is met), worked out by the engine on every change, before any
 * area exists.
 */

import type { ReactNode } from 'react';
import { Plus, Trash2 } from 'lucide-react';
import { execute } from '../../engine/session';
import { NumberField } from '../../shell/cells';
import { areaText as area } from '../../engine/unitsStore';
import type { AreaCategory, AreaScheme, AreaSchemes } from './areas';

const NAMES_HELP = 'Names a formula reads: counted, exempt, excluded, total, areas, type.Name (a type\'s total: type.Exempt_stair), site, footprint, the coefficients, the totals and the targets by their names (target.used, target.remaining), and with a cap pool, overflow and within. A formula may be written plain or as {= …}.';

type Row = Record<string, string | number>;

/** A list of named rows edited in place: each field committed on blur, one change one undo step. */
function Rows<T extends Row>(props: {
  rows: T[]; fields: { key: keyof T & string; label: string; mono?: boolean; number?: boolean }[];
  shown?: (row: T, i: number) => ReactNode; save: (rows: T[]) => void; fresh: () => T; add: string; remove: string;
}) {
  const { rows, fields, shown, save, fresh, add, remove } = props;
  return (
    <>
      {rows.map((r, i) => (
        <div key={i} className="row">
          {fields.map((f) => f.number
            ? <NumberField key={f.key} className="narrow" title={f.label} value={Number(r[f.key])} onCommit={(v) => { if (v != null && v !== r[f.key]) save(rows.map((x, j) => (j === i ? { ...x, [f.key]: v } : x))); }} />
            : <input key={f.key + String(r[f.key])} className={f.mono ? 'mono' : undefined} title={f.label} placeholder={f.label} defaultValue={String(r[f.key] ?? '')}
                onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== r[f.key]) save(rows.map((x, j) => (j === i ? { ...x, [f.key]: v } : x))); }} />)}
          {shown?.(r, i)}
          <button type="button" className="icon mini" title={remove} aria-label={remove} onClick={() => save(rows.filter((_, j) => j !== i))}><Trash2 size={11} /></button>
        </div>
      ))}
      <button type="button" className="btn small" onClick={() => save([...rows, fresh()])}><Plus size={12} />{add}</button>
    </>
  );
}

function freeName(base: string, scheme: AreaScheme) {
  const taken = new Set([...(scheme.coefficients ?? []), ...(scheme.ownTotals ?? []), ...(scheme.targets ?? [])].map((x) => x.name.toLowerCase()));
  let n = base;
  for (let i = 2; taken.has(n.toLowerCase()); i++) n = `${base}${i}`;
  return n;
}

export function AreaTargetsPanel({ s, scheme }: { s: AreaSchemes; scheme: AreaScheme }) {
  const update = (patch: Record<string, unknown>) => void execute('architecture.updateAreaScheme', { id: scheme.id, ...patch });
  const v = scheme.values;
  const parcel = scheme.site?.parcel ?? '';
  const valueOf = (x: number | null | undefined) => (x == null ? '?' : area(x));
  return (
    <div className="area-totals" title={NAMES_HELP}>
      <span className="eyebrow" title="The site the targets are worked out from: an area typed, or a parcel's (the scheme follows the parcel)">Site and targets</span>
      <div className="row">
        <label>Site area
          <select value={parcel} onChange={(e) => update({ site: { area: scheme.site?.area ?? 0, ...(e.target.value ? { parcel: e.target.value } : {}) } })}>
            <option value="">Typed</option>
            {s.parcels.map((p) => <option key={p.id} value={p.id}>{p.name} ({area(p.area)})</option>)}
          </select>
        </label>
        {!parcel && <NumberField className="narrow" title="The site's area typed (m²)" min={0} value={scheme.site?.area ?? 0} onCommit={(x) => { if (x != null) update({ site: { area: x } }); }} />}
        <span className="muted small">{area(v.site)}</span>
        <span className="muted small" title="The areas of the types marked Footprint, else the outline of the walls on the ground storey"><span>Footprint</span> {area(v.footprint)} <span>{v.footprintSource === 'areas' ? 'from the footprint areas' : v.footprintSource === 'walls' ? 'from the walls on the ground storey' : 'no walls yet'}</span></span>
      </div>

      <span className="eyebrow" title="Values of your own the formulas read by their names: max FAR, the exempt cap, max site coverage">Coefficients</span>
      <Rows rows={scheme.coefficients ?? []} fields={[{ key: 'name', label: 'Name', mono: true }, { key: 'label', label: 'Label' }, { key: 'value', label: 'Value', number: true }]}
        save={(rows) => update({ coefficients: rows })} fresh={() => ({ name: freeName('k', scheme), label: 'Coefficient', value: 1 })} add="Add coefficient" remove="Remove the coefficient" />

      <span className="eyebrow" title="A cap on one status: what it holds up to the pool (a formula) is within it, what goes over is the overflow, which a total can count elsewhere">Cap</span>
      <div className="row">
        <select value={scheme.cap?.category ?? ''} onChange={(e) => update({ cap: e.target.value ? { category: e.target.value as AreaCategory, formula: scheme.cap?.formula ?? '0.3 * counted' } : null })}>
          <option value="">No cap</option>
          {s.categories.map((c) => <option key={c} value={c}>{c === 'counted' ? 'Counted' : c === 'exempt' ? 'Exempt' : 'Excluded'}</option>)}
        </select>
        {scheme.cap && <input key={scheme.cap.formula} className="mono" title="The pool: a formula" defaultValue={scheme.cap.formula}
          onBlur={(e) => { const f = e.target.value.trim(); if (f && f !== scheme.cap?.formula) update({ cap: { category: scheme.cap!.category, formula: f } }); }} />}
        {scheme.cap && <span className="muted small"><span>Pool</span> {valueOf(v.pool)} · <span>Overflow</span> {valueOf(v.overflow)}</span>}
      </div>

      <span className="eyebrow" title="Totals of the scheme's own, formulas over the statuses, the types and the rest (the FAR area: counted + overflow)">Totals</span>
      <Rows rows={scheme.ownTotals ?? []} fields={[{ key: 'name', label: 'Name', mono: true }, { key: 'label', label: 'Label' }, { key: 'formula', label: 'Formula', mono: true }]}
        shown={(r) => { const x = v.totals.find((t) => t.name === r.name); return <span className="muted small" title={x?.error ?? undefined}>{valueOf(x?.value)}</span>; }}
        save={(rows) => update({ totals: rows })} fresh={() => ({ name: freeName('t', scheme), label: 'Total', formula: 'counted' })} add="Add total" remove="Remove the total" />

      <span className="eyebrow" title="What is allowed and what is used, both formulas; the schedule and the legend show allowed, used, remaining and OK / NOT MET">Targets</span>
      <Rows rows={scheme.targets ?? []} fields={[{ key: 'name', label: 'Name', mono: true }, { key: 'label', label: 'Label' }, { key: 'allowed', label: 'Allowed', mono: true }, { key: 'used', label: 'Used', mono: true }]}
        shown={(r) => {
          const x = v.targets.find((t) => t.name === r.name);
          return <span className="muted small" title={x?.error ?? undefined}>{x?.holds === true ? '✓' : x?.holds === false ? '✗' : '?'} {valueOf(x?.used)} / {valueOf(x?.allowed)} ({valueOf(x?.remaining)})</span>;
        }}
        save={(rows) => update({ targets: rows })} fresh={() => ({ name: freeName('target', scheme), label: 'Target', allowed: 'site', used: 'counted' })} add="Add target" remove="Remove the target" />
    </div>
  );
}
