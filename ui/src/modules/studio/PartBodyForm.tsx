/**
 * The small form of a solid tool (Extrude, Revolve, Sweep, Loft) in the Parts editor, and of an existing body: the sketch picked from
 * a list, New / Join / Cut, the depth or angle as a value or `=formula`, the material, holes automatic by default. The rules are
 * in partsEditorModel.ts; this only holds the fields and sends `studio.addPartBody` / `studio.updatePartBody`.
 */

import { useMemo, useState } from 'react';
import { Check, Plus, X } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import {
  BODY_MODES, NEW_PATH_POINTS, SOLID_OPS, addBodyArgs, modeTakesBody, axisChoices, blankBodyForm, bodyProblem, formFromBody, moreHolds, ownSketches, shapeIds, updateBodyArgs, type BodyForm, type BodyInfo, type LoftMatch, type SolidOp,
} from './partsEditorModel';
import type { PartTree, TreeSketch } from './partTreeModel';
import { GRAIN_CHOICES, partTypes } from './boardModel';

/** An engine command; its refusal is the engine's own sentence, shown. */
async function send(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

const sketchName = (s: TreeSketch): string => s.name ?? s.id;

/** A number field of the form: a value or `=formula`. */
function Num({ label, value, field, placeholder, hint, onChange }: { label: string; value: string; field: string; placeholder: string; hint?: string; onChange: (v: string) => void }) {
  return (
    <label title={hint ? tr(hint) : undefined}><span className="muted small">{label}</span>
      <input value={value} data-field={field} aria-label={tr(label)} placeholder={placeholder} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => onChange(e.target.value)} />
    </label>
  );
}

