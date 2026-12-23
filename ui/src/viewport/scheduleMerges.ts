/**
 * The table editor's merged cells (forum topic 121): the engine sends them with the grid (`merges`, worked out as the drawing
 * merges them); a merged cell spans its rows (`rowSpan`), the cells under it are left out, and a text typed in it goes into
 * every row it spans, in one step.
 */

export interface CellMerge { row: number; column: number; rows: number }

export interface MergeLayout {
  /** The rows a cell spans when it is merged over the rows under it (1: an ordinary cell). */
  span: (row: number, column: number) => number;
  /** Whether a cell is under a merged one (not drawn). */
  covered: (row: number, column: number) => boolean;
}

export function mergeLayout(merges: CellMerge[] | undefined): MergeLayout {
  const spans = new Map<string, number>();
  const under = new Set<string>();
  for (const m of merges ?? []) {
    if (!(m.rows > 1)) continue;
    spans.set(`${m.row}:${m.column}`, m.rows);
    for (let k = 1; k < m.rows; k++) under.add(`${m.row + k}:${m.column}`);
  }
  return { span: (r, c) => spans.get(`${r}:${c}`) ?? 1, covered: (r, c) => under.has(`${r}:${c}`) };
}

/** The keys of the rows a cell stands for: its own, or each row a merged cell spans. */
export function spannedKeys(rows: { key: string }[], row: number, span: number): string[] {
  return rows.slice(row, row + Math.max(1, span)).map((r) => r.key);
}
