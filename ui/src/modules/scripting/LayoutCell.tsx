/**
 * A space layout cell (docs/plan-space-layout.md, stage 1): its text written as plain lines, and shown, read-only, as a plan
 * the engine read: each storey's cells coloured by space with their names and areas, the boundaries by role (shell thick,
 * structural grey, partitions thin, open dotted, glazed blue, railings dashed), the silhouette, what the storey leaves
 * uncovered below hatched, the axes. Stage 2: the drawing is the space layout editor (`architecture/spaceLayout`), the same gestures
 * as the plan view's tool: each one rewrites the cell's text (Undo steps back through the cell's own edits), read again at once.
 * The text stays the source: Text opens it, Shift+Enter or Run reads it again.
 * Adjust (stage 3, decision 3588) asks the engine for the lines moved toward the targets and the requirements and draws them
 * dashed over the drawing, with what it fixes and what it cannot meet and why (`AdjustReport`), Accept / Cancel.
 */

import { useMemo, useRef, useState } from 'react';
import { Box, Type, Undo2, WandSparkles } from 'lucide-react';
import { t, useLang } from '../../i18n';
import type { NotebookCell } from './notebook';
import { adjustRows, ghostLines, layoutPicture, ROLE_STYLE, type GhostLine, type LayoutAdjust, type LayoutRead } from './layout';
import { acceptLayoutProposal, adjustLayout, readLayout, runLayoutCell, updateCell } from './store';
import { EDITOR_DEFAULTS, extentOf, LayoutCanvas, type EditorState, type Frame } from '../architecture/spaceLayout/LayoutCanvas';
import { LayoutPanel } from '../architecture/spaceLayout/LayoutPanel';
import { AdjustReport } from '../architecture/spaceLayout/AdjustReport';
import type { EditResult } from '../architecture/spaceLayout/edit';

const LEGEND: [string, string][] = [['shell', 'Shell wall'], ['structural', 'Structural'], ['partition', 'Partition'], ['open', 'Open (no wall)'], ['glazed', 'Glazed'], ['railing', 'Railing']];

/** One storey of a read layout as an SVG plan. */
export function LayoutPlan({ read, storey, ghost }: { read: LayoutRead; storey: number; ghost?: GhostLine[] }) {
  const pic = layoutPicture(read, storey);
  if (!pic) return null;
  const px = pic.scale / 360;   // one screen pixel in metres, for a drawing about 360 px wide
  return (
    <svg className="nb-layout-svg" viewBox={pic.viewBox} width="100%" role="img" data-no-i18n>
      {pic.cells.map((c, i) => <rect key={i} x={c.x} y={c.y} width={c.w} height={c.h} fill={c.fill} data-space={c.id} />)}
      {pic.terraces.map((d, i) => <path key={`t${i}`} d={d} fill="none" stroke="#6aa84f" strokeWidth={px} strokeDasharray={`${4 * px} ${3 * px}`} />)}
      {pic.axes.map((a, i) => (
        <g key={`a${i}`}>
          <line x1={a.x1} y1={a.y1} x2={a.x2} y2={a.y2} stroke="#c0392b" strokeWidth={0.6 * px} strokeDasharray={`${8 * px} ${3 * px} ${1.5 * px} ${3 * px}`} />
          <text x={a.at === 'x' ? a.x1 : a.x1} y={a.at === 'x' ? a.y1 + 9 * px : a.y1 + 3 * px} fontSize={9 * px} textAnchor="middle" fill="#c0392b">{a.name}</text>
        </g>
      ))}
      {pic.lines.map((l, i) => {
        const st = ROLE_STYLE[l.role] ?? ROLE_STYLE.partition;
        return <line key={`l${i}`} x1={l.x1} y1={l.y1} x2={l.x2} y2={l.y2} stroke={st.color} strokeWidth={st.width * px} strokeDasharray={st.dash?.split(' ').map((d) => Number(d) * px).join(' ')} data-role={l.role} />;
      })}
      {pic.silhouette.map((d, i) => <path key={`s${i}`} d={d} fill="none" stroke={ROLE_STYLE.shell.color} strokeWidth={ROLE_STYLE.shell.width * px} strokeLinejoin="miter" />)}
      {ghost?.map((g, i) => (
        <line key={`g${i}`} x1={g.x1} y1={g.y1} x2={g.x2} y2={g.y2} stroke="#e67e22" strokeWidth={(g.moved ? 2.2 : 1) * px}
          strokeDasharray={`${5 * px} ${3 * px}`} opacity={g.moved ? 1 : 0.45} data-ghost={g.moved ? 'moved' : 'same'} />
      ))}
      {pic.labels.map((l, i) => (
        <text key={`n${i}`} x={l.x} y={l.y} fontSize={10 * px} textAnchor="middle">
          <tspan x={l.x} dy={-2 * px}>{l.text}</tspan>
          <tspan x={l.x} dy={11 * px} fontSize={8.5 * px} fill="#555">{l.sub}</tspan>
        </text>
      ))}
    </svg>
  );
}

