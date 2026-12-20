/**
 * A space layout as the engine reads it (`architecture.readLayout`; docs/plan-space-layout.md, decisions 3581–3591), and how it
 * is drawn: the colours of its spaces, the strokes of its roles, a storey's picture. Shared by the notebook's `[layout]` cell
 * (scripting) and the plan view's Space layout tool (stage 2).
 */

export type XY = [number, number];

export interface LayoutDiagnostic { line: number; col: number; message: string }
export interface LayoutSpace {
  id: string; kind: 'room' | 'stair' | 'outdoor'; function: string; name: string; target?: number | null; area: number;
  rects: [number, number, number, number][]; outline: XY[][]; seed: XY; connected: boolean;
  /** A shaped storey's space (poly blocks): its rings, corners with the rise of each side after (0: straight). */
  rings?: { points: XY[]; rises: number[]; hole: boolean }[];
}
/** A boundary between two spaces; an arc's rise (its sagitta, positive bulging left of a → b) on a shaped storey. */
export interface LayoutSegment { a: XY; b: XY; low: string; high: string; role: string; override: boolean; rise?: number }
export interface LayoutStorey {
  name: string;
  bounds?: [number, number, number, number] | null;
  roomArea: number;
  outdoorArea: number;
  spaces: LayoutSpace[];
  segments: LayoutSegment[];
  runs: { a: XY; b: XY; role: string; key: string; length: number; rise?: number }[];
  /** Polygon blocks on it (poly): its spaces are drawn from their outlines, not cells; the grid's gestures leave it. */
  shaped?: boolean;
  silhouette: { loops: { points: XY[]; hole: boolean; area: number }[]; area: number; tees: XY[] };
  below?: { storey: string; terraces: { points: XY[]; area: number; outdoor: string[] }[]; cantilevers: { points: XY[]; area: number }[] };
}
/** What `architecture.readLayout` answers. */
export interface LayoutRead {
  ok: boolean;
  errors: LayoutDiagnostic[];
  warnings: LayoutDiagnostic[];
  axes: { x: { name: string; at: number }[]; y: { name: string; at: number }[] };
  storeys: LayoutStorey[];
  /** The module positions snap to (m), the programme, the spaces locked (stage 2), the text written back the one way. */
  module?: number;
  programme?: { id: string; kind: 'room' | 'stair' | 'outdoor'; function: string; name: string; target?: number | null; declared: boolean; locked?: boolean }[];
  locked?: string[];
  title?: string | null;
  /** The brief, summarised (`brief P: …` lines): what each storey is asked to hold, and the roof asked for. */
  brief?: LayoutBrief;
  /** Where the layout's grid lies in the project (`frame:`): its origin (m) and angle (degrees anticlockwise); absent on the project's own axes. */
  frame?: LayoutFrame | null;
}

/** A layout's frame as the engine resolved it (`ucs`: read from the project's UCS). */
export interface LayoutFrame { x: number; y: number; angle: number; ucs: boolean }

/** A layout point (its grid, m) in the project's plan. */
export function placeInPlan(f: LayoutFrame | null | undefined, p: { x: number; y: number }): { x: number; y: number } {
  if (!f) return p;
  const a = (f.angle * Math.PI) / 180;
  const [c, s] = [Math.cos(a), Math.sin(a)];
  return { x: f.x + p.x * c - p.y * s, y: f.y + p.x * s + p.y * c };
}

/** A point of the project's plan in the layout's grid (m). */
export function placeInGrid(f: LayoutFrame | null | undefined, p: { x: number; y: number }): { x: number; y: number } {
  if (!f) return p;
  const a = (-f.angle * Math.PI) / 180;
  const [c, s] = [Math.cos(a), Math.sin(a)];
  const [dx, dy] = [p.x - f.x, p.y - f.y];
  return { x: dx * c - dy * s, y: dx * s + dy * c };
}

/** One item of a storey's brief: so many spaces of a function, each about `area` m² net when given. */
export interface BriefItem { word: string; kind: 'room' | 'stair' | 'outdoor'; function?: string | null; count: number; area?: number | null }
/** The brief as `architecture.readLayout` read it from the layout's `brief …` lines. */
export interface LayoutBrief { storeys: { storey: string; line: number; text: string; items: BriefItem[] }[]; roof?: string | null }

/** The roles' strokes in the drawing (decision 3582's table): width in screen pixels, colour, dash. */
export const ROLE_STYLE: Record<string, { width: number; color: string; dash?: string; double?: boolean }> = {
  shell: { width: 3.5, color: 'var(--ink, #222)' },
  structural: { width: 2.5, color: '#8a8a8a' },
  partition: { width: 1.2, color: 'var(--ink, #222)' },
  open: { width: 1, color: '#888', dash: '2 3' },
  glazed: { width: 2, color: '#3b82f6', double: true },
  railing: { width: 1.2, color: 'var(--ink, #222)', dash: '6 2' },
};

