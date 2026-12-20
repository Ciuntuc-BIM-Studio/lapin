/**
 * The space layout editor's controls (stage 2): the storeys as tabs (a new one on top), the gestures, the segment brush's role
 * and Paint's square, the programme as a palette (each entry's area on the storey against its target, Place to drop its block,
 * Lock), and the readouts: the storey's areas and silhouette, the engine's warnings (terraces proposed, cantilevers, a stair
 * that moved), what the last gesture said. Shared by the plan view's tool and the notebook's `[layout]` cell.
 */

import { LayoutChecks } from './LayoutChecks';
import type { ReactNode } from 'react';
import { Brush, Eraser, Lock, LockOpen, MousePointer2, Plus, Scissors, Spline, SquareDashedMousePointer } from 'lucide-react';
import { t } from '../../../i18n';
import type { LayoutRead } from './read';
import { ROLE_STYLE, spaceColor } from './read';
import { addProgramme, addStorey, freeId, lock, ROLES, type EditResult } from './edit';
import type { EditorState, Mode } from './LayoutCanvas';

const MODES: [Mode, string, typeof Brush, string][] = [
  ['arrange', 'Arrange', MousePointer2, 'Drag a line to move it, drag a room onto another to swap them, click a room to select it'],
  ['cut', 'Cut', Scissors, 'Draw a line across a room: it splits on the nearest axis or the 10 cm module'],
  ['paint', 'Paint', Brush, 'Brush squares into the selected room: L and T shapes'],
  ['erase', 'Erase', Eraser, 'Brush squares out of every room'],
  ['role', 'Lines', Spline, 'Click a line to give it the role chosen (Shift: the whole boundary between its two spaces)'],
];

export const ROLE_LABELS: Record<string, string> = {
  shell: 'Shell wall', structural: 'Structural', partition: 'Partition', open: 'Open (no wall)', glazed: 'Glazed', railing: 'Railing',
};

