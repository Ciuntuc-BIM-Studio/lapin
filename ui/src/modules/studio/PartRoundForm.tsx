/**
 * Round bodies in the Parts editor (the Christmas model's gap 3): the Sphere and Torus tools' form (radius, a torus' tube and axis,
 * the centre, how it joins the bodies before it, its material) and a round body's own form under its row. The numbers may be
 * formulas of the part's parameters (=R). The rules are in roundBodyModel.ts; this holds the fields and sends
 * `studio.addPartPrimitive` and `studio.updatePartBody`.
 */

import { useState } from 'react';
import { Check, X } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import { BODY_MODES, type BodyInfo, type BodyMode } from './partsEditorModel';
import type { PartTree } from './partTreeModel';
import { blankRound, roundAddArgs, roundEditOf, roundUpdateArgs, type RoundForm, type RoundShape } from './roundBodyModel';

async function send(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

function Fields({ form, set, names }: { form: RoundForm; set: (p: Partial<RoundForm>) => void; names: string[] }) {
  const text = (key: keyof RoundForm, label: string, placeholder: string) => (
    <label key={key}><span className="muted small">{label}</span>
      <input value={String(form[key] ?? '')} data-field={`round-${key}`} aria-label={tr(label)} placeholder={placeholder} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ [key]: e.target.value } as Partial<RoundForm>)} />
    </label>
  );
  return (
    <div className="part-form">
      {text('radius', form.shape === 'torus' ? 'Ring radius' : 'Radius', '20 mm, =R')}
      {form.shape === 'torus' && text('tube', 'Tube radius', '5 mm, =T')}
      {form.shape === 'torus' && (
        <label><span className="muted small">Axis</span>
          <select value={form.axis} data-field="round-axis" aria-label={tr('Axis')} onChange={(e) => set({ axis: e.target.value as RoundForm['axis'] })}>
            <option value="z">{tr('Upright (z): lying flat')}</option><option value="x">x</option><option value="y">y</option>
          </select>
        </label>
      )}
      {text('x', 'Centre x', '0')}{text('y', 'Centre y', '0')}{text('z', 'Centre z', '0')}
      <label><span className="muted small">Operation</span>
        <select value={form.mode} data-field="round-mode" aria-label={tr('Operation')} onChange={(e) => set({ mode: e.target.value as BodyMode })}>
          {BODY_MODES.filter((m) => m.mode !== 'driving').map((m) => <option key={m.mode} value={m.mode}>{m.label}</option>)}
        </select>
      </label>
      {(form.mode === 'join' || form.mode === 'cut' || form.mode === 'intersect') && (
        <label><span className="muted small">{form.mode === 'cut' ? 'Cut from' : 'Join to'}</span>
          <select value={form.of} data-field="round-of" aria-label={tr('Target body')} onChange={(e) => set({ of: e.target.value })}>
            <option value="">{tr('The body before')}</option>
            {names.map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
          </select>
        </label>
      )}
      {text('material', 'Material', '')}
    </div>
  );
}

/** The Sphere or Torus tool: a round body added to the part. */
export function AddRoundForm({ tree, shape, onDone }: { tree: PartTree; shape: RoundShape; onDone: () => void }) {
  const [form, setForm] = useState<RoundForm>(() => blankRound(shape, lengthText));
  const set = (p: Partial<RoundForm>) => setForm((f) => ({ ...f, ...p }));
  const names = tree.steps.map((s) => s.body?.name ?? s.label).filter(Boolean) as string[];
  const add = async () => {
    const r = roundAddArgs(tree.id, form, parseLength);
    if ('problem' in r) { notify(r.problem); return; }
    if (await send('studio.addPartPrimitive', r.args)) onDone();
  };
  return (
    <div className="part-solid-form" data-testid="part-round-form" data-round-shape={shape}>
      <div className="row between"><b>{shape === 'sphere' ? 'Sphere' : 'Torus'}</b><button type="button" className="icon mini" aria-label="Close" title="Close" onClick={onDone}><X size={12} /></button></div>
      <p className="muted small">{shape === 'sphere' ? 'A ball round its centre, as fine as any curve of the model.' : 'A ring round its centre: its tube runs at the ring radius, as thick as the tube radius each way.'}</p>
      <Fields form={form} set={set} names={names} />
      <div className="row"><button type="button" className="btn small primary" data-testid="part-round-add" onClick={() => void add()}><Check size={12} />Add</button></div>
    </div>
  );
}

/** A round body's form under its row: Apply sends what changed. */
export function EditRoundForm({ tree, body, name, onDone }: { tree: PartTree; body: BodyInfo; name: string; onDone: () => void }) {
  const [was] = useState<RoundForm>(() => roundEditOf(body, lengthText));
  const [form, setForm] = useState<RoundForm>(was);
  const set = (p: Partial<RoundForm>) => setForm((f) => ({ ...f, ...p }));
  const names = tree.steps.map((s) => s.body?.name ?? s.label).filter((n) => !!n && n !== name) as string[];
  const apply = async () => {
    const u = roundUpdateArgs(tree.id, name, was, form, parseLength);
    if (u && 'problem' in u) { notify(u.problem); return; }
    if (!u || await send('studio.updatePartBody', u.args)) onDone();
  };
  return (
    <div className="part-solid-form inline" data-testid="part-round-edit" data-part-body={name}>
      <Fields form={form} set={set} names={names} />
      <div className="row"><button type="button" className="btn small primary" onClick={() => void apply()}><Check size={12} />Apply</button></div>
    </div>
  );
}