/** A colour per space, the same at every drawing: outdoor spaces green, the stair grey, the rooms from a soft palette by their id. */
export function spaceColor(s: Pick<LayoutSpace, 'id' | 'kind'>): string {
  if (s.kind === 'outdoor') return '#cfe8c4';
  if (s.kind === 'stair') return '#d9d9d9';
  const palette = ['#f6d6a8', '#cfe0f5', '#f3c9c9', '#e3d5f2', '#d4ecea', '#f5ecb8', '#e8d3c0', '#d0d9f0'];
  let h = 0;
  for (const c of s.id) h = (h * 31 + c.charCodeAt(0)) >>> 0;
  return palette[h % palette.length];
}

/** What the cell's SVG draws for a storey, in drawing units (metres, y up turned down for the screen). */
export interface LayoutPicture {
  viewBox: string;
  scale: number;
  cells: { x: number; y: number; w: number; h: number; fill: string; id: string }[];
  silhouette: string[];
  terraces: string[];
  lines: { x1: number; y1: number; x2: number; y2: number; role: string }[];
  labels: { x: number; y: number; text: string; sub: string }[];
  axes: { name: string; x1: number; y1: number; x2: number; y2: number; at: 'x' | 'y' }[];
}

const path = (pts: XY[]): string => pts.map(([x, y], i) => `${i ? 'L' : 'M'}${x} ${-y}`).join(' ') + ' Z';

/** The picture of one storey: its cells, the silhouette (and what it leaves uncovered below), boundaries by role, names and areas, the axes. */
export function layoutPicture(read: LayoutRead, storey: number): LayoutPicture | null {
  const s = read.storeys[storey];
  if (!s) return null;
  const xs = [...s.spaces.flatMap((x) => x.rects.flatMap((r) => [r[0], r[2]])), ...read.axes.x.map((a) => a.at)];
  const ys = [...s.spaces.flatMap((x) => x.rects.flatMap((r) => [r[1], r[3]])), ...read.axes.y.map((a) => a.at)];
  if (!xs.length || !ys.length) return null;
  const [x0, x1, y0, y1] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
  const pad = Math.max(x1 - x0, y1 - y0) * 0.08 + 0.5;
  const cells = s.spaces.flatMap((sp) => sp.rects.map(([a, b, c, d]) => ({ x: a, y: -d, w: c - a, h: d - b, fill: spaceColor(sp), id: sp.id })));
  return {
    viewBox: `${x0 - pad} ${-y1 - pad} ${x1 - x0 + 2 * pad} ${y1 - y0 + 2 * pad}`,
    scale: Math.max(x1 - x0, y1 - y0) + 2 * pad,
    cells,
    silhouette: s.silhouette.loops.map((l) => path(l.points)),
    terraces: (s.below?.terraces ?? []).map((t) => path(t.points)),
    lines: s.segments.filter((g) => g.role !== 'none' && g.role !== 'shell').map((g) => ({ x1: g.a[0], y1: -g.a[1], x2: g.b[0], y2: -g.b[1], role: g.role })),
    labels: s.spaces.map((sp) => ({
      x: sp.seed[0], y: -sp.seed[1], text: sp.name,
      sub: `${sp.area.toFixed(1)} m²${sp.target ? ` / ${sp.target}` : ''}`,
    })),
    axes: [
      ...read.axes.x.map((a) => ({ name: a.name, x1: a.at, y1: -y0 + pad * 0.6, x2: a.at, y2: -y1 - pad * 0.6, at: 'x' as const })),
      ...read.axes.y.map((a) => ({ name: a.name, x1: x0 - pad * 0.6, y1: -a.at, x2: x1 + pad * 0.6, y2: -a.at, at: 'y' as const })),
    ],
  };
}

/** Points along a side from a to b (m), an arc when rise (its sagitta, positive bulging left) is not 0: a and b included. */
export function sidePoints(a: { x: number; y: number }, b: { x: number; y: number }, rise = 0, n = 24): { x: number; y: number }[] {
  if (!rise) return [a, b];
  const [dx, dy] = [b.x - a.x, b.y - a.y];
  const c = Math.hypot(dx, dy);
  if (c < 1e-9) return [a, b];
  const s = Math.abs(rise);
  const r = (c * c / 4 + s * s) / (2 * s);
  const [lx, ly] = [-dy / c, dx / c];
  const apex = { x: (a.x + b.x) / 2 + lx * rise, y: (a.y + b.y) / 2 + ly * rise };
  const centre = { x: apex.x - lx * Math.sign(rise) * r, y: apex.y - ly * Math.sign(rise) * r };
  const sweep = 4 * Math.atan(s / (c / 2));
  const a0 = Math.atan2(a.y - centre.y, a.x - centre.x);
  const step = -Math.sign(rise) * sweep;
  const out = [];
  for (let i = 0; i <= n; i++) {
    const t = a0 + (step * i) / n;
    out.push(i === 0 ? a : i === n ? b : { x: centre.x + r * Math.cos(t), y: centre.y + r * Math.sin(t) });
  }
  return out;
}
