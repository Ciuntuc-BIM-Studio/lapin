/**
 * Miro-like Ideation Canvas → Cell Complex → Shell + Author & Decision Audit Log + AI/MCP Context
 * (Section D extension: supports early architectural ideation, room configuration, logic diagrams,
 * and per-element author/decision tracking for coordination and project management).
 */

export type CellStatus = 'draft' | 'proposed' | 'approved' | 'locked';
export type NoteKind = 'note' | 'decision' | 'logicNode';
export type EdgeKind = 'adjacency' | 'flow' | 'dependency' | 'decision';

export interface AuditEntry {
  seq: number;
  timestamp: string;
  author: string;
  action: string;
  decision?: string;
  summary?: string;
  elementId?: string;
  elementName?: string;
  changes?: Record<string, { from?: unknown; to?: unknown }>;
}

export interface RoomConfig {
  doors?: { side?: string; width?: number; type?: string }[];
  windows?: { side?: string; width?: number; sill?: number }[];
  finishes?: { floor?: string; wall?: string; ceiling?: string };
  targetArea?: number;
}

export interface BoardCell {
  id: string;
  name: string;
  fn: string;
  polygon: [number, number][];
  color: string;
  status: CellStatus;
  roomConfig: RoomConfig;
  auditLog: AuditEntry[];
}

export interface BoardNote {
  id: string;
  kind: NoteKind;
  title: string;
  text: string;
  x: number;
  y: number;
  color: string;
  status: string;
  tags: string[];
  linkedCellIds: string[];
  auditLog: AuditEntry[];
}

export interface BoardEdge {
  id: string;
  fromId: string;
  toId: string;
  kind: EdgeKind;
  label: string;
  directed: boolean;
  auditLog: AuditEntry[];
}

export interface IdeationBoardState {
  id: string;
  name: string;
  trackAuthors: boolean;
  currentAuthor: string;
  cells: BoardCell[];
  notes: BoardNote[];
  edges: BoardEdge[];
}

export interface ShellEdge {
  a: [number, number];
  b: [number, number];
  length: number;
  role: 'shell' | 'partition';
  cellIds: string[];
}

export function polygonArea(poly: readonly [number, number][]): number {
  if (poly.length < 3) return 0;
  let sum = 0;
  for (let i = 0; i < poly.length; i++) {
    const [x0, y0] = poly[i];
    const [x1, y1] = poly[(i + 1) % poly.length];
    sum += x0 * y1 - x1 * y0;
  }
  return Math.abs(sum) * 0.5;
}

export function polygonCentroid(poly: readonly [number, number][]): [number, number] {
  if (poly.length === 0) return [0, 0];
  let sx = 0;
  let sy = 0;
  for (const [x, y] of poly) {
    sx += x;
    sy += y;
  }
  return [sx / poly.length, sy / poly.length];
}

function edgeKey(a: [number, number], b: [number, number]): string {
  const ax = Math.round(a[0] * 100);
  const ay = Math.round(a[1] * 100);
  const bx = Math.round(b[0] * 100);
  const by = Math.round(b[1] * 100);
  return ax < bx || (ax === bx && ay <= by) ? `${ax},${ay}|${bx},${by}` : `${bx},${by}|${ax},${ay}`;
}

/** Computes outer Shell silhouette edges and interior shared partition edges from touching cells. */
export function deriveShellFromCells(cells: readonly BoardCell[]): {
  shellEdges: ShellEdge[];
  interiorEdges: ShellEdge[];
  totalArea: number;
} {
  const map = new Map<string, { a: [number, number]; b: [number, number]; cellIds: string[] }>();
  let totalArea = 0;

  for (const cell of cells) {
    totalArea += polygonArea(cell.polygon);
    for (let i = 0; i < cell.polygon.length; i++) {
      const a = cell.polygon[i];
      const b = cell.polygon[(i + 1) % cell.polygon.length];
      if (Math.hypot(b[0] - a[0], b[1] - a[1]) < 1e-4) continue;
      const k = edgeKey(a, b);
      let rec = map.get(k);
      if (!rec) {
        rec = { a, b, cellIds: [] };
        map.set(k, rec);
      }
      if (!rec.cellIds.includes(cell.id)) rec.cellIds.push(cell.id);
    }
  }

  const shellEdges: ShellEdge[] = [];
  const interiorEdges: ShellEdge[] = [];
  for (const rec of map.values()) {
    const length = Math.hypot(rec.b[0] - rec.a[0], rec.b[1] - rec.a[1]);
    if (rec.cellIds.length === 1) {
      shellEdges.push({ a: rec.a, b: rec.b, length, role: 'shell', cellIds: rec.cellIds });
    } else {
      interiorEdges.push({ a: rec.a, b: rec.b, length, role: 'partition', cellIds: rec.cellIds });
    }
  }
  return { shellEdges, interiorEdges, totalArea };
}

export function appendAuditEntry(
  log: readonly AuditEntry[],
  trackAuthors: boolean,
  entry: Omit<AuditEntry, 'seq' | 'timestamp'>,
): AuditEntry[] {
  if (!trackAuthors) return [...log];
  return [
    ...log,
    {
      ...entry,
      seq: log.length + 1,
      timestamp: new Date().toISOString(),
    },
  ];
}

export function collectBoardAudit(
  board: IdeationBoardState,
  filter?: { author?: string; onlyDecisions?: boolean },
): AuditEntry[] {
  const out: AuditEntry[] = [];
  const add = (elId: string, elName: string, log: readonly AuditEntry[]) => {
    for (const e of log) {
      if (filter?.author && e.author.toLowerCase() !== filter.author.toLowerCase()) continue;
      if (filter?.onlyDecisions && !e.decision) continue;
      out.push({ ...e, elementId: elId, elementName: elName });
    }
  };
  for (const c of board.cells) add(c.id, c.name, c.auditLog);
  for (const n of board.notes) add(n.id, n.title, n.auditLog);
  for (const e of board.edges) add(e.id, e.label || e.kind, e.auditLog);
  return out.sort((a, b) => a.timestamp.localeCompare(b.timestamp));
}

export function formatBoardMarkdownContext(board: IdeationBoardState): string {
  const { shellEdges, interiorEdges, totalArea } = deriveShellFromCells(board.cells);
  const lines: string[] = [
    `# Ideation Board: ${board.name}`,
    `- Author/Decision tracking: ${board.trackAuthors ? 'enabled' : 'disabled'}`,
    `- Cells: ${board.cells.length} | Total area: ${totalArea.toFixed(2)} m² | Shell edges: ${shellEdges.length} | Partitions: ${interiorEdges.length}`,
    '',
    '## Cells (Rooms)',
    ...board.cells.map(
      (c) => `- **${c.name}** (${c.fn}, ${polygonArea(c.polygon).toFixed(2)} m², status: ${c.status})`,
    ),
  ];
  if (board.notes.length > 0) {
    lines.push('', '## Notes & Decisions');
    for (const n of board.notes) {
      lines.push(`- [${n.kind}] **${n.title}** (${n.status}): ${n.text}`);
    }
  }
  const audit = collectBoardAudit(board);
  if (audit.length > 0) {
    lines.push('', '## Author & Decision Audit Log');
    for (const a of audit) {
      lines.push(`- [${a.author}] ${a.action} on **${a.elementName}**${a.decision ? ` | Decision: ${a.decision}` : ''}`);
    }
  }
  return lines.join('\n');
}
