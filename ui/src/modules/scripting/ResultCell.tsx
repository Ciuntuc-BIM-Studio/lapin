/**
 * A notebook's result cell (docs/plan-python-notebook-2.md §1.4, decision 3503): what the code cell above wrote with
 * `lapin.out`, kept by the engine with the project (`LapinNotebookResult`): values with their units, tables, Markdown,
 * small charts, pictures of views the engine drew. Its provenance shows on hover; a stale mark says when its cell's
 * code or the model changed since (asked of the engine, `scripting.results`).
 */

import { useEffect, useMemo } from 'react';
import { ArrowDown, ArrowUp, Eraser, Sigma, Trash2, TriangleAlert } from 'lucide-react';
import { useSession } from '../../engine/session';
import { formatLength, unitLabel, useStandards } from '../../engine/unitsStore';
import { Markdown } from '../../assistant/Markdown';
import { t, useLang } from '../../i18n';
import type { NotebookCell } from './notebook';
import {
  cellText,
  chartDrawing,
  formatNumber,
  pictureUrl,
  resultsFromNodes,
  tableTotals,
  tableWidth,
  valueText,
  type ChartItem,
  type NotebookResult,
  type ResultItem,
  type ResultState,
  type TableItem,
} from './results';
import { clearResult, deleteCell, moveCellBy, outputsSource, refreshResults, setActiveCell, useScripting } from './store';

/** The most rows a table shows in the panel (the result keeps them all). */
const SHOWN_ROWS = 200;

const SERIES = ['var(--accent)', '#3776ab', '#4e9a06', '#c4a000', '#75507b', '#ce5c00'];

/** The notebook's results judged again when the model or the cells change (one call for all its result cells). */
export function useResultRefresh(): void {
  const version = useSession((x) => x.version);
  const code = useScripting((s) => s.code);
  const hasResults = useScripting((s) => s.cells.some((c) => c.kind === 'result'));
  useEffect(() => {
    if (!hasResults) return;
    const timer = window.setTimeout(() => void refreshResults(), 400);
    return () => window.clearTimeout(timer);
  }, [version, code, hasResults]);
}

function Value({ item }: { item: Extract<ResultItem, { kind: 'value' }> }) {
  const units = useStandards((x) => x.units);
  const v = valueText(item, (m) => ({ text: formatLength(m, units), unit: unitLabel(units) }));
  return (
    <div className="nb-res-value">
      <span className="nb-res-name" data-no-i18n>{item.label ?? item.name}</span>
      {item.label && <span className="nb-res-symbol muted" data-no-i18n>{item.name}</span>}
      <span className="nb-res-number" data-no-i18n>{v.text}</span>
      <span className="nb-res-unit" data-no-i18n>{v.unit}</span>
    </div>
  );
}

function Table({ item }: { item: TableItem }) {
  const width = tableWidth(item);
  const totals = item.total ? tableTotals(item) : null;
  const rows = item.rows.slice(0, SHOWN_ROWS);
  return (
    <div className="nb-res-table-wrap">
      <table className="nb-res-table" data-no-i18n>
        {item.columns?.length ? (
          <thead><tr>{item.columns.map((c, i) => <th key={i}>{c}</th>)}</tr></thead>
        ) : null}
        <tbody>
          {rows.map((r, i) => (
            <tr key={i}>{Array.from({ length: width }, (_, c) => <td key={c} className={typeof r[c] === 'number' ? 'num' : undefined}>{cellText(r[c])}</td>)}</tr>
          ))}
        </tbody>
        {totals && (
          <tfoot>
            <tr>{totals.map((v, c) => <td key={c} className={v !== null ? 'num' : undefined}>{c === 0 && v === null ? t('Total') : v === null ? '' : formatNumber(v)}</td>)}</tr>
          </tfoot>
        )}
      </table>
      {item.rows.length > SHOWN_ROWS && (
        <p className="muted small"><span>{t('Rows not shown here (the result keeps them all):')}</span> <span data-no-i18n>{item.rows.length - SHOWN_ROWS}</span></p>
      )}
    </div>
  );
}

