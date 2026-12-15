/**
 * A space layout cell (docs/plan-space-layout.md, stage 1): its text written as plain lines, and shown, read-only, as a plan
 * the engine read: each storey's cells coloured by space with their names and areas, the boundaries by role (shell thick,
 * structural grey, partitions thin, open dotted, glazed blue, railings dashed), the silhouette, what the storey leaves
 * uncovered below hatched, the axes. Double-click to edit; the interactive editor is stage 2.
 */

import { useState } from 'react';
import { t, useLang } from '../../i18n';
import type { NotebookCell } from './notebook';
import { layoutPicture, ROLE_STYLE, type LayoutRead } from './layout';
import { runLayoutCell, updateCell } from './store';
import { LayoutChecks } from './LayoutChecks';

const LEGEND: [string, string][] = [['shell', 'Shell wall'], ['structural', 'Structural'], ['partition', 'Partition'], ['open', 'Open (no wall)'], ['glazed', 'Glazed'], ['railing', 'Railing']];

/** One storey of a read layout as an SVG plan. */
export function LayoutPlan({ read, storey, highlight }: { read: LayoutRead; storey: number; highlight?: string[] | null }) {
  const pic = layoutPicture(read, storey);
  if (!pic) return null;
  const px = pic.scale / 360;   // one screen pixel in metres, for a drawing about 360 px wide
  return (
    <svg className="nb-layout-svg" viewBox={pic.viewBox} width="100%" role="img" data-no-i18n>
      {pic.cells.map((c, i) => <rect key={i} x={c.x} y={c.y} width={c.w} height={c.h} fill={c.fill} data-space={c.id} opacity={highlight && !highlight.includes(c.id) ? 0.35 : 1} />)}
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
      {highlight && pic.cells.filter((c) => highlight.includes(c.id)).map((c, i) => (
        <rect key={`h${i}`} x={c.x} y={c.y} width={c.w} height={c.h} fill="none" stroke="#e67e22" strokeWidth={3 * px} data-lit={c.id} />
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

/** What the engine read: storey tabs, the plan, the areas, the errors and warnings with their lines. */
function LayoutShown({ cell }: { cell: NotebookCell }) {
  const [storey, setStorey] = useState(0);
  const [lit, setLit] = useState<string[] | null>(null);
  const read = cell.layout!;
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
      </div>
      <div className="nb-layout-main">
        <LayoutPlan read={read} storey={at} highlight={lit} />
        <LayoutChecks read={read} storey={s?.name} onHover={setLit} />
      </div>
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
