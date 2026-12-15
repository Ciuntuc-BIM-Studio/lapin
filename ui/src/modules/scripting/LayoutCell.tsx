/**
 * A space layout cell (docs/plan-space-layout.md, stage 1): its text written as plain lines, and shown, read-only, as a plan
 * the engine read: each storey's cells coloured by space with their names and areas, the boundaries by role (shell thick,
 * structural grey, partitions thin, open dotted, glazed blue, railings dashed), the silhouette, what the storey leaves
 * uncovered below hatched, the axes. Double-click to edit; the interactive editor is stage 2. Adjust (stage 3, decision 3588)
 * asks the engine for the lines moved toward the targets and draws them dashed over the drawing, with Accept / Cancel.
 */

import { useState } from 'react';
import { t, useLang } from '../../i18n';
import type { NotebookCell } from './notebook';
import { adjustRows, ghostLines, layoutPicture, ROLE_STYLE, type GhostLine, type LayoutAdjust, type LayoutRead } from './layout';
import { acceptLayoutProposal, adjustLayout, runLayoutCell, updateCell } from './store';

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
      {adjust.unmet.length > 0 && (
        <details open={adjust.unmet.length <= 3}>
          <summary>Could not be met</summary>
          {adjust.unmet.map((u, i) => <p key={i} data-no-i18n>{u.message}</p>)}
        </details>
      )}
      <div className="nb-layout-tabs">
        <button type="button" className="btn nb-btn-sm primary" data-action="nb-layout-accept" disabled={adjust.moved.length === 0} onClick={onAccept} title={t('Write the proposal into the cell and draw it again')}>Accept</button>
        <button type="button" className="btn nb-btn-sm" data-action="nb-layout-cancel" onClick={onCancel}>Cancel</button>
      </div>
    </div>
  );
}

/** What the engine read: storey tabs, the plan, the areas, the errors and warnings with their lines; Adjust and its proposal. */
function LayoutShown({ cell }: { cell: NotebookCell }) {
  const [storey, setStorey] = useState(0);
  const [proposal, setProposal] = useState<{ source: string; adjust: LayoutAdjust; read: LayoutRead } | null>(null);
  const [busy, setBusy] = useState(false);
  const read = cell.layout!;
  // A proposal is for the text it was made from: edited since, it is gone.
  const shown = proposal && proposal.source === cell.source && !cell.stale ? proposal : null;
  if (!read.ok) {
    return (
      <div className="nb-layout-errors">
        {read.errors.map((e, i) => <p key={i} className="nb-calc-error"><span data-no-i18n>{e.line}: </span><span data-no-i18n>{e.message}</span></p>)}
      </div>
    );
  }
  const at = Math.min(storey, Math.max(0, read.storeys.length - 1));
  const s = read.storeys[at];
  return (
    <>
      <div className="nb-layout-tabs">
        {read.storeys.map((x, i) => (
          <button key={x.name} type="button" className={`btn nb-btn-sm${i === at ? ' primary' : ''}`} onClick={() => setStorey(i)} data-no-i18n>{x.name}</button>
        ))}
        {s && <span className="muted small" data-no-i18n>{s.roomArea.toFixed(2)} m²{s.outdoorArea > 0 ? ` + ${s.outdoorArea.toFixed(2)} m²` : ''}</span>}
        <button type="button" className="btn nb-btn-sm" data-action="nb-layout-adjust" disabled={busy || cell.stale}
          title={t("Move the lines toward each space's target net area, keeping who touches whom: a proposal drawn dashed, to accept or cancel")}
          onClick={async () => {
            setBusy(true);
            try {
              const r = await adjustLayout(cell.id);
              setProposal(r ? { source: cell.source, ...r } : null);
            } finally { setBusy(false); }
          }}>Adjust</button>
      </div>
      <LayoutPlan read={read} storey={at} ghost={shown ? ghostLines(read, shown.read, at) : undefined} />
      {shown && s && (
        <Proposal adjust={shown.adjust} storey={s.name}
          onAccept={() => { const text = shown.adjust.text; setProposal(null); if (text != null) void acceptLayoutProposal(cell.id, text); }}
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
      {read.warnings.length > 0 && (
        <details className="nb-layout-warnings small">
          <summary>Warnings</summary>
          {read.warnings.map((w, i) => <p key={i} data-no-i18n>{w.line}: {w.message}</p>)}
        </details>
      )}
    </>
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
    <div className="nb-layout" data-field="layout-plan" onDoubleClick={() => setEditing(true)} title={t('Double-click to edit')}>
      {cell.stale && cell.layout && <p className="muted small">Edited since it was drawn: Run to draw it again.</p>}
      {cell.layout
        ? <LayoutShown cell={cell} />
        : cell.source.trim()
          ? <pre className="nb-calc-pending" data-no-i18n>{cell.source}</pre>
          : <p className="muted small">Double-click to write a layout…</p>}
    </div>
  );
}
