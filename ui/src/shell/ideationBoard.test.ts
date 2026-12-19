import { describe, expect, it } from 'vitest';
import {
  appendAuditEntry,
  collectBoardAudit,
  deriveShellFromCells,
  formatBoardMarkdownContext,
  type IdeationBoardState,
} from './ideationBoard';

describe('Miro-like Ideation Board (Cells -> Shell + Author/Decision Audit Log + AI/MCP Context)', () => {
  it('derives outer Shell silhouette and shared partition edges from touching cells', () => {
    const board: IdeationBoardState = {
      id: 'b1',
      name: 'Villa Concept',
      trackAuthors: true,
      currentAuthor: 'Ionut',
      cells: [
        {
          id: 'c1', name: 'Living', fn: 'Living',
          polygon: [[0, 0], [5, 0], [5, 4], [0, 4]],
          color: '#d8e9ff', status: 'approved',
          roomConfig: { doors: [{ side: 'east', width: 0.9 }], finishes: { floor: 'Oak parquet' } },
          auditLog: appendAuditEntry([], true, { author: 'Ionut', action: 'addCell', decision: 'South-facing living room' }),
        },
        {
          id: 'c2', name: 'Kitchen', fn: 'Kitchen',
          polygon: [[5, 0], [8, 0], [8, 4], [5, 4]],
          color: '#dcfce7', status: 'proposed',
          roomConfig: { windows: [{ side: 'north', width: 1.5 }] },
          auditLog: appendAuditEntry([], true, { author: 'Ana', action: 'addCell' }),
        },
      ],
      notes: [
        {
          id: 'n1', kind: 'decision', title: 'Structural grid', text: 'Use 5m + 3m bays',
          x: 1, y: 6, color: '#fde68a', status: 'approved', tags: ['structure'], linkedCellIds: ['c1', 'c2'],
          auditLog: appendAuditEntry([], true, { author: 'Ionut', action: 'addNote', decision: 'Approved 5m+3m grid' }),
        },
      ],
      edges: [],
    };

    const complex = deriveShellFromCells(board.cells);
    expect(complex.totalArea).toBeCloseTo(32, 2); // 20 + 12
    expect(complex.interiorEdges).toHaveLength(1); // shared edge at x=5
    expect(complex.shellEdges).toHaveLength(6); // outer perimeter edges

    // Audit filtering by author and decisions-only
    expect(collectBoardAudit(board)).toHaveLength(3);
    expect(collectBoardAudit(board, { author: 'Ana' })).toHaveLength(1);
    expect(collectBoardAudit(board, { onlyDecisions: true })).toHaveLength(2);

    // AI / MCP Markdown context includes rooms, decisions, and audit log
    const md = formatBoardMarkdownContext(board);
    expect(md).toContain('# Ideation Board: Villa Concept');
    expect(md).toContain('**Living**');
    expect(md).toContain('Approved 5m+3m grid');
  });

  it('skips audit log entries when trackAuthors is disabled', () => {
    const next = appendAuditEntry([], false, { author: 'User', action: 'addCell' });
    expect(next).toEqual([]);
  });
});
