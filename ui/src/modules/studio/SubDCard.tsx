/** A SubD solid in the inspector (docs/plan-studio-freeform.md §8, F1c): its cage's counts, the level and deviation the body was made at, thickness and side, symmetry, and the way into the cage edit mode. */

import { useEffect, useState } from 'react';
import { Box, PencilRuler } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { notify } from '../../app/store';
import { LengthField } from '../../shell/cells';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { t as tr } from '../../i18n';
import { deviationMm, partThicknessArgs, pointArgs, pointField, pointsOf, symmetryArgs, symmetryAxis, thicknessArgs, type Cage, type Picked } from './subdModel';
import { applyPoints, applySet, enterCage, useSubD } from './subdStore';
import { editPartOfType } from './parts/partEditing';

/** A part's own commands on a number or a formula: Enter or leaving the field keeps it, Esc puts it back. Remounted (by `key`) when the value behind it changes. */
function FormulaCell({ value, onSet, label, field, title, placeholder, className }: { value: string; onSet: (text: string) => void; label: string; field: string; title?: string; placeholder?: string; className?: string }) {
  return (
    <input key={value} defaultValue={value} className={className} data-field={field} aria-label={tr(label)} title={title ? tr(title) : undefined} placeholder={placeholder} data-no-i18n
      onKeyDown={(e) => { e.stopPropagation(); const t = e.target as HTMLInputElement; if (e.key === 'Enter') t.blur(); else if (e.key === 'Escape') { t.value = value; t.blur(); } }}
      onBlur={(e) => { if (e.target.value.trim() !== value.trim()) onSet(e.target.value); }} />
  );
}

/**
 * The cage mode's fields on a part's body (docs/plan-part-shapes.md §3): the X, Y, Z of the picked points as a value or `=formula`
 * of the part's parameters, the symmetry, the subdivision level and the thickness. A coordinate held by a formula is said so.
 */
export function SubDPartFields({ cage, picked, id, body }: { cage: Cage; picked: Picked; id: string; body: string }) {
  const pts = pointsOf(cage, picked);
  const fields = ([0, 1, 2] as const).map((a) => pointField(cage, pts, a, lengthText));
  const held = fields.map((f, a) => (f.formula ? 'XYZ'[a] : '')).join('');
  const axis = symmetryAxis(cage);
  const thick = cage.thicknessFormula ? `=${cage.thicknessFormula}` : cage.thickness > 0 ? lengthText(cage.thickness) : '';
  const [problem, setProblem] = useState('');
  const set = async (args: Record<string, unknown>) => { setProblem(''); if (!(await applySet(id, args))) setProblem(useSession.getState().error ?? ''); };
  const place = async (a: 0 | 1 | 2, text: string) => {
    const args = pointArgs(id, body, pts, a, text, fields[a]!, parseLength);
    if (!args) { if (text.trim() && !text.trim().startsWith('=')) notify('A length, or =formula of the parameters'); return; }
    await applyPoints(args);
  };
  return (
    <span className="subd-part-row" data-subd="part-fields">
      <span className="sketch-bar-group" data-group="coords">
        {(['X', 'Y', 'Z'] as const).map((l, a) => (
          <label key={l} className={`subd-coord${fields[a]!.formula ? ' held' : ''}`} title={tr(pts.length ? 'The picked points\' coordinate in the part: a length, or =formula of the parameters (=W / 2)' : 'Pick points on the cage to place them')}>
            <span className="muted">{l}</span>
            <FormulaCell value={fields[a]!.text} field={`subd-point-${l.toLowerCase()}`} label={`Point ${l}`} placeholder={pts.length ? (fields[a]!.mixed ? 'mixed' : '') : '—'} onSet={(t) => void place(a as 0 | 1 | 2, t)} className={pts.length ? '' : 'off'} />
          </label>
        ))}
      </span>
      <span className="sketch-bar-group" data-group="part-settings">
        <label title={tr('Edit one half: the other follows')}><span className="muted">Symmetry</span>
          <select className="cell" value={axis} data-field="subd-symmetry" aria-label={tr('Symmetry')} onChange={(e) => { const v = e.target.value; if (v !== 'plane') void set(symmetryArgs(v as 'none' | 'x' | 'y' | 'z')); }}>
            <option value="none">None</option><option value="x">x</option><option value="y">y</option><option value="z">z</option>
            {axis === 'plane' && <option value="plane">Plane</option>}
          </select>
        </label>
        <label title={tr('How finely the smooth body follows the cage')}><span className="muted">Level</span>
          <select className="cell" value={String(cage.levels ?? cage.level ?? '')} data-field="subd-level" aria-label={tr('Level')} onChange={(e) => void set({ levels: Number(e.target.value) })}>
            {cage.levels == null && cage.level == null && <option value="">—</option>}
            {[1, 2, 3, 4, 5].map((l) => <option key={l} value={l}>{l}</option>)}
          </select>
        </label>
        <label title={tr(cage.closed ? 'Only an open surface takes a thickness: a closed cage is already a solid' : 'The thickness of the open surface: a length, or =formula')}><span className="muted">Thickness</span>
          <FormulaCell value={thick} field="subd-thickness" label="Thickness" placeholder={cage.closed ? '—' : '20 mm, =T'} className={cage.closed ? 'off' : ''}
            onSet={(t) => { if (cage.closed) return; const a = partThicknessArgs(t, parseLength); if (a) void set(a); else notify('A length, or =formula of the parameters'); }} />
        </label>
      </span>
      {held && <span className="muted small subd-note" data-subd="held"><span>Held by a formula, not moved by dragging:</span> <span data-no-i18n>{held.split('').join(', ')}</span></span>}
      {(problem || cage.problem) && <span className="error-text small subd-note" role="alert" data-no-i18n>{problem || cage.problem}</span>}
    </span>
  );
}

