/**
 * The small form of a solid tool (Extrude, Revolve, Sweep, Loft) in the Parts editor, and of an existing body: the sketch picked from
 * a list, New / Join / Cut, the depth or angle as a value or `=formula`, the material, holes automatic by default. The rules are
 * in partsEditorModel.ts; this only holds the fields and sends `studio.addPartBody` / `studio.updatePartBody`.
 */

import { useMemo, useState } from 'react';
import { Check, X } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import {
  BODY_MODES, SOLID_OPS, addBodyArgs, axisChoices, blankBodyForm, bodyProblem, formFromBody, ownSketches, shapeIds, updateBodyArgs, type BodyForm, type BodyInfo, type SolidOp,
} from './partsEditorModel';
import type { PartTree, TreeSketch } from './partTreeModel';

/** An engine command; its refusal is the engine's own sentence, shown. */
async function send(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

const sketchName = (s: TreeSketch): string => s.name ?? s.id;

/** The fields of a body form. `edit` leaves out what an existing body cannot change (the tool, its sketch). */
export function BodyFields({ tree, form, set, edit, own }: { tree: PartTree; form: BodyForm; set: (patch: Partial<BodyForm>) => void; edit: boolean; own?: string }) {
  const sketches = ownSketches(tree);
  const sketch = sketches.find((s) => s.id === form.sketchId);
  const names = useMemo(() => tree.steps.map((s) => s.body?.name ?? s.label).filter((n) => !!n && n !== own), [tree.steps, own]);
  const materials = useSession((s) => s.nodes);
  const materialNames = useMemo(() => [...materials.values()].filter((n) => n.type === 'IfcMaterial').map((n) => n.name), [materials]);
  const others = sketches.filter((s) => s.id !== form.sketchId);
  const pathSketch = sketches.find((s) => s.id === form.pathSketch);
  return (
    <div className="part-form" data-testid="part-body-form" data-op={form.op}>
      {!edit && (
        <label><span className="muted small">Sketch</span>
          <select value={form.sketchId} data-field="body-sketch" aria-label={tr('Sketch')} onChange={(e) => set({ sketchId: e.target.value })}>
            {sketches.map((s) => <option key={s.id} value={s.id} data-no-i18n>{sketchName(s)}</option>)}
          </select>
        </label>
      )}
      <label><span className="muted small">Operation</span>
        <select value={form.mode} data-field="body-mode" aria-label={tr('Operation')} onChange={(e) => set({ mode: e.target.value as BodyForm['mode'] })}>
          {BODY_MODES.map((m) => <option key={m.mode} value={m.mode}>{m.label}</option>)}
        </select>
      </label>
      {form.mode !== 'new' && (
        <label><span className="muted small">{form.mode === 'cut' ? 'Cut from' : 'Join to'}</span>
          <select value={form.of} data-field="body-of" aria-label={tr('Target body')} onChange={(e) => set({ of: e.target.value })}>
            <option value="">{tr('The body before')}</option>
            {names.map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
          </select>
        </label>
      )}
      {form.op === 'extrude' && (
        <>
          <label><span className="muted small">Depth</span>
            <input value={form.depth} data-field="body-depth" aria-label={tr('Depth')} placeholder="1 m, =H" data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ depth: e.target.value })} />
          </label>
          <label className="row part-check"><input type="checkbox" checked={form.symmetric} data-field="body-symmetric" onChange={(e) => set({ symmetric: e.target.checked })} /><span>Both ways from the sketch</span></label>
        </>
      )}
      {form.op === 'revolve' && (
        <>
          <label><span className="muted small">Angle</span>
            <input value={form.angle} data-field="body-angle" aria-label={tr('Angle')} placeholder="360, =A" data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ angle: e.target.value })} />
          </label>
          <label><span className="muted small">Axis</span>
            <select value={form.axis} data-field="body-axis" aria-label={tr('Axis')} onChange={(e) => set({ axis: e.target.value })}>
              {axisChoices(sketch).map((a) => <option key={a.value} value={a.value} {...(a.plain ? { 'data-no-i18n': true } : {})}>{a.label}</option>)}
            </select>
          </label>
        </>
      )}
      {form.op === 'sweep' && (
        <>
          <label><span className="muted small">Path</span>
            <select value={form.pathSketch} data-field="body-path" aria-label={tr('Path')} onChange={(e) => set({ pathSketch: e.target.value, pathShape: '' })}>
              <option value="">{tr('Pick a sketch')}</option>
              {others.map((s) => <option key={s.id} value={s.id} data-no-i18n>{sketchName(s)}</option>)}
            </select>
          </label>
          {shapeIds(pathSketch).length > 1 && (
            <label><span className="muted small">Path line</span>
              <select value={form.pathShape} data-field="body-path-shape" aria-label={tr('Path line')} onChange={(e) => set({ pathShape: e.target.value })}>
                <option value="">{tr('The whole sketch')}</option>
                {shapeIds(pathSketch).map((id) => <option key={id} value={id} data-no-i18n>{id}</option>)}
              </select>
            </label>
          )}
        </>
      )}
      {form.op === 'loft' && (
        <fieldset className="part-profiles" data-field="body-profiles">
          <legend className="muted small">Through, after the first sketch</legend>
          {!others.length && <p className="muted small">Draw another sketch to loft through.</p>}
          {others.map((s) => (
            <label key={s.id} className="row part-check"><input type="checkbox" checked={form.profiles.includes(s.id)}
              onChange={(e) => set({ profiles: e.target.checked ? [...form.profiles, s.id] : form.profiles.filter((p) => p !== s.id) })} /><span data-no-i18n>{sketchName(s)}</span></label>
          ))}
        </fieldset>
      )}
      <label className="row part-check" title={tr('Every closed outline inside the sketch\'s own is a hole, also one drawn later')}><input type="checkbox" checked={form.holes} data-field="body-holes" onChange={(e) => set({ holes: e.target.checked })} /><span>Holes from inner outlines</span></label>
      <label><span className="muted small">Material</span>
        <input value={form.material} list="part-materials" data-field="body-material" aria-label={tr('Material')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ material: e.target.value })} />
        <datalist id="part-materials">{materialNames.map((m) => <option key={m} value={m} />)}</datalist>
      </label>
      {edit && (
        <label><span className="muted small">Name</span>
          <input value={form.name} data-field="body-name" aria-label={tr('Name')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ name: e.target.value })} />
        </label>
      )}
    </div>
  );
}

