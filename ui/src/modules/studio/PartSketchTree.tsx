/**
 * The Parts editor browser's controls for the part's own sketches (docs/plan-studio-parametric.md §3.2, docs/plan-parts-editor.md §4):
 * Constrain part, a sketch's name (Esc leaves it as it was) and removal (refused while a body is drawn from it), its offset from
 * its plane (a height or distance, a value or `=formula`), + Sketch on a plane with that offset. The bodies are in PartBodyForm.tsx.
 * Each is one engine command, so one undo step.
 */

import { useState } from 'react';
import { Lock, Pencil, Plus, Trash2 } from 'lucide-react';
import { notify } from '../../app/store';
import { sketchHooks } from './partSketchStore';
import { execute, useSession } from '../../engine/session';
import { t as tr } from '../../i18n';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { PLANE_LABELS, SKETCH_PLANES, canConstrain, depthInput, type PartTree, type TreeSketch } from './partTreeModel';
import { normalOffset, offsetArg, renameDecision, sketchRemovable } from './partsEditorModel';
import { kindOf, type PartRefPlane } from './partPlanesModel';

/** An engine command; its refusal (or an unknown command) is the engine's own sentence, shown. */
async function run(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

/** Constrain part: a formula part's corners become a sketch of its own with dimensions (`studio.constrainPart`). Nothing when there is nothing to do. */
export function ConstrainPartButton({ tree, className = 'btn small' }: { tree: PartTree | null | undefined; className?: string }) {
  if (!tree || !canConstrain(tree)) return null;
  return (
    <button type="button" className={className} data-testid="constrain-part" data-field="constrain-part" title="The corners of its bodies become a sketch of the part's own, each dimension a formula of the parameters"
      onClick={() => void run('studio.constrainPart', { id: tree.id })}><Lock size={12} />Constrain part</button>
  );
}

/** A name edited in place: Enter or leaving the field keeps a changed name, Esc leaves it as it was. */
function InlineName({ value, testId, onDone }: { value: string; testId: string; onDone: (name: string | null) => void }) {
  const [text, setText] = useState(value);
  const finish = (key: 'Enter' | 'Escape' | 'blur') => onDone(renameDecision(value, text, key) === 'commit' ? text.trim() : null);
  return (
    <input className="cell" value={text} autoFocus data-field={testId} aria-label={tr('Name')} style={{ width: 110 }} data-no-i18n
      onFocus={(e) => e.target.select()} onChange={(e) => setText(e.target.value)} onBlur={() => finish('blur')}
      onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') finish('Enter'); else if (e.key === 'Escape') finish('Escape'); }} />
  );
}

/** A sketch's name and removal, beside it in the tree. */
export function LocalSketchActions({ partId, sketch }: { partId: string; sketch: TreeSketch }) {
  const [renaming, setRenaming] = useState(false);
  const removable = sketchRemovable(sketch);
  if (renaming) {
    return (
      <InlineName value={sketch.name ?? sketch.id} testId="part-sketch-rename"
        onDone={(name) => { setRenaming(false); if (name) void run('studio.renamePartSketch', { partId, sketchId: sketch.id, name }); }} />
    );
  }
  return (
    <>
      <button type="button" className="icon mini" data-part-sketch-rename={sketch.id} title="Rename the sketch" aria-label="Rename the sketch" onClick={() => setRenaming(true)}><Pencil size={11} /></button>
      <button type="button" className="icon mini" data-part-sketch-remove={sketch.id} disabled={!removable}
        title={removable ? 'Remove the sketch' : 'A body is drawn from this sketch: remove the body first'} aria-label={removable ? 'Remove the sketch' : 'A body is drawn from this sketch: remove the body first'}
        onClick={() => void run('studio.removePartSketch', { partId, sketchId: sketch.id })}><Trash2 size={11} /></button>
    </>
  );
}

/** The sketch's offset from its plane: a height or distance along the plane's normal, a value or `=formula` (empty: none). */
export function SketchOffset({ partId, sketch }: { partId: string; sketch: TreeSketch }) {
  // On one of the part's own planes, the offset is along the origin plane it is parallel to (and added to the plane's distance).
  const kind = sketch.planeKind ?? sketch.plane;
  const axis = normalOffset(kind, sketch.offset);
  const shown = axis == null ? '' : typeof axis === 'string' ? `=${axis}` : lengthText(axis);
  const [text, setText] = useState<string | null>(null);
  const commit = () => {
    const typed = text ?? shown;
    setText(null);
    if (typed === shown) return;
    const offset = offsetArg(kind, typed, sketch.offset, parseLength);
    if (offset === 'bad') { notify('A height or distance: a length, or =formula.'); return; }
    void run('studio.updatePartSketch', { partId, sketchId: sketch.id, offset });
  };
  return (
    <label className="part-offset" title="How far the sketch stands from its plane: a length, or =formula of the parameters">
      <span className="muted small">Offset</span>
      <input value={text ?? shown} data-field="part-sketch-offset" aria-label={tr('Offset')} placeholder="0" data-no-i18n
        onChange={(e) => setText(e.target.value)} onBlur={commit}
        onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); else if (e.key === 'Escape') { setText(null); (e.target as HTMLInputElement).blur(); } }} />
    </label>
  );
}

/** + Sketch: a plane picker, its offset (a height or distance) and the button. */
export function AddSketch({ partId, planes = [], onDone }: { partId: string; planes?: readonly PartRefPlane[]; onDone?: () => void }) {
  const [plane, setPlane] = useState<string>('xy');
  const [offset, setOffset] = useState('');
  const add = async () => {
    let arg: (number | string)[] | null = null;
    if (offset.trim()) {
      const o = offsetArg(kindOf(plane, planes), offset, undefined, parseLength);
      if (o === 'bad' || depthInput(offset, parseLength) == null) { notify('A height or distance: a length, or =formula.'); return; }
      arg = o;
    }
    const r = await execute('studio.addPartSketch', { partId, plane, ...(arg ? { offset: arg } : {}) }) as { id?: string } | null;
    if (!r?.id) { const e = useSession.getState().error; if (e) notify(e); return; }
    setOffset('');
    onDone?.();
    // Drawn at once, as a new sketch is in any part editor.
    await sketchHooks.enter(partId, r.id);
  };
  return (
    <div className="row part-add" data-testid="part-add-sketch">
      <select value={plane} aria-label={tr('Plane')} data-testid="part-add-sketch-plane" onChange={(e) => setPlane(e.target.value)}>
        {SKETCH_PLANES.map((p) => <option key={p} value={p}>{tr(PLANE_LABELS[p])}</option>)}
        {/* The part's own reference planes (P2): a sketch on one moves with it. */}
        {planes.map((p) => <option key={p.id} value={p.name} data-no-i18n>{p.name}</option>)}
      </select>
      <input value={offset} placeholder={tr('Offset')} style={{ width: 70 }} aria-label={tr('Offset')} title={tr('How far the sketch stands from its plane: a length, or =formula of the parameters')} data-testid="part-add-sketch-offset" data-no-i18n
        onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') void add(); }} onChange={(e) => setOffset(e.target.value)} />
      <button type="button" className="btn small" data-testid="part-add-sketch-button" onClick={() => void add()}><Plus size={12} />Sketch</button>
    </div>
  );
}
