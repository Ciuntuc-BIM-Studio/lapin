/**
 * Free-form bodies in the Parts editor (docs/plan-part-shapes.md §3): the Free form tool's form (a box, a cylinder, a plane or a
 * SubD solid of the model, sized by values or by the part's parameters) and an existing body's form (name, operation, material,
 * offset, thickness, width, depth, height). The rules are in partsEditorModel.ts; this holds the fields and sends
 * `studio.addPartSubD`, `studio.updatePartBody` and `studio.partSubDSize`. Shaping the cage itself is subdStore's mode.
 */

import { useEffect, useMemo, useState } from 'react';
import { Check, X } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import {
  BODY_MODES, FREE_STARTS, blankFreeForm, freeArgs, freeEditOf, freeSizeArgs, freeSizeText, freeSizes, freeUpdateArgs, type BodyInfo, type FreeEdit, type FreeForm, type FreeStart,
} from './partsEditorModel';
import type { PartTree } from './partTreeModel';
import type { Cage } from './subdModel';
import { enterPartCage } from './subdStore';

/** An engine command; its refusal is the engine's own sentence, shown. */
async function send(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

const SIZES = [['Width', 'width'], ['Depth', 'depth'], ['Height', 'height']] as const;

function Sizes({ values, set, skip, hint }: { values: string[]; set: (i: number, v: string) => void; skip?: number; hint?: string }) {
  return (
    <>
      {SIZES.map(([label, key], i) => i === skip ? null : (
        <label key={key} title={hint ? tr(hint) : undefined}><span className="muted small">{label}</span>
          <input value={values[i]} data-field={`free-${key}`} aria-label={tr(label)} placeholder="1 m, =W" data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set(i, e.target.value)} />
        </label>
      ))}
    </>
  );
}

function Material({ value, set }: { value: string; set: (v: string) => void }) {
  const nodes = useSession((s) => s.nodes);
  const names = useMemo(() => [...nodes.values()].filter((n) => n.type === 'IfcMaterial').map((n) => n.name), [nodes]);
  return (
    <label><span className="muted small">Material</span>
      <input value={value} list="part-materials" data-field="free-material" aria-label={tr('Material')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set(e.target.value)} />
      <datalist id="part-materials">{names.map((m) => <option key={m} value={m} />)}</datalist>
    </label>
  );
}

/** The Free form tool: where the body starts, how big, how it joins the others; Add shapes its cage straight away. */
export function AddFreeForm({ tree, onDone }: { tree: PartTree; onDone: () => void }) {
  const nodes = useSession((s) => s.nodes);
  const solids = useMemo(() => [...nodes.values()].filter((n) => n.props.operation === 'subd'), [nodes]);
  const [form, setForm] = useState<FreeForm>(() => blankFreeForm(tree.params, solids));
  const set = (patch: Partial<FreeForm>) => setForm((f) => ({ ...f, ...patch }));
  const names = tree.steps.map((s) => s.body?.name ?? s.label).filter(Boolean);
  const start = (v: FreeStart) => set({ start: v, ...freeSizes(v, tree.params), sourceId: form.sourceId || solids[0]?.id || '' });
  const add = async () => {
    const r = freeArgs(tree.id, form, parseLength);
    if ('problem' in r) { notify(r.problem); return; }
    const made = await execute('studio.addPartSubD', r.args) as { name?: string } | null;
    if (made === null) { const e = useSession.getState().error; if (e) notify(e); return; }
    onDone();
    if (made?.name) await enterPartCage(tree.id, made.name);
  };
  return (
    <div className="part-solid-form" data-testid="part-free-form">
      <div className="row between"><b>Free form</b><button type="button" className="icon mini" aria-label="Close" title="Close" onClick={onDone}><X size={12} /></button></div>
      <p className="muted small">A body you shape by pulling the points of its cage, like clay. It follows the part's width, depth and height.</p>
      <div className="part-form">
        <label><span className="muted small">Start from</span>
          <select value={form.start} data-field="free-start" aria-label={tr('Start from')} onChange={(e) => start(e.target.value as FreeStart)}>
            {FREE_STARTS.map((s) => <option key={s.start} value={s.start}>{s.label}</option>)}
          </select>
        </label>
        {form.start === 'solid' && (
          <label><span className="muted small">Solid</span>
            <select value={form.sourceId} data-field="free-source" aria-label={tr('Solid')} onChange={(e) => set({ sourceId: e.target.value })}>
              {!solids.length && <option value="">{tr('No SubD solid in the model')}</option>}
              {solids.map((n) => <option key={n.id} value={n.id} data-no-i18n>{n.name}</option>)}
            </select>
          </label>
        )}
        <Sizes values={[form.width, form.depth, form.height]} skip={form.start === 'plane' ? 2 : undefined}
          set={(i, v) => set(([{ width: v }, { depth: v }, { height: v }] as Partial<FreeForm>[])[i]!)} hint={form.start === 'solid' ? 'Empty: the solid\'s own size' : 'A length, or =formula of the parameters (=W)'} />
        {form.start === 'plane' && (
          <label title={tr('A plane is a surface: its thickness makes it a body')}><span className="muted small">Thickness</span>
            <input value={form.thickness} data-field="free-thickness" aria-label={tr('Thickness')} placeholder="20 mm" data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ thickness: e.target.value })} />
          </label>
        )}
        <label><span className="muted small">Operation</span>
          <select value={form.mode} data-field="free-mode" aria-label={tr('Operation')} onChange={(e) => set({ mode: e.target.value as FreeForm['mode'] })}>
            {BODY_MODES.map((m) => <option key={m.mode} value={m.mode}>{m.label}</option>)}
          </select>
        </label>
        {form.mode !== 'new' && (
          <label><span className="muted small">{form.mode === 'cut' ? 'Cut from' : 'Join to'}</span>
            <select value={form.of} data-field="free-of" aria-label={tr('Target body')} onChange={(e) => set({ of: e.target.value })}>
              <option value="">{tr('The body before')}</option>
              {names.map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
            </select>
          </label>
        )}
      </div>
      <div className="row"><button type="button" className="btn small primary" data-testid="part-free-add" disabled={form.start === 'solid' && !form.sourceId} onClick={() => void add()}><Check size={12} />Add and shape</button></div>
    </div>
  );
}