/** A solid tool's form: opens on the tool picked, adds the body. */
export function AddBodyForm({ tree, op, onDone }: { tree: PartTree; op: SolidOp; onDone: () => void }) {
  const sketches = ownSketches(tree);
  const [form, setForm] = useState<BodyForm>(() => blankBodyForm(op, sketches));
  const f = { ...form, op };
  const title = SOLID_OPS.find((o) => o.op === op)!.label;
  const problem = bodyProblem(f, sketches, parseLength);
  const add = async () => {
    const r = addBodyArgs(tree.id, f, sketches, parseLength);
    if ('problem' in r) { notify(r.problem); return; }
    if (await send('studio.addPartBody', r.args)) onDone();
  };
  return (
    <div className="part-solid-form" data-testid="part-solid-form">
      <div className="row between"><b>{title}</b><button type="button" className="icon mini" aria-label="Close" title="Close" onClick={onDone}><X size={12} /></button></div>
      {!sketches.length ? <p className="muted small">Draw a sketch first: a solid is made from one of the part's own sketches.</p> : (
        <>
          <BodyFields tree={tree} form={f} set={(p) => setForm((x) => ({ ...x, ...p }))} edit={false} />
          {problem && <p className="muted small" data-testid="part-form-problem">{problem}</p>}
          <div className="row"><button type="button" className="btn small primary" data-testid="part-solid-add" onClick={() => void add()}><Check size={12} />Add</button></div>
        </>
      )}
    </div>
  );
}

/** An existing body's form, under its row in the browser: the same fields, Apply sends what changed in one command. */
export function EditBodyForm({ tree, body, sketch, name, onDone }: { tree: PartTree; body: BodyInfo; sketch: TreeSketch | null; name: string; onDone: () => void }) {
  const [form, setForm] = useState<BodyForm>(() => formFromBody({ ...body, name: body.name ?? name }, sketch?.id ?? '', lengthText));
  const apply = async () => {
    const r = updateBodyArgs(tree.id, { ...body, name: body.name ?? name }, form, parseLength);
    if (r == null) { onDone(); return; }
    if ('problem' in r) { notify(r.problem); return; }
    if (await send('studio.updatePartBody', r.args)) onDone();
  };
  return (
    <div className="part-solid-form inline" data-testid="part-body-edit" data-part-body={name}>
      <BodyFields tree={tree} form={form} set={(p) => setForm((x) => ({ ...x, ...p }))} edit own={name} />
      <div className="row"><button type="button" className="btn small primary" data-testid="part-body-apply" onClick={() => void apply()}><Check size={12} />Apply</button><button type="button" className="btn small" onClick={onDone}>Cancel</button></div>
    </div>
  );
}