/** The solid's shape as a new part (`studio.partFromSubD`), opened in the Parts editor as the Library's Edit does. */
async function makePart(node: NodeDto): Promise<void> {
  const r = await execute('studio.partFromSubD', { id: node.id }) as { id?: string } | null;
  if (r === null || !r?.id) { notify(useSession.getState().error ?? 'The part could not be made.'); return; }
  await editPartOfType(r.id);
}

export function SubDCard({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const editing = useSubD((s) => s.id === node.id);
  const live = useSubD((s) => (s.id === node.id ? s.cage : null));
  const [asked, setAsked] = useState<Cage | null>(null);
  const [problem, setProblem] = useState('');
  useEffect(() => { setAsked(null); setProblem(''); }, [node.id]);
  useEffect(() => {
    let on = true;
    void query<Cage>('studio.subdCage', { id: node.id }).then((c) => { if (on) setAsked(c); });
    return () => { on = false; };
  }, [node.id, version]);
  const cage = live ?? asked;
  if (!cage) return null;
  const open = !cage.closed;
  const set = async (args: Record<string, unknown>) => {
    setProblem('');
    const ok = await applySet(node.id, args);
    if (!ok) setProblem(useSession.getState().error ?? '');
  };
  const axis = symmetryAxis(cage);
  return (
    <dl className="fields" data-section="subd">
      <dt>Cage</dt>
      <dd>
        <button type="button" className="btn small" data-field="edit-cage" disabled={editing} title="Pick and move the cage's points, edges and faces in 3D (Tab)" onClick={() => enterCage(node.id)}><Box size={12} />Edit cage</button>
      </dd>
      <dt />
      <dd><button type="button" className="btn small" data-field="make-part" title="A part of this shape, with width, depth and height as its parameters, opened in the Parts editor" onClick={() => void makePart(node)}><PencilRuler size={12} />Make a part</button></dd>
      <dt>Points</dt><dd data-subd-field="points">{cage.points.length}</dd>
      <dt>Faces</dt><dd data-subd-field="faces">{cage.faces.length}</dd>
      <dt>Surface</dt><dd>{cage.closed ? 'Closed' : 'Open'}</dd>
      <dt title="The subdivision level the body is made at: the chord rule stops it when it lies within the tolerance of the limit surface">Level</dt>
      <dd data-subd-field="level">{cage.level ?? '—'}</dd>
      <dt title="How far the body lies from the limit surface at that level">Deviation</dt>
      <dd data-subd-field="deviation">{deviationMm(cage.deviation)}</dd>
      <dt title={open ? 'The surface is offset into a solid' : 'Only an open surface takes a thickness: a closed cage is already a solid'}>Thickness</dt>
      <dd>
        <LengthField metres={cage.thickness} readOnly={!open} title={open ? 'The thickness of the open surface (0: a surface only)' : 'Only an open surface takes a thickness'}
          onCommit={(m) => { if (m != null) void set(thicknessArgs(m)); }} />
        {!open && <span className="muted small"> open surfaces only</span>}
      </dd>
      <dt title={open ? 'Which side of the surface the thickness goes' : 'Only an open surface takes a thickness'}>Side</dt>
      <dd>
        <select className="cell" disabled={!open} value={cage.side} data-field="subd-side" onChange={(e) => void set({ side: e.target.value })}>
          <option value="out">Out</option><option value="in">In</option><option value="centre">Centre</option>
        </select>
      </dd>
      <dt title="Edit one half: the other follows. A face that crosses the plane needs a loop or more segments first">Symmetry</dt>
      <dd>
        <select className="cell" value={axis} data-field="subd-symmetry" onChange={(e) => { const v = e.target.value; if (v !== 'plane') void set(symmetryArgs(v as 'none' | 'x' | 'y' | 'z')); }}>
          <option value="none">None</option><option value="x">x</option><option value="y">y</option><option value="z">z</option>
          {axis === 'plane' && <option value="plane">Plane</option>}
        </select>
      </dd>
      {(problem || cage.problem) && <><dt>Problems</dt><dd className="error-text small" role="alert" data-no-i18n>{problem || cage.problem}</dd></>}
    </dl>
  );
}
