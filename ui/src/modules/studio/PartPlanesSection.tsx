/**
 * The part's own reference planes in the Parts editor's browser (docs/plan-parts-editor-window.md §4.2, stage P2; Revit's family
 * planes): each with its name, what it is parallel to, where it stands (a length from the plane it is measured from, or the
 * parameter of its labelled dimension), Lock and Remove; + Plane adds one. A dimension between two planes is labelled with a
 * parameter here (Label…, a new parameter made of the distance now), and then the plane, and what is sketched on it, follows the
 * parameter. In the part's window the planes are also drawn in every view and moved, pinned and renamed there as any reference
 * plane. Each change is one engine command, so one undo step.
 */

import { useState } from 'react';
import { Lock, LockOpen, Plus, Tag, X, Unlink } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import type { PartPlane, PartTree } from './partTreeModel';
import { PARALLEL_LABELS, fromChoices, isLabelled, labelArgs, offsetFrom, type PartRefPlane } from './partPlanesModel';

async function run(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); return false; }
  return true;
}

/** A length typed in a cell, kept on Enter or leaving it, Esc leaving it as it was. */
function LengthCell({ value, testId, disabled, onDone }: { value: number; testId: string; disabled?: boolean; onDone: (v: number) => void }) {
  const shown = lengthText(value);
  const [text, setText] = useState<string | null>(null);
  const commit = () => {
    const typed = text ?? shown;
    setText(null);
    if (typed === shown) return;
    const v = parseLength(typed);
    if (v == null || !Number.isFinite(v)) { notify('A height or distance: a length, or =formula.'); return; }
    onDone(v);
  };
  return (
    <input className="cell" value={text ?? shown} disabled={disabled} data-field={testId} aria-label={tr('Offset')} style={{ width: 72 }} data-no-i18n
      onChange={(e) => setText(e.target.value)} onBlur={commit}
      onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); else if (e.key === 'Escape') { setText(null); (e.target as HTMLInputElement).blur(); } }} />
  );
}

/** The parameter a plane's dimension is labelled with: one of the part's lengths, or a new one. */
function LabelPicker({ tree, plane, onDone }: { tree: PartTree; plane: PartRefPlane; onDone: () => void }) {
  const [fresh, setFresh] = useState('');
  const lengths = tree.params.filter((p) => p.kind === 'length' && !p.derived);
  const label = (param: string, create: boolean) => void run('studio.labelPartPlanes', labelArgs(tree.id, plane, param, create)).then(onDone);
  return (
    <span className="row part-add" data-testid="part-plane-label-picker">
      <select value="" aria-label={tr('Label')} data-field="part-plane-label" onChange={(e) => { if (e.target.value) label(e.target.value, false); }}>
        <option value="">{tr('Parameter…')}</option>
        {lengths.map((p) => <option key={p.key} value={p.key} data-no-i18n>{p.label !== p.key ? `${p.key} (${p.label})` : p.key}</option>)}
      </select>
      <input value={fresh} placeholder={tr('New parameter')} style={{ width: 90 }} aria-label={tr('New parameter')} data-field="part-plane-new-param" data-no-i18n
        onChange={(e) => setFresh(e.target.value)} onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter' && fresh.trim()) label(fresh.trim(), true); }} />
      <button type="button" className="btn small" disabled={!fresh.trim()} onClick={() => label(fresh.trim(), true)}><Plus size={12} />Make</button>
    </span>
  );
}

