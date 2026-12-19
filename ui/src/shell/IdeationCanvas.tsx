/**
 * Interactive Miro-like Ideation Canvas component (Section D):
 * loose polygonal cells → Shell silhouette, sticky notes & decision cards, logic connectors,
 * toggleable per-element Author & Decision Audit Log, and one-click AI/MCP context export.
 */

import { useMemo, useState } from 'react';
import {
  collectBoardAudit,
  deriveShellFromCells,
  formatBoardMarkdownContext,
  polygonArea,
  polygonCentroid,
  type IdeationBoardState,
} from './ideationBoard';

export interface IdeationCanvasProps {
  board: IdeationBoardState;
  onToggleAudit?: (enabled: boolean) => void;
  onBuildShell?: (boardId: string) => void;
  onCopyContext?: (markdown: string) => void;
}

export function IdeationCanvas({ board, onToggleAudit, onBuildShell, onCopyContext }: IdeationCanvasProps) {
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [onlyDecisions, setOnlyDecisions] = useState(false);
  const [scale, setScale] = useState(32);

  const complex = useMemo(() => deriveShellFromCells(board.cells), [board.cells]);
  const audit = useMemo(
    () => collectBoardAudit(board, { onlyDecisions }),
    [board, onlyDecisions],
  );

  const toPx = (v: number) => v * scale + 60;

  return (
    <div className="ideation-canvas" data-testid="ideation-canvas" style={{ display: 'flex', height: '100%', gap: 12 }}>
      <div style={{ flex: 1, display: 'flex', flexDirection: 'column', minWidth: 0 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '6px 8px', borderBottom: '1px solid var(--border, #333)' }}>
          <strong>{board.name}</strong>
          <span style={{ opacity: 0.75, fontSize: 12 }}>
            {board.cells.length} cells · {complex.totalArea.toFixed(1)} m² · {complex.shellEdges.length} shell edges
          </span>
          <label style={{ marginLeft: 'auto', display: 'flex', alignItems: 'center', gap: 4, fontSize: 12 }}>
            <input
              type="checkbox"
              checked={board.trackAuthors}
              onChange={(e) => onToggleAudit?.(e.target.checked)}
            />
            Track author &amp; decisions
          </label>
          <button type="button" onClick={() => setScale((s) => Math.min(80, s + 6))}>+</button>
          <button type="button" onClick={() => setScale((s) => Math.max(12, s - 6))}>−</button>
          <button type="button" onClick={() => onBuildShell?.(board.id)}>Build Shell</button>
          <button type="button" onClick={() => onCopyContext?.(formatBoardMarkdownContext(board))}>
            Copy AI / MCP Context
          </button>
        </div>

        <svg style={{ flex: 1, width: '100%', background: 'var(--bg-canvas, #181a1f)' }}>
          {/* Cells */}
          {board.cells.map((cell) => {
            const pts = cell.polygon.map(([x, y]) => `${toPx(x)},${toPx(y)}`).join(' ');
            const [cx, cy] = polygonCentroid(cell.polygon);
            const selected = selectedId === cell.id;
            return (
              <g key={cell.id} onClick={() => setSelectedId(cell.id)} style={{ cursor: 'pointer' }}>
                <polygon
                  points={pts}
                  fill={cell.color}
                  fillOpacity={selected ? 0.55 : 0.35}
                  stroke={selected ? '#38bdf8' : '#94a3b8'}
                  strokeWidth={selected ? 2.5 : 1.2}
                />
                <text x={toPx(cx)} y={toPx(cy) - 4} textAnchor="middle" fill="#f8fafc" fontSize={12} fontWeight={600}>
                  {cell.name}
                </text>
                <text x={toPx(cx)} y={toPx(cy) + 12} textAnchor="middle" fill="#cbd5e1" fontSize={10}>
                  {cell.fn} · {polygonArea(cell.polygon).toFixed(1)} m²
                </text>
              </g>
            );
          })}

          {/* Derived outer Shell silhouette */}
          {complex.shellEdges.map((edge, i) => (
            <line
              key={`sh-${i}`}
              x1={toPx(edge.a[0])}
              y1={toPx(edge.a[1])}
              x2={toPx(edge.b[0])}
              y2={toPx(edge.b[1])}
              stroke="#f59e0b"
              strokeWidth={3}
            />
          ))}

          {/* Notes & Decision cards */}
          {board.notes.map((n) => (
            <g key={n.id} onClick={() => setSelectedId(n.id)} style={{ cursor: 'pointer' }}>
              <rect
                x={toPx(n.x)}
                y={toPx(n.y)}
                width={150}
                height={64}
                rx={6}
                fill={n.color}
                stroke={selectedId === n.id ? '#0ea5e9' : '#64748b'}
              />
              <text x={toPx(n.x) + 8} y={toPx(n.y) + 18} fill="#0f172a" fontSize={11} fontWeight={700}>
                [{n.kind}] {n.title}
              </text>
              <text x={toPx(n.x) + 8} y={toPx(n.y) + 36} fill="#334155" fontSize={10}>
                {n.text.slice(0, 28)}
              </text>
            </g>
          ))}
        </svg>
      </div>

      {/* Coordination & Decision Audit Log Drawer */}
      <aside style={{ width: 280, borderLeft: '1px solid var(--border, #333)', padding: 10, overflowY: 'auto' }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
          <strong>Decision &amp; Audit Log</strong>
          <label style={{ fontSize: 11, display: 'flex', alignItems: 'center', gap: 4 }}>
            <input type="checkbox" checked={onlyDecisions} onChange={(e) => setOnlyDecisions(e.target.checked)} />
            Decisions only
          </label>
        </div>
        {audit.length === 0 ? (
          <p style={{ fontSize: 12, opacity: 0.7 }}>No recorded changes yet.</p>
        ) : (
          <ul style={{ listStyle: 'none', padding: 0, margin: 0, display: 'flex', flexDirection: 'column', gap: 8 }}>
            {audit.map((entry, idx) => (
              <li key={`${entry.elementId}-${entry.seq}-${idx}`} style={{ fontSize: 12, padding: 6, borderRadius: 6, background: 'rgba(148,163,184,0.1)' }}>
                <div><strong>{entry.author}</strong> · {entry.action}</div>
                <div style={{ opacity: 0.85 }}>{entry.elementName}</div>
                {entry.decision && <div style={{ color: '#f59e0b', marginTop: 2 }}>Decision: {entry.decision}</div>}
              </li>
            ))}
          </ul>
        )}
      </aside>
    </div>
  );
}
