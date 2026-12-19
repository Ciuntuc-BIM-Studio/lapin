/**
 * Unified command prompt, coordinate/keyword input parser, and command history
 * (forum topic 498, in-app report #247).
 */

export type PromptInput =
  | { kind: 'absolute'; x: number; y: number; z?: number }
  | { kind: 'relative'; dx: number; dy: number; dz?: number }
  | { kind: 'polar'; distance: number; angleDeg: number }
  | { kind: 'distance'; value: number }
  | { kind: 'keyword'; token: string };

export function parsePromptInput(raw: string): PromptInput | null {
  const s = raw.trim();
  if (!s) return null;

  // Polar relative: @dist<angle
  const polar = /^@(-?\d+(?:\.\d+)?)<(-?\d+(?:\.\d+)?)$/.exec(s);
  if (polar) {
    return { kind: 'polar', distance: Number(polar[1]), angleDeg: Number(polar[2]) };
  }

  // Cartesian relative: @dx,dy[,dz]
  if (s.startsWith('@')) {
    const parts = s.slice(1).split(',').map((p) => Number(p.trim()));
    if ((parts.length === 2 || parts.length === 3) && parts.every(Number.isFinite)) {
      return { kind: 'relative', dx: parts[0], dy: parts[1], ...(parts.length === 3 ? { dz: parts[2] } : {}) };
    }
  }

  // Absolute Cartesian: x,y[,z]
  if (s.includes(',')) {
    const parts = s.split(',').map((p) => Number(p.trim()));
    if ((parts.length === 2 || parts.length === 3) && parts.every(Number.isFinite)) {
      return { kind: 'absolute', x: parts[0], y: parts[1], ...(parts.length === 3 ? { z: parts[2] } : {}) };
    }
  }

  // Plain numeric distance
  const num = Number(s);
  if (Number.isFinite(num)) {
    return { kind: 'distance', value: num };
  }

  return { kind: 'keyword', token: s };
}

export class CommandHistory {
  private readonly entries: string[] = [];
  private cursor = 0;
  private readonly maxEntries: number;

  constructor(maxEntries = 100) {
    this.maxEntries = maxEntries;
  }

  record(entry: string): void {
    const clean = entry.trim();
    if (!clean) return;
    if (this.entries[this.entries.length - 1] !== clean) {
      this.entries.push(clean);
      if (this.entries.length > this.maxEntries) this.entries.shift();
    }
    this.cursor = this.entries.length;
  }

  prev(): string | null {
    if (this.entries.length === 0) return null;
    if (this.cursor > 0) this.cursor--;
    return this.entries[this.cursor] ?? null;
  }

  next(): string | null {
    if (this.cursor < this.entries.length - 1) {
      this.cursor++;
      return this.entries[this.cursor];
    }
    this.cursor = this.entries.length;
    return '';
  }

  all(): readonly string[] {
    return this.entries;
  }
}