export function LayoutPanel({ read, text, state, setState, onEdit, message, actions, compact }: {
  read: LayoutRead | null;
  text: string;
  state: EditorState;
  setState: (s: Partial<EditorState>) => void;
  onEdit: (r: EditResult) => void;
  /** What the last gesture said (an error or a note). */
  message?: string | null;
  /** The host's buttons: Build and Adjust in the plan, Undo and Run in a cell. */
  actions?: ReactNode;
  /** The cell's: the palette and readouts in a row under the drawing. */
  compact?: boolean;
}) {
  if (!read) return <p className="muted small">Reading the layout…</p>;
  if (!read.ok) {
    return (
      <div className="sl-errors">
        {read.errors.map((e, i) => <p key={i} className="nb-calc-error"><span data-no-i18n>{e.line}: </span><span data-no-i18n>{e.message}</span></p>)}
      </div>
    );
  }
  const doc = { text, read };
  const si = Math.min(state.storey, Math.max(0, read.storeys.length - 1));
  const s = read.storeys[si];
  const locked = new Set(read.locked ?? []);
  const areaOn = new Map(s?.spaces.map((x) => [x.id, x.area]) ?? []);
  const programme = read.programme ?? [];
  return (
    <div className={`sl-panel${compact ? ' compact' : ''}`} data-testid="space-layout-panel">
      <div className="row wrap sl-tabs" role="tablist" aria-label="Storeys">
        {read.storeys.map((x, i) => (
          <button key={x.name} type="button" role="tab" aria-selected={i === si} className={`btn small${i === si ? ' primary' : ''}`} data-testid={`sl-storey-${x.name}`} onClick={() => setState({ storey: i })} data-no-i18n>{x.name}</button>
        ))}
        <button type="button" className="btn small" title="A storey on top: the stair where it is, the rest one room to cut" data-testid="sl-add-storey"
          onClick={() => { const r = addStorey(doc); onEdit(r); if (r.text) setState({ storey: read.storeys.length }); }}><Plus size={12} />Storey</button>
      </div>
      <div className="row wrap sl-modes" role="toolbar" aria-label="Layout gestures">
        {MODES.map(([id, label, Icon, tip]) => (
          <button key={id} type="button" className={`btn small${state.mode === id ? ' primary' : ''}`} title={t(tip)} data-testid={`sl-mode-${id}`} onClick={() => setState({ mode: id })}>
            <Icon size={13} /><span className="sl-label-text">{label}</span>
          </button>
        ))}
      </div>
      {state.mode === 'role' && (
        <div className="row wrap sl-roles">
          {[...ROLES, 'default' as const].map((r) => (
            <button key={r} type="button" className={`btn small${state.role === r ? ' primary' : ''}`} data-testid={`sl-role-${r}`} onClick={() => setState({ role: r })}>
              {r !== 'default' && <svg width="18" height="8" aria-hidden><line x1="1" y1="4" x2="17" y2="4" stroke={ROLE_STYLE[r].color} strokeWidth={Math.min(4, ROLE_STYLE[r].width)} strokeDasharray={ROLE_STYLE[r].dash} /></svg>}
              {r === 'default' ? 'From code' : ROLE_LABELS[r]}
            </button>
          ))}
        </div>
      )}
      {(state.mode === 'paint' || state.mode === 'erase') && (
        <label className="row small sl-brush-size">Square
          <select value={state.brush} onChange={(e) => setState({ brush: Number(e.target.value) })} data-testid="sl-brush" data-no-i18n>
            {[0.3, 0.6, 0.9, 1.2].map((v) => <option key={v} value={v}>{v.toFixed(2)} m</option>)}
          </select>
        </label>
      )}
      <div className="sl-programme" aria-label="Programme">
        <div className="row between"><b className="small">Programme</b>
          <button type="button" className="btn small" title="A new room in the programme, selected for Paint and Place" data-testid="sl-new-room"
            onClick={() => { const id = freeId(doc); onEdit({ text: addProgramme(text, `${id} = room`) }); setState({ active: id }); }}><Plus size={12} />Room</button>
        </div>
        {programme.map((p) => {
          const area = areaOn.get(p.id);
          const off = p.target && area ? Math.abs(area - p.target) / p.target > 0.15 : false;
          return (
            <div key={p.id} className={`sl-entry${state.active === p.id ? ' on' : ''}`} data-testid={`sl-entry-${p.id}`} onClick={() => setState({ active: p.id })}>
              <span className="sl-swatch" style={{ background: spaceColor(p) }} />
              <span className="sl-entry-name" data-no-i18n>{p.name}</span>
              <span className={`sl-entry-area small${off ? ' off' : ''}`} data-no-i18n>{area != null ? `${area.toFixed(1)}` : '–'}{p.target ? ` / ${p.target}` : ''} m²</span>
              <button type="button" className="icon" title={t('Place its block on free cells (sized to its target area)')} aria-label={t('Place')} data-testid={`sl-place-${p.id}`}
                onClick={(e) => { e.stopPropagation(); setState({ active: p.id, mode: 'drop' }); }}><SquareDashedMousePointer size={13} /></button>
              <button type="button" className={`icon${locked.has(p.id) ? ' on' : ''}`} title={t(locked.has(p.id) ? 'Locked: gestures leave it where it is. Click to unlock' : 'Lock: gestures leave it where it is')} aria-label={t('Lock')} data-testid={`sl-lock-${p.id}`}
                onClick={(e) => { e.stopPropagation(); onEdit(lock(doc, p.id, !locked.has(p.id))); }}>{locked.has(p.id) ? <Lock size={13} /> : <LockOpen size={13} />}</button>
            </div>
          );
        })}
      </div>
      {s && (
        <div className="sl-readouts small" data-testid="sl-readouts">
          <div><span>Rooms</span> <b data-no-i18n>{s.roomArea.toFixed(2)} m²</b>{s.outdoorArea > 0 && <> <span>outdoor</span> <b data-no-i18n>{s.outdoorArea.toFixed(2)} m²</b></>}</div>
          <div><span>Silhouette</span> <b data-no-i18n>{s.silhouette.area.toFixed(2)} m²</b> <span className="muted">areas between the lines (net comes with the walls' thicknesses)</span></div>
          {(s.below?.terraces.length ?? 0) > 0 && <div className="sl-note"><span>Terraces proposed below:</span> <span data-no-i18n>{s.below!.terraces.map((x) => `${x.area.toFixed(1)} m²`).join(', ')}</span></div>}
          {s.shaped && <div className="sl-note" data-testid="sl-shaped">{t("Polygon blocks (poly) on this storey: change them in the text; the drawing's gestures and Adjust leave them.")}</div>}
          {(s.below?.cantilevers.length ?? 0) > 0 && <div className="sl-warn"><span>Cantilevers over the storey below:</span> <span data-no-i18n>{s.below!.cantilevers.map((x) => `${x.area.toFixed(1)} m²`).join(', ')}</span></div>}
        </div>
      )}
      {/* The requirements checked (stage 4, decision 3587): hovering one lights its spaces in the drawing. */}
      <LayoutChecks read={read} storey={s?.name} onHover={(lit) => setState({ lit })} />
      {read.warnings.length > 0 && (
        <details className="sl-warnings small">
          <summary><span>Warnings</span> <span data-no-i18n>({read.warnings.length})</span></summary>
          {read.warnings.map((w, i) => <p key={i} data-no-i18n>{w.line ? `${w.line}: ` : ''}{w.message}</p>)}
        </details>
      )}
      {message && <p className="small sl-message" data-testid="sl-message" data-no-i18n>{t(message)}</p>}
      {actions && <div className="row wrap sl-actions">{actions}</div>}
    </div>
  );
}