/** A sweep's path in space: rows of X, Y, Z (values or formulas of the parameters), the corners' radius, or one smooth curve. */
function PathPoints({ form, set }: { form: BodyForm; set: (patch: Partial<BodyForm>) => void }) {
  const row = (i: number, c: number, v: string) => set({ points: form.points.map((r, j) => (j === i ? r.map((x, k) => (k === c ? v : x)) : r)) });
  return (
    <div className="part-points" data-testid="part-path-points">
      <div className="part-points-head muted small"><span>X</span><span>Y</span><span>Z</span><span /></div>
      {form.points.map((r, i) => (
        <div className="part-points-row" key={i} data-path-point={i}>
          {['X', 'Y', 'Z'].map((a, c) => (
            <input key={a} value={r[c] ?? ''} data-field={`path-point-${a.toLowerCase()}`} aria-label={`${tr('Point')} ${i + 1} ${a}`} placeholder="0, =W" data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => row(i, c, e.target.value)} />
          ))}
          <button type="button" className="icon mini" aria-label={tr('Remove the point')} title={tr('Remove the point')} disabled={form.points.length <= 2} onClick={() => set({ points: form.points.filter((_, j) => j !== i) })}><X size={11} /></button>
        </div>
      ))}
      <div className="row"><button type="button" className="btn small" data-action="path-point-add" onClick={() => set({ points: [...form.points, [...(form.points[form.points.length - 1] ?? ['0', '0', '0'])]] })}><Plus size={12} />Add a point</button></div>
      <label className="row part-check"><input type="checkbox" checked={form.pathSmooth} data-field="path-smooth" onChange={(e) => set({ pathSmooth: e.target.checked })} /><span>Smooth curve through the points</span></label>
      {!form.pathSmooth && <Num label="Corner radius" value={form.radius} field="path-radius" placeholder="0, 100 mm, =R" hint="Round the corners of the path with this radius (empty: sharp corners)" onChange={(radius) => set({ radius })} />}
    </div>
  );
}
/** The fields of a body form. `edit` leaves out what an existing body cannot change (the tool, its sketch). */
export function BodyFields({ tree, form, set, edit, own }: { tree: PartTree; form: BodyForm; set: (patch: Partial<BodyForm>) => void; edit: boolean; own?: string }) {
  const sketches = ownSketches(tree);
  const sketch = sketches.find((s) => s.id === form.sketchId);
  const names = useMemo(() => tree.steps.map((s) => s.body?.name ?? s.label).filter((n) => !!n && n !== own), [tree.steps, own]);
  const materials = useSession((s) => s.nodes);
  const catalogs = useSession((s) => s.info?.catalogs);
  const materialNames = useMemo(() => [...materials.values()].filter((n) => n.type === 'IfcMaterial').map((n) => n.name), [materials]);
  const others = sketches.filter((s) => s.id !== form.sketchId);
  const pathSketch = sketches.find((s) => s.id === form.pathSketch);
  const [moreOpen] = useState(() => moreHolds(form));
  const further = sketches.filter((s) => s.id !== form.sketchId && s.id !== form.pathSketch);
  const more = form.op === 'extrude' ? (
    <details className="part-more" open={moreOpen} data-testid="part-more">
      <summary>More</summary>
      <Num label="Taper (°)" value={form.taper} field="body-taper" placeholder="0, 5, =A" hint="The sides lean in by this angle (out when negative)" onChange={(taper) => set({ taper })} />
      <Num label="Twist (°)" value={form.twist} field="body-twist" placeholder="0, 90, =A" hint="The section turns by this angle by the far end, about its middle or the point below" onChange={(twist) => set({ twist })} />
      <Num label="Size at the end" value={form.scaleEnd} field="body-scale-end" placeholder="1, 0.5, =K" hint="How many times bigger the section is at the end (1: the same)" onChange={(scaleEnd) => set({ scaleEnd })} />
      <Num label="Turns about u" value={form.aboutU ?? ''} field="body-twist-about-u" placeholder="0, 1 m, =W/2" hint="The point the section turns and grows about, on the sketch (both empty: the middle of its outline)" onChange={(aboutU) => set({ aboutU })} />
      <Num label="Turns about v" value={form.aboutV ?? ''} field="body-twist-about-v" placeholder="0, 1 m, =D/2" hint="The point the section turns and grows about, on the sketch (both empty: the middle of its outline)" onChange={(aboutV) => set({ aboutV })} />
      <Num label="Twist steps" value={form.twistSteps ?? ''} field="body-twist-steps" placeholder="auto, 72" hint="Stations along the twist (empty: as fine as every curve is made)" onChange={(twistSteps) => set({ twistSteps })} />
    </details>
  ) : form.op === 'sweep' ? (
    <details className="part-more" open={moreOpen} data-testid="part-more">
      <summary>More</summary>
      <Num label="Twist (°)" value={form.twist} field="body-twist" placeholder="0, 90, =A" hint="The section turns by this angle by the end of the path, about the path" onChange={(twist) => set({ twist })} />
      <Num label="Size at the end" value={form.scaleEnd} field="body-scale-end" placeholder="1, 0.5, =K" hint="How many times bigger the section is at the end (1: the same)" onChange={(scaleEnd) => set({ scaleEnd })} />
      <Num label="Rise" value={form.rise} field="body-rise" placeholder="0, 1 m, =H" hint="How far the path rises, square to its sketch" onChange={(rise) => set({ rise })} />
      <Num label="Turns" value={form.turns} field="body-turns" placeholder="1, 3, =N" hint="A closed path goes round this many times" onChange={(turns) => set({ turns })} />
      <p className="muted small">A circle that rises is a spiral: give it a Rise and the Turns.</p>
    </details>
  ) : null;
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
      {form.mode === 'cutter' && <p className="muted small" data-field="body-cutter-note">A cutter is not part of the part's body: the other parts of its assembly (its group) lose its volume where it reaches them, as a door cuts its wall.</p>}
      {modeTakesBody(form.mode) && (
        <label><span className="muted small">{form.mode === 'cut' ? 'Cut from' : form.mode === 'intersect' ? 'Intersect with' : 'Join to'}</span>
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
              {form.keptAxis && <option value="">As set in the part's definition</option>}
              {axisChoices(sketch).map((a) => <option key={a.value} value={a.value} {...(a.plain ? { 'data-no-i18n': true } : {})}>{a.label}</option>)}
            </select>
          </label>
        </>
      )}
      {form.op === 'sweep' && (
        <>
          <label><span className="muted small">Path</span>
            <select value={form.pathKind} data-field="body-path-kind" aria-label={tr('Path')} onChange={(e) => { const pathKind = e.target.value as BodyForm['pathKind']; set({ pathKind, ...(pathKind === 'points' && !form.points.length ? { points: NEW_PATH_POINTS.map((r) => [...r]) } : {}) }); }}>
              <option value="sketch">{tr('A sketch')}</option><option value="points">{tr('Points in space')}</option>
            </select>
          </label>
          {form.pathKind === 'points' ? <PathPoints form={form} set={set} /> : (
            <>
              <label><span className="muted small">Path sketch</span>
                <select value={form.pathSketch} data-field="body-path" aria-label={tr('Path sketch')} onChange={(e) => set({ pathSketch: e.target.value, pathShape: '', pathMore: form.pathMore.filter((m) => m !== e.target.value) })}>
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
              {form.pathSketch && further.length > 0 && (
                <fieldset className="part-profiles" data-field="body-path-more">
                  <legend className="muted small">Then along</legend>
                  {further.map((s) => (
                    <label key={s.id} className="row part-check"><input type="checkbox" checked={form.pathMore.includes(s.id)}
                      onChange={(e) => set({ pathMore: e.target.checked ? [...form.pathMore, s.id] : form.pathMore.filter((p) => p !== s.id) })} /><span data-no-i18n>{sketchName(s)}</span></label>
                  ))}
                </fieldset>
              )}
            </>
          )}
        </>
      )}
      {form.op === 'loft' && (
        <fieldset className="part-profiles" data-field="body-profiles">
          <legend className="muted small">Through, after the first sketch</legend>
          {!others.length && !form.keptProfiles && <p className="muted small">Draw another sketch to loft through.</p>}
          {form.keptProfiles?.some((p) => typeof p !== 'string') && <p className="muted small" data-field="body-kept-profiles">Profiles drawn in the definition are kept as they are.</p>}
          {others.map((s) => (
            <label key={s.id} className="row part-check"><input type="checkbox" checked={form.profiles.includes(s.id)}
              onChange={(e) => set({ profiles: e.target.checked ? [...form.profiles, s.id] : form.profiles.filter((p) => p !== s.id) })} /><span data-no-i18n>{sketchName(s)}</span></label>
          ))}
        </fieldset>
      )}
      {form.op === 'loft' && <label className="row part-check" title={tr('A smooth surface through three profiles or more, not straight between each two')}><input type="checkbox" checked={form.smooth} data-field="body-smooth" onChange={(e) => set({ smooth: e.target.checked })} /><span>Smooth</span></label>}
      {form.op === 'loft' && (
        <label title={tr('Auto: corner 1 of each profile meets corner 1 of the next, and so on, as drawn, when every profile has as many corners; otherwise their points meet at the same share of each outline\'s length')}><span className="muted small">Profiles matched</span>
          <select value={form.match ?? 'auto'} data-field="body-match" aria-label={tr('Profiles matched')} onChange={(e) => set({ match: e.target.value as LoftMatch })}>
            <option value="auto">{tr('Auto')}</option>
            <option value="index">{tr('Corner to corner')}</option>
            <option value="length">{tr('By length')}</option>
          </select>
        </label>
      )}
      <label className="row part-check" title={tr('Every closed outline inside the sketch\'s own is a hole, also one drawn later')}><input type="checkbox" checked={form.holes} data-field="body-holes" onChange={(e) => set({ holes: e.target.checked })} /><span>Holes from inner outlines</span></label>
      <label><span className="muted small">Material</span>
        <input value={form.material} list="part-materials" data-field="body-material" aria-label={tr('Material')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ material: e.target.value })} />
        <datalist id="part-materials">{materialNames.map((m) => <option key={m} value={m} />)}</datalist>
      </label>
      <label title={tr('Which way the wood\'s grain runs on its boards: the part list measures their length along it, and a wood texture is laid along it in 3D')}><span className="muted small">Grain</span>
        <select value={form.grain ?? ''} data-field="body-grain" aria-label={tr('Grain')} onChange={(e) => set({ grain: e.target.value })}>
          <option value="">{tr('Along the longest side')}</option>
          {GRAIN_CHOICES.filter((c) => c.value !== 'longest' && (c.value !== 'direction' || form.grain === 'direction')).map((c) => <option key={c.value} value={c.value} title={tr(c.hint)}>{tr(c.label)}</option>)}
        </select>
      </label>
      <label><span className="muted small">Part type</span>
        <input value={form.partType ?? ''} list="part-body-types" data-field="body-part-type" aria-label={tr('Part type')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ partType: e.target.value })} />
        <datalist id="part-body-types">{partTypes(catalogs).map((p) => <option key={p} value={p} />)}</datalist>
      </label>
      {edit && (
        <label><span className="muted small">Name</span>
          <input value={form.name} data-field="body-name" aria-label={tr('Name')} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => set({ name: e.target.value })} />
        </label>
      )}
      {more}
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