function Chart({ item }: { item: ChartItem }) {
  const d = useMemo(() => chartDrawing(item), [item]);
  return (
    <figure className="nb-res-chart">
      {item.title && <figcaption data-no-i18n>{item.title}</figcaption>}
      <svg viewBox={`0 0 ${d.w} ${d.h}`} width="100%" role="img" aria-label={item.title ?? 'Chart'}>
        <g className="nb-res-axis">
          <line x1={d.box.x0} y1={d.box.y1} x2={d.box.x1} y2={d.box.y1} />
          <line x1={d.box.x0} y1={d.box.y0} x2={d.box.x0} y2={d.box.y1} />
          {d.yTicks.map((tk) => (
            <g key={`y${tk.y}`}>
              <line className="nb-res-grid" x1={d.box.x0} y1={tk.y} x2={d.box.x1} y2={tk.y} />
              <text x={d.box.x0 - 4} y={tk.y + 3} textAnchor="end">{tk.label}</text>
            </g>
          ))}
          {d.xTicks.map((tk, i) => <text key={`x${i}`} x={tk.x} y={d.box.y1 + 13} textAnchor="middle">{tk.label}</text>)}
        </g>
        {d.lines.map((p, i) => <path key={i} d={p} fill="none" stroke={SERIES[i % SERIES.length]} strokeWidth={1.6} />)}
        {d.bars.map((b, i) => <rect key={i} x={b.x} y={b.y} width={b.w} height={b.h} fill={SERIES[b.series % SERIES.length]} />)}
      </svg>
      {item.series && item.series.length > 1 && (
        <div className="nb-res-legend" data-no-i18n>
          {item.series.map((s, i) => <span key={i}><i style={{ background: SERIES[i % SERIES.length] }} />{s}</span>)}
        </div>
      )}
    </figure>
  );
}

function Item({ item }: { item: ResultItem }) {
  switch (item.kind) {
    case 'value': return <Value item={item} />;
    case 'table': return <Table item={item} />;
    case 'md': return <div className="nb-md-preview nb-res-md"><Markdown text={item.text} /></div>;
    case 'chart': return <Chart item={item} />;
    case 'view':
      return (
        <figure className="nb-res-view">
          <img src={pictureUrl(item.svg)} alt={item.name} style={{ aspectRatio: `${item.w} / ${item.h}` }} />
          <figcaption data-no-i18n>{item.name} · 1:{formatNumber(item.scale)}</figcaption>
        </figure>
      );
    default: return null;
  }
}

/** Who made a result, when, from which code and Lapin: the hover text of its bar. */
function provenance(r: NotebookResult): string {
  const at = r.at ? new Date(r.at) : null;
  return [
    `${t('Made by cell')} ${r.cell}`,
    at && !Number.isNaN(at.getTime()) ? at.toLocaleString() : null,
    r.lapin ? `Lapin ${r.lapin}` : null,
    r.sha256 ? `SHA-256 ${r.sha256.slice(0, 12)}` : null,
    r.sessionOnly ? t('Kept for this session only: save the notebook in the project to keep its results') : null,
  ].filter(Boolean).join('\n');
}

function staleText(s: ResultState): string {
  return s.why.map((w) => (w === 'code' ? t('The code of the cell that made it changed since')
    : w === 'cell' ? t('The cell that made it is no longer in the notebook')
      : t('The model changed since it was made'))).join('\n');
}

export function ResultCell({ cell, index, total, active }: { cell: NotebookCell; index: number; total: number; active: boolean }) {
  useLang((x) => x.lang);
  const nodes = useSession((x) => x.nodes);
  const source = useScripting(() => outputsSource());
  const state = useScripting((s) => s.resultStates[cell.id]);
  const result = useMemo(() => resultsFromNodes(nodes, source).get(cell.id), [nodes, source, cell.id]);
  const stale = !!result && !!state?.stale;
  return (
    <div
      className={`nb-cell nb-cell-result${active ? ' active' : ''}${stale ? ' stale' : ''}`}
      data-cell-id={cell.id}
      data-cell-kind="result"
      onMouseDown={() => setActiveCell(cell.id)}
    >
      <div className="nb-cell-bar" title={result ? provenance(result) : undefined}>
        <span className="nb-badge" data-no-i18n><Sigma size={12} /></span>
        <span className="nb-kind-label">Result</span>
        <span className="nb-id" data-no-i18n title={t('The result id: lapin.out.to(…) writes here')}>{cell.id}</span>
        {result && <span className="muted small" data-no-i18n>← {result.cell}</span>}
        {stale && state && (
          <span className="nb-res-stale" data-field="result-stale" title={staleText(state)}><TriangleAlert size={12} /> Stale</span>
        )}
        <span className="grow" />
        {result && (
          <button type="button" className="icon" data-action="nb-clear-result" title="Clear the result (one undo step)" aria-label="Clear the result (one undo step)" onClick={() => void clearResult(cell.id)}>
            <Eraser size={13} />
          </button>
        )}
        <button type="button" className="icon" disabled={index === 0} title="Move the cell up" aria-label="Move the cell up" onClick={() => moveCellBy(index, -1)}><ArrowUp size={13} /></button>
        <button type="button" className="icon" disabled={index === total - 1} title="Move the cell down" aria-label="Move the cell down" onClick={() => moveCellBy(index, 1)}><ArrowDown size={13} /></button>
        <button type="button" className="icon" title="Delete the cell" aria-label="Delete the cell" onClick={() => deleteCell(cell.id)}><Trash2 size={13} /></button>
      </div>
      <div className="nb-cell-body nb-res-body">
        {result && result.items.length > 0
          ? result.items.map((item, i) => <Item key={i} item={item} />)
          : <p className="muted small nb-res-empty">No result yet: what the cell above writes with lapin.out shows here when it runs.</p>}
      </div>
    </div>
  );
}
