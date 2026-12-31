/**
 * The area schemes dialog's stage 3 (docs/plan-area-plans.md, forum topic 385 post 6): the face each role of wall is measured
 * to by the scheme's areas found By wall role (the wall holds the fact, the scheme the rule), and its groups: the buildings
 * on the ground storey, west to east, each renamed here, and groups of the user's own (a garage, a phase), with their
 * totals; formulas read them as Group.counted, Group.footprint.
 */

import { Plus, Trash2 } from 'lucide-react';
import { execute } from '../../engine/session';
import { areaText as area } from '../../engine/unitsStore';
import type { AreaGroup, AreaScheme, AreaSchemes, RoleFace } from './areas';

const ROLE_LABEL: Record<string, string> = { external: 'External', party: 'Party or boundary', internal: 'Internal', site: 'Site (fence, retaining wall)' };
const FACE_LABEL: Record<RoleFace, string> = { outside: 'Outside face', centre: 'Centreline', inside: 'Inside face', ignore: 'Ignored' };

export function AreaRolesGroupsPanel({ s, scheme }: { s: AreaSchemes; scheme: AreaScheme }) {
  const update = (patch: Record<string, unknown>) => void execute('architecture.updateAreaScheme', { id: scheme.id, ...patch });
  const groups: AreaGroup[] = scheme.groups ?? [];
  const saveGroups = (next: AreaGroup[]) => update({ groups: next });
  const totals = scheme.values.groups ?? [];
  const totalOf = (name: string) => totals.find((t) => t.name.toLowerCase() === name.toLowerCase());
  const named = (at: [number, number]) => groups.findIndex((g) => g.at && Math.abs(g.at[0] - at[0]) < 1e-6 && Math.abs(g.at[1] - at[1]) < 1e-6);
  const rename = (e: { name: string; derived: string; at: [number, number] }, to: string) => {
    const i = named(e.at);
    const rest = groups.filter((_, j) => j !== i);
    saveGroups(to && to !== e.derived ? [...rest, { name: to, label: to, at: e.at }] : rest);
  };
  const own = groups.filter((g) => !g.at);
  return (
    <div className="area-totals">
      <span className="eyebrow" title="The face an area found By wall role is measured to along each wall, by the wall's role (set on the wall or its type, else worked out from its place)">Walls by role</span>
      <div className="row">
        {(['external', 'party', 'internal', 'site'] as const).map((role) => (
          <label key={role}>{ROLE_LABEL[role]}
            <select value={scheme.wallFaces[role]} onChange={(e) => update({ faces: { [role]: e.target.value } })}>
              {s.roleFaces.map((f) => <option key={f} value={f}>{FACE_LABEL[f]}</option>)}
            </select>
          </label>
        ))}
      </div>

      <span className="eyebrow" title="Each building on the ground storey is a group (Building 1, Building 2… west to east); an area counts in the one it stands in, or in a group typed on it. Formulas read Group.counted, Group.footprint">Groups</span>
      {scheme.enclosures.length === 0 && own.length === 0 && <p className="muted small">No building on the ground storey yet.</p>}
      {scheme.enclosures.map((e) => {
        const t = totalOf(e.name);
        return (
          <div key={e.derived} className="row">
            <span className="muted small">{e.derived}</span>
            <input key={e.name} defaultValue={e.name === e.derived ? '' : e.name} placeholder={e.derived} title="Its name in the schedules and formulas (empty: its number)"
              onBlur={(x) => { const v = x.target.value.trim(); if (v !== (e.name === e.derived ? '' : e.name)) rename(e, v); }} />
            <span className="muted small"><span>Footprint</span> {area(e.area)}{t ? <> · <span>Counted</span> {area(t.counted)}</> : null}</span>
          </div>
        );
      })}
      {own.map((g) => {
        const t = totalOf(g.name);
        return (
          <div key={g.name} className="row">
            <input key={g.name} defaultValue={g.name} title="A group of your own: type it on an area to count it here"
              onBlur={(x) => { const v = x.target.value.trim(); if (v && v !== g.name) saveGroups(groups.map((y) => (y === g ? { ...y, name: v, label: v } : y))); }} />
            {t && <span className="muted small"><span>Counted</span> {area(t.counted)} · {t.areas} <span>areas</span></span>}
            <button type="button" className="icon mini" title="Remove the group (its areas keep its name)" aria-label="Remove the group (its areas keep its name)" onClick={() => saveGroups(groups.filter((y) => y !== g))}><Trash2 size={11} /></button>
          </div>
        );
      })}
      <button type="button" className="btn small" onClick={() => { let n = 'Group'; for (let i = 2; groups.some((g) => g.name.toLowerCase() === n.toLowerCase()); i++) n = `Group ${i}`; saveGroups([...groups, { name: n, label: n }]); }}><Plus size={12} />Add group</button>
    </div>
  );
}