/** Adjust's proposal for a storey: the spaces' net areas before and after against their targets, what was not met, Accept / Cancel. */
function Proposal({ adjust, storey, onAccept, onCancel }: { adjust: LayoutAdjust; storey: string; onAccept: () => void; onCancel: () => void }) {
  const rows = adjustRows(adjust, storey);
  return (
    <div className="nb-layout-proposal small" data-field="layout-proposal">
      <p><strong>Adjust's proposal, dashed over the drawing</strong></p>
      {adjust.moved.length === 0
        ? <p className="muted">Nothing to move: the drawing is as close to its targets as Adjust can bring it.</p>
        : <p className="muted"><span>Lines moved:</span> <span data-no-i18n>{adjust.moved.map((m) => `${m.storey} ${m.dir} ${m.from.toFixed(2)} → ${m.to.toFixed(2)}`).join(', ')}</span></p>}
      {rows.length > 0 && (
        <table className="nb-layout-report">
          <thead><tr><th /><th>Before (m²)</th><th>After (m²)</th><th>Target (m²)</th></tr></thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.id} data-space={r.id}>
                <td data-no-i18n>{r.name}{r.locked ? ' 🔒' : ''}</td>
                <td data-no-i18n>{r.before.toFixed(2)}</td>
                <td data-no-i18n>{r.after.toFixed(2)}</td>
                <td data-no-i18n>{r.target != null ? r.target : '–'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <AdjustReport adjust={adjust} />
      <div className="nb-layout-tabs">
        <button type="button" className="btn nb-btn-sm primary" data-action="nb-layout-accept" disabled={adjust.moved.length === 0} onClick={onAccept} title={t('Write the proposal into the cell and draw it again')}>Accept</button>
        <button type="button" className="btn nb-btn-sm" data-action="nb-layout-cancel" onClick={onCancel}>Cancel</button>
      </div>
    </div>
  );
}

/** The drawing's width in its own pixels (the SVG scales to the cell). */
const W = 640;

/** The frame a cell's drawing uses: the layout's extent (every storey, the axes) with a margin, y up. */
function cellFrame(read: LayoutRead): Frame & { w: number; h: number } {
  const [x0, y0, x1, y1] = extentOf(read);
  const pad = Math.max(x1 - x0, y1 - y0) * 0.08 + 1;
  const scale = W / (x1 - x0 + 2 * pad);
  const h = Math.min(900, (y1 - y0 + 2 * pad) * scale);
  return {
    w: W, h, scale,
    toScreen: (p) => ({ x: (p.x - x0 + pad) * scale, y: (y1 + pad - p.y) * scale }),
    toWorld: (x, y) => ({ x: x / scale + x0 - pad, y: y1 + pad - y / scale }),
  };
}

/** What the engine read, as the editor: the drawing taking the gestures, the panel (storeys, gestures, programme, readouts). */
function LayoutShown({ cell, onText }: { cell: NotebookCell; onText: () => void }) {
  const [state, setStateRaw] = useState<EditorState>(EDITOR_DEFAULTS);
  const [message, setMessage] = useState<string | null>(null);
  const history = useRef<string[]>([]);
  const setState = (s: Partial<EditorState>) => setStateRaw((x) => ({ ...x, ...s }));
  const read = cell.layout!;
  // The frame follows the layout's extent, kept while a gesture's new text is read (no jump mid-edit when the extent is the same).
  const frame = useMemo(() => (read.ok ? cellFrame(read) : null), [read]);
  // A layout drawn from a shell (`shell: Body`, docs/plan-shell-volume.md stage 5): its knives are the shell's, edited in the
  // shell's edit mode; the cell holds its rooms, assign lines and needs as text.
  const fromShell = (read as LayoutRead & { shell?: { id: string; name: string } }).shell ?? null;
  const edit = (r: EditResult) => {
    if (fromShell) { setMessage(t('This layout is drawn from a shell: change its knives in the shell, its rooms and assign lines in the text.')); return; }
    if (r.error !== undefined) { setMessage(r.error); return; }
    setMessage(r.note ?? null);
    if (r.text === cell.source) return;
    history.current.push(cell.source);
    if (history.current.length > 100) history.current.shift();
    updateCell(cell.id, r.text);
    void readLayout(cell.id);
  };
  const undo = () => {
    const prev = history.current.pop();
    if (prev == null) return;
    updateCell(cell.id, prev);
    setMessage(null);
    void readLayout(cell.id);
  };
  const storey = read.ok ? Math.min(state.storey, Math.max(0, read.storeys.length - 1)) : 0;
  const shown = { ...state, storey };
  // Adjust's proposal is for the text it was made from: edited since, it is gone.
  const [proposal, setProposal] = useState<{ source: string; adjust: LayoutAdjust; read: LayoutRead } | null>(null);
  const [busy, setBusy] = useState(false);
  const ghostOf = proposal && proposal.source === cell.source && !cell.stale ? proposal : null;
  const s = read.ok ? read.storeys[storey] : undefined;
  return (
    <div className="nb-layout-editor" tabIndex={-1} data-testid="layout-editor"
      onKeyDown={(e) => { if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'z' && !e.shiftKey) { e.preventDefault(); e.stopPropagation(); undo(); } }}>
      {frame && (
        <svg className="nb-layout-svg sl-svg" viewBox={`0 0 ${frame.w} ${frame.h}`} width="100%" data-testid="layout-cell-svg">
          <LayoutCanvas read={read} text={cell.source} state={shown} setState={setState} frame={frame} onEdit={edit} bounds={{ x: 0, y: 0, w: frame.w, h: frame.h }} readOnly={!!fromShell}
            ghost={ghostOf ? ghostLines(read, ghostOf.read, storey) : undefined} />
        </svg>
      )}
      <LayoutPanel
        read={read} text={cell.source} state={shown} setState={setState} onEdit={edit} message={message} compact
        actions={<>
          <button type="button" className="btn small" title="Undo the last gesture on this cell (Ctrl+Z)" data-testid="layout-undo" disabled={!history.current.length} onClick={undo}><Undo2 size={12} />Undo</button>
          <button type="button" className="btn small" title="Edit the layout's text" data-testid="layout-text" onClick={onText}><Type size={12} />Text</button>
          {fromShell && <button type="button" className="btn small" data-testid="layout-edit-shell" title={t('Open the shell this layout is drawn from in its edit mode')}
            onClick={() => void import('../architecture/shell/tool').then((m) => m.editShell(fromShell.id))}><Box size={12} /><span>{t('Edit shell')}</span> <span data-no-i18n>{fromShell.name}</span></button>}
          <button type="button" className="btn small" data-action="nb-layout-adjust" disabled={busy || cell.stale || !!fromShell}
            title={t("Move the lines toward each space's target net area, keeping who touches whom: a proposal drawn dashed, to accept or cancel")}
            onClick={async () => {
              setBusy(true);
              try {
                const r = await adjustLayout(cell.id);
                setProposal(r ? { source: cell.source, ...r } : null);
              } finally { setBusy(false); }
            }}><WandSparkles size={12} />Adjust</button>
        </>}
      />
      {ghostOf && s && (
        <Proposal adjust={ghostOf.adjust} storey={s.name}
          onAccept={() => { const text = ghostOf.adjust.text; setProposal(null); if (text != null) { history.current.push(cell.source); void acceptLayoutProposal(cell.id, text); } }}
          onCancel={() => setProposal(null)} />
      )}
      <div className="nb-layout-legend small">
        {LEGEND.map(([role, label]) => (
          <span key={role} className="nb-layout-key">
            <svg width="22" height="8" aria-hidden><line x1="1" y1="4" x2="21" y2="4" stroke={ROLE_STYLE[role].color} strokeWidth={ROLE_STYLE[role].width} strokeDasharray={ROLE_STYLE[role].dash} /></svg>
            <span>{label}</span>
          </span>
        ))}
        <span className="nb-layout-key"><svg width="22" height="8" aria-hidden><rect x="1" y="1" width="20" height="6" fill="#cfe8c4" /></svg><span>Outdoor space</span></span>
      </div>
    </div>
  );
}

/** The cell's body: the text while editing, else the plan as read (double-click to edit). */
export function LayoutBody({ cell }: { cell: NotebookCell }) {
  useLang((x) => x.lang);
  const [editing, setEditing] = useState(!cell.source.trim());
  if (editing) {
    return (
      <textarea
        className="nb-calc-input nb-layout-input"
        rows={Math.max(4, cell.source.split('\n').length + 1)}
        value={cell.source}
        spellCheck={false}
        data-no-i18n
        placeholder={t('Axes, a programme, a cut tree per storey: P: x@B [living, y@2 [kitchen, hall]]')}
        onChange={(e) => updateCell(cell.id, e.target.value)}
        onKeyDown={(e) => {
          if (e.key === 'Enter' && (e.shiftKey || e.metaKey || e.ctrlKey)) { e.preventDefault(); setEditing(false); void runLayoutCell(cell.id); }
          if (e.key === 'Escape') { e.preventDefault(); setEditing(false); }
        }}
        onBlur={() => { if (cell.source.trim()) setEditing(false); }}
        autoFocus
      />
    );
  }
  return (
    <div className="nb-layout" data-field="layout-plan">
      {cell.stale && cell.layout && <p className="muted small">Edited since it was drawn: Run to draw it again.</p>}
      {cell.layout
        ? <LayoutShown cell={cell} onText={() => setEditing(true)} />
        : cell.source.trim()
          ? <pre className="nb-calc-pending" data-no-i18n onDoubleClick={() => setEditing(true)}>{cell.source}</pre>
          : <p className="muted small" onDoubleClick={() => setEditing(true)}>Double-click to write a layout…</p>}
    </div>
  );
}
