/**
 * Align and distribute's host modes (docs/plan-hosting.md H2; forum topic 413): when the whole selection is hosted along one wall
 * (doors, windows, openings, devices, wall-hung pieces), they are spread and lined up by their places on it rather than by their
 * boxes in the view: **Space evenly** (equal gaps between edges, the outer two stay), **Distribute centres** (equal spacing between
 * middles), **Align** sills, heads or centres to the first selected one's, and **Match offset** (the first one's distance from the
 * start of the clear span it is in and its height, copied to the others, each in its own span). Applied by host.move: one undo step.
 *
 * Pure: what host.of says of each, and the host's clear spans.
 */

/** What host.of says of an element hosted along a wall. */
export interface HostedItem {
  id: string;
  host: string;
  along: number;
  width: number;
  /** A sill over what it is measured from, or a mount (to where `mountAt` says). */
  height: number;
  tall: number;
  mountAt?: string;
  /** The face it is on: `left`, `right`, or `inside` a wall. */
  face?: string;
}

export type HostArrangeMode = 'spaceEvenly' | 'distributeCentres' | 'alignSills' | 'alignHeads' | 'alignCentres' | 'matchOffset';

export interface HostMove { id: string; along?: number; height?: number }

/** The bottom of an element over what its height is measured from (a mount to its centre or top brought to its bottom). */
const bottomOf = (i: HostedItem): number => i.height - (i.mountAt === 'centre' ? i.tall / 2 : i.mountAt === 'top' ? i.tall : 0);
/** The height that puts its bottom at `b`. */
const heightFor = (i: HostedItem, b: number): number => b + (i.mountAt === 'centre' ? i.tall / 2 : i.mountAt === 'top' ? i.tall : 0);

/** How many a mode needs: three to space or distribute, two to align or match. */
export const hostFewest = (mode: HostArrangeMode): number => (mode === 'spaceEvenly' || mode === 'distributeCentres' ? 3 : 2);

/**
 * Where each goes. Space evenly and Distribute centres need one host (the selection in the order along it); Align and Match offset
 * take the first as the reference and move the others. `spans`: each host's clear spans (for Match offset; a host missing from it
 * counts from its start). Only those that move are returned.
 */
export function hostArrangeMoves(items: readonly HostedItem[], mode: HostArrangeMode, spans: ReadonlyMap<string, readonly [number, number][]> = new Map()): HostMove[] {
  if (items.length < hostFewest(mode)) return [];
  const round = (v: number) => Math.round(v * 1e9) / 1e9;
  const out: HostMove[] = [];
  const ref = items[0];
  switch (mode) {
    case 'spaceEvenly': case 'distributeCentres': {
      if (new Set(items.map((i) => i.host)).size > 1) return [];
      const sorted = [...items].sort((a, b) => a.along - b.along);
      const first = sorted[0], last = sorted[sorted.length - 1];
      if (mode === 'distributeCentres') {
        const step = (last.along - first.along) / (sorted.length - 1);
        sorted.forEach((i, k) => out.push({ id: i.id, along: first.along + step * k }));
      } else {
        const sizes = sorted.reduce((t, i) => t + i.width, 0);
        const gap = ((last.along + last.width / 2) - (first.along - first.width / 2) - sizes) / (sorted.length - 1);
        let at = first.along - first.width / 2;
        for (const i of sorted) { out.push({ id: i.id, along: at + i.width / 2 }); at += i.width + gap; }
      }
      break;
    }
    case 'alignSills': for (const i of items) out.push({ id: i.id, height: heightFor(i, bottomOf(ref)) }); break;
    case 'alignHeads': for (const i of items) out.push({ id: i.id, height: heightFor(i, bottomOf(ref) + ref.tall - i.tall) }); break;
    case 'alignCentres': for (const i of items) out.push({ id: i.id, height: heightFor(i, bottomOf(ref) + ref.tall / 2 - i.tall / 2) }); break;
    case 'matchOffset': {
      const spanStart = (i: HostedItem) => (spans.get(i.host) ?? []).find(([a, b]) => i.along >= a - 1e-6 && i.along <= b + 1e-6)?.[0] ?? 0;
      const offset = (ref.along - ref.width / 2) - spanStart(ref);
      for (const i of items) out.push({ id: i.id, along: spanStart(i) + offset + i.width / 2, height: heightFor(i, bottomOf(ref)) });
      break;
    }
  }
  const byId = new Map(items.map((i) => [i.id, i]));
  return out.map((m) => {
    const i = byId.get(m.id)!;
    const along = m.along != null && Math.abs(m.along - i.along) > 1e-9 ? round(m.along) : undefined;
    const height = m.height != null && Math.abs(m.height - i.height) > 1e-9 ? round(m.height) : undefined;
    return { id: m.id, ...(along != null ? { along } : {}), ...(height != null ? { height } : {}) };
  }).filter((m) => m.along != null || m.height != null);
}
