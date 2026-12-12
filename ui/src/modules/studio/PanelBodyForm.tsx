/**
 * A panel's form under its row in the Parts editor's browser (decision 3183, docs/plan-studio-furniture-panels.md §3): its thickness,
 * how it stands on its face, its shift, the panels it stops at (the joint: untick it here and tick it on the other to flip it), its
 * six insets, material, name and Active. Apply sends what changed in one `studio.updatePartBody`; the rules are in panels.ts.
 */

import { useMemo, useState } from 'react';
import { Check } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import type { PartTree } from './partTreeModel';
import { PANEL_ALIGNS, PANEL_SIDES, SIDE_LABEL, mitreRequest, otherPanels, panelForm, panelUpdate, type PanelForm, type PanelInfo } from './panels';

export function EditPanelForm({ tree, body, name, onDone }: { tree: PartTree; body: PanelInfo; name: string; onDone: () => void }) {
  const was = useMemo(() => panelForm({ ...body, name: body.name ?? name }, lengthText), [body, name]);
  const [form, setForm] = useState<PanelForm>(was);
  const set = (p: Partial<PanelForm>) => setForm((x) => ({ ...x, ...p }));
  const panels = otherPanels(tree.steps.map((s) => ({ name: s.body?.name ?? s.label, op: s.body?.op })), name);
  const apply = async () => {
    const r = panelUpdate(tree.id, name, was, form, parseLength);
    if (r == null) { onDone(); return; }
    if ('problem' in r) { notify(r.problem); return; }
    const done = await execute('studio.updatePartBody', r.args);
    if (done === null) { const e = useSession.getState().error; if (e) notify(e); return; }
    onDone();
  };
  // A mitre is kept on both panels at once (decision 3187): a step of its own, the form closed so the browser shows it.
  const mitre = async (other: string, on: boolean) => {
    const done = await execute('studio.partPanelJoint', mitreRequest(tree.id, name, other, on));
    if (done === null) { const e = useSession.getState().error; if (e) { notify(e); return; } }
    onDone();
  };
  const field = (label: string, key: 'thickness' | 'shift', placeholder: string, hint: string) => (
    <label title={tr(hint)}><span className="muted small">{label}</span>
      <input value={form[key]} data-field={`panel-${key}`} aria-label={tr(label)} placeholder={placeholder} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ [key]: e.target.value })} />
    </label>
  );
  return (
    <div className="part-solid-form inline" data-testid="part-panel-edit" data-part-body={name}>
      <div className="part-form">
        {field('Thickness', 'thickness', '18 mm, =T', 'The panel\'s thickness: a length or =formula of the part\'s parameters')}
        <label><span className="muted small">Stands</span>
          <select value={form.align} data-field="panel-align" aria-label={tr('Stands')} onChange={(e) => set({ align: e.target.value })}>
            {PANEL_ALIGNS.map((a) => <option key={a.value} value={a.value}>{a.label}</option>)}
          </select>
        </label>
        {field('Shift', 'shift', '0, 10 mm, =W/2', 'How far in from its face the panel stands (out when negative)')}
        <fieldset className="part-profiles" data-field="panel-limits">
          <legend className="muted small">Stops at</legend>
          {!panels.length && <p className="muted small">No other panel yet.</p>}
          {panels.map((p) => (
            <label key={p} className="row part-check"><input type="checkbox" checked={form.limits.includes(p)} data-panel-limit={p}
              onChange={(e) => set({ limits: e.target.checked ? [...form.limits, p] : form.limits.filter((x) => x !== p) })} /><span data-no-i18n>{p}</span></label>
          ))}
        </fieldset>
        <fieldset className="part-profiles" data-field="panel-mitres" title={tr('Both panels cut on the plane halfway between them, at any angle; set at once on both')}>
          <legend className="muted small">Mitre with</legend>
          {!panels.length && <p className="muted small">No other panel yet.</p>}
          {panels.map((p) => (
            <label key={p} className="row part-check"><input type="checkbox" checked={(body.mitres ?? []).includes(p)} data-panel-mitre={p}
              onChange={(e) => void mitre(p, e.target.checked)} /><span data-no-i18n>{p}</span></label>
          ))}
        </fieldset>
        <fieldset className="part-profiles" data-field="panel-insets">
          <legend className="muted small">Edges set in</legend>
          {PANEL_SIDES.map((s) => (
            <label key={s} title={tr('How far this edge is set in from where it would be (out when negative): a length or =formula')}><span className="muted small">{SIDE_LABEL[s]}</span>
              <input value={form.insets[s]} data-field={`panel-inset-${s}`} aria-label={tr(SIDE_LABEL[s])} placeholder="0" data-no-i18n onKeyDown={(e) => e.stopPropagation()}
                onChange={(e) => set({ insets: { ...form.insets, [s]: e.target.value } })} />
            </label>
          ))}
        </fieldset>
        <label title={tr('The edge of the panel its grain runs along; the part list measures its length along it')}><span className="muted small">Grain along</span>
          <select value={form.grainEdge} data-field="panel-grain-edge" aria-label={tr('Grain along')} onChange={(e) => set({ grainEdge: e.target.value })}>
            <option value="">{tr('Its grain setting')}</option>
            {PANEL_SIDES.map((s) => <option key={s} value={s}>{tr(`${SIDE_LABEL[s]} edge`)}</option>)}
          </select>
        </label>
        <label><span className="muted small">Material</span>
          <input value={form.material} list="part-materials" data-field="panel-material" aria-label={tr('Material')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ material: e.target.value })} />
        </label>
        <label className="row part-check" title={tr('Switched off, the panel is left out of the part, its lists and IFC')}><input type="checkbox" checked={form.active} data-field="panel-active" onChange={(e) => set({ active: e.target.checked })} /><span>Active</span></label>
        {form.active && (
          <label title={tr('Made only when this formula holds (empty: always)')}><span className="muted small">Made when</span>
            <input value={form.when} data-field="panel-when" aria-label={tr('Made when')} placeholder="HasShelf" data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ when: e.target.value })} />
          </label>
        )}
        <label><span className="muted small">Name</span>
          <input value={form.name} data-field="panel-name" aria-label={tr('Name')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ name: e.target.value })} />
        </label>
      </div>
      <div className="row"><button type="button" className="btn small primary" data-testid="panel-apply" onClick={() => void apply()}><Check size={12} />Apply</button><button type="button" className="btn small" onClick={onDone}>Cancel</button></div>
    </div>
  );
}