function PlaneRow({ tree, plane, planes }: { tree: PartTree; plane: PartRefPlane; planes: PartRefPlane[] }) {
  const [renaming, setRenaming] = useState<string | null>(null);
  const [labelling, setLabelling] = useState(false);
  const partId = tree.id;
  const labelled = isLabelled(plane);
  const update = (args: Record<string, unknown>) => void run('studio.updatePartPlane', { partId, name: plane.name, ...args });
  const from = fromChoices(plane, planes);
  return (
    <>
      <li data-part-ref-plane={plane.name} className={`part-ref-plane${plane.problem ? ' off' : ''}`} title={plane.problem}>
        <div className="row">
          {renaming != null ? (
            <input className="cell" value={renaming} autoFocus style={{ width: 100 }} aria-label={tr('Name')} data-field="part-plane-rename" data-no-i18n
              onChange={(e) => setRenaming(e.target.value)}
              onBlur={() => { const to = renaming.trim(); setRenaming(null); if (to && to !== plane.name) update({ rename: to }); }}
              onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); else if (e.key === 'Escape') setRenaming(null); }} />
          ) : (
            <button type="button" className="link" title="Rename the plane" onClick={() => setRenaming(plane.name)}><span data-no-i18n>{plane.name}</span></button>
          )}
          <span className="muted small">{tr(PARALLEL_LABELS[plane.plane])}</span>
          <span className="grow" />
          <button type="button" className={`icon mini${plane.locked ? ' on' : ''}`} data-part-plane-lock={plane.name} aria-pressed={!!plane.locked}
            title={plane.locked ? 'Unlock the plane' : 'Lock the plane: it does not move'} aria-label={plane.locked ? 'Unlock the plane' : 'Lock the plane: it does not move'}
            onClick={() => update({ locked: !plane.locked })}>{plane.locked ? <Lock size={11} /> : <LockOpen size={11} />}</button>
          <button type="button" className="icon mini" data-part-plane-remove={plane.name} title="Remove the plane" aria-label="Remove the plane" disabled={plane.locked}
            onClick={() => void run('studio.removePartPlane', { partId, name: plane.name })}><X size={11} /></button>
        </div>
        <div className="row part-ref-plane-at">
          {from.length > 1 && (
            <select value={plane.from ?? ''} aria-label={tr('Measured from')} title="The plane its distance is measured from" data-field="part-plane-from" disabled={plane.locked}
              onChange={(e) => update({ from: e.target.value || null, ...(labelled ? {} : { offset: offsetFrom(plane, e.target.value, planes) }) })}>
              {/* The planes' names, the origin planes' as the part's views name them (Revit's): never translated. */}
              {from.map((c) => <option key={c.value} value={c.value} data-no-i18n>{c.label}</option>)}
            </select>
          )}
          {labelled ? (
            <span className="badge small" data-part-plane-labelled={plane.name} title="Its dimension is labelled: it moves by the parameter"><Tag size={10} /> <span data-no-i18n>{String(plane.offset)}</span></span>
          ) : (
            <LengthCell value={typeof plane.offset === 'number' ? plane.offset : 0} testId="part-plane-offset" disabled={plane.locked} onDone={(v) => update({ offset: v })} />
          )}
          {labelled
            ? <button type="button" className="icon mini" title="Take the label off its dimension: the plane stays where the parameter has it" aria-label="Take the label off its dimension: the plane stays where the parameter has it" onClick={() => void run('studio.unlabelPartPlane', { partId, name: plane.name })}><Unlink size={11} /></button>
            : <button type="button" className={`icon mini${labelling ? ' on' : ''}`} data-part-plane-label={plane.name} disabled={plane.locked} title="Label its dimension with a parameter: the plane follows the parameter" aria-label="Label its dimension with a parameter: the plane follows the parameter" onClick={() => setLabelling((x) => !x)}><Tag size={11} /></button>}
        </div>
      </li>
      {labelling && !labelled && <li className="nested"><LabelPicker tree={tree} plane={plane} onDone={() => setLabelling(false)} /></li>}
    </>
  );
}

/** + Plane: parallel to an origin plane, at a distance from it, named (or named by the engine). */
function AddPlane({ partId }: { partId: string }) {
  const [plane, setPlane] = useState<PartPlane>('yz');
  const [offset, setOffset] = useState('');
  const [name, setName] = useState('');
  const add = async () => {
    const v = offset.trim() ? parseLength(offset) : 0;
    if (v == null || !Number.isFinite(v)) { notify('A height or distance: a length, or =formula.'); return; }
    if (await run('studio.addPartPlane', { partId, plane, offset: v, ...(name.trim() ? { name: name.trim() } : {}) })) { setOffset(''); setName(''); }
  };
  return (
    <div className="row part-add part-add-plane" data-testid="part-add-plane">
      <select value={plane} aria-label={tr('Plane')} onChange={(e) => setPlane(e.target.value as PartPlane)}>
        {(['yz', 'xz', 'xy'] as PartPlane[]).map((p) => <option key={p} value={p}>{tr(PARALLEL_LABELS[p])}</option>)}
      </select>
      <input value={offset} placeholder={tr('Offset')} style={{ width: 64 }} aria-label={tr('Offset')} data-testid="part-add-plane-offset" data-no-i18n
        onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') void add(); }} onChange={(e) => setOffset(e.target.value)} />
      <input value={name} placeholder={tr('Name')} style={{ width: 80 }} aria-label={tr('Name')} data-testid="part-add-plane-name" data-no-i18n
        onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') void add(); }} onChange={(e) => setName(e.target.value)} />
      <button type="button" className="btn small" data-testid="part-add-plane-button" onClick={() => void add()}><Plus size={12} />Plane</button>
    </div>
  );
}

/** The browser's Reference planes section. */
export function PartPlanesSection({ tree }: { tree: PartTree }) {
  const planes = tree.partPlanes ?? [];
  return (
    <div className="part-section" data-testid="part-ref-planes">
      <div className="part-title">Reference planes</div>
      {!planes.length && <p className="muted small">None yet: add planes to sketch on, and label the dimensions between them with parameters.</p>}
      <ul className="part-list">
        {planes.map((p) => <PlaneRow key={p.id} tree={tree} plane={p} planes={planes} />)}
      </ul>
      <AddPlane partId={tree.id} />
    </div>
  );
}