/** A free-form body's form under its row: its fields and size, Apply sends what changed. */
export function FreeBodyForm({ tree, body, name, onDone }: { tree: PartTree; body: BodyInfo; name: string; onDone: () => void }) {
  const was = useMemo(() => freeEditOf({ ...body, name: body.name ?? name }, name, lengthText), [body, name]);
  const [form, setForm] = useState<FreeEdit>(was);
  const [sizes, setSizes] = useState<{ was: string[]; typed: string[] } | null>(null);
  useEffect(() => {
    let on = true;
    void query<Cage>('studio.subdCage', { id: tree.id, body: name }).then((c) => {
      if (!on || !c) return;
      const texts = [0, 1, 2].map((i) => freeSizeText(c.size, c.stretch, i, lengthText));
      setSizes({ was: texts, typed: texts });
    });
    return () => { on = false; };
  }, [tree.id, name]);
  const set = (patch: Partial<FreeEdit>) => setForm((f) => ({ ...f, ...patch }));
  const names = tree.steps.map((s) => s.body?.name ?? s.label).filter((n) => !!n && n !== name);
  const apply = async () => {
    const u = freeUpdateArgs(tree.id, { ...body, name }, was, form, parseLength);
    if (u && 'problem' in u) { notify(u.problem); return; }
    const z = sizes ? freeSizeArgs(tree.id, name, sizes.was, sizes.typed, parseLength) : null;
    if (z && 'problem' in z) { notify(z.problem); return; }
    if (u && !(await send('studio.updatePartBody', u.args))) return;
    // A rename changes the name the size is asked by.
    if (z && !(await send('studio.partSubDSize', { ...z.args, body: form.name.trim() || name }))) return;
    onDone();
  };
  return (
    <div className="part-solid-form inline" data-testid="part-free-edit" data-part-body={name}>
      <div className="part-form">
        <Sizes values={sizes?.typed ?? ['', '', '']} set={(i, v) => setSizes((s) => (s ? { ...s, typed: s.typed.map((t, j) => (j === i ? v : t)) } : s))} hint="A length, or =formula of the parameters (=W): the body follows it" />
        <label><span className="muted small">Operation</span>
          <select value={form.mode} data-field="free-mode" aria-label={tr('Operation')} onChange={(e) => set({ mode: e.target.value as FreeEdit['mode'] })}>
            {BODY_MODES.map((m) => <option key={m.mode} value={m.mode}>{m.label}</option>)}
          </select>
        </label>
        {form.mode !== 'new' && (
          <label><span className="muted small">{form.mode === 'cut' ? 'Cut from' : 'Join to'}</span>
            <select value={form.of} data-field="free-of" aria-label={tr('Target body')} onChange={(e) => set({ of: e.target.value })}>
              <option value="">{tr('The body before')}</option>
              {names.map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
            </select>
          </label>
        )}
        <Material value={form.material} set={(material) => set({ material })} />
        <label title={tr('An open surface needs a thickness to be a body')}><span className="muted small">Thickness</span>
          <input value={form.thickness} data-field="free-thickness" aria-label={tr('Thickness')} placeholder="20 mm, =T" data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ thickness: e.target.value })} />
        </label>
        <fieldset className="part-profiles">
          <legend className="muted small">Offset in the part</legend>
          <div className="part-points-row three">
            {['X', 'Y', 'Z'].map((a, i) => (
              <input key={a} value={form.offset[i]} data-field={`free-offset-${a.toLowerCase()}`} aria-label={`${tr('Offset')} ${a}`} placeholder={`${a} 0`} data-no-i18n onKeyDown={(e) => e.stopPropagation()}
                onChange={(e) => set({ offset: form.offset.map((c, j) => (j === i ? e.target.value : c)) })} />
            ))}
          </div>
        </fieldset>
        <label><span className="muted small">Name</span>
          <input value={form.name} data-field="free-name" aria-label={tr('Name')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ name: e.target.value })} />
        </label>
      </div>
      <div className="row"><button type="button" className="btn small primary" data-testid="part-free-apply" onClick={() => void apply()}><Check size={12} />Apply</button><button type="button" className="btn small" onClick={onDone}>Cancel</button></div>
    </div>
  );
}
