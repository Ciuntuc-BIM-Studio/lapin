/**
 * Create similar for drafting (in-app report #235, decision 1196): a drafted shape's own command (a line LINE, a polyline PLINE, a
 * rectangle RECTANGLE, a spline SPLINE, a circle CIRCLE, an arc ARC, an ellipse ELLIPSE, a hatch HATCH), set up like the shape: its
 * layer, its role, its fill, its own colour, pen and line type (the shapes drawn take them; `drafting.draw`'s color, weight and
 * lineType), a hatch's pattern and scale; a text the Text tool in its style; a dimension the Dimension tool at its kind. CS, the
 * Modify ribbon's Create similar and the right-click menu all start it.
 */
import type { NodeDto } from '../../engine/protocol';
import type { DrawFill } from '../../viewport/cad/drawFill';

export interface DraftPen { color?: string; weight?: number; lineType?: string }

export interface DraftSimilar {
  /** The command line's command. */
  command: string;
  layer?: string;
  role?: string;
  /** The fill new shapes take (none: null). */
  fill?: DrawFill | null;
  pen?: DraftPen;
  /** RECTANGLE drawn by three clicks, turned (a rectangle not square to the axes). */
  rectRotated?: boolean;
  /** HATCH's pattern and scale. */
  pattern?: string;
  hatchScale?: number;
}

type Pt = [number, number];
const isRect = (pts: Pt[]): { rotated: boolean } | null => {
  if (pts.length !== 4) return null;
  for (let i = 0; i < 4; i++) {
    const [a, b, c] = [pts[i], pts[(i + 1) % 4], pts[(i + 2) % 4]];
    const u = [b[0] - a[0], b[1] - a[1]], v = [c[0] - b[0], c[1] - b[1]];
    const lu = Math.hypot(u[0], u[1]), lv = Math.hypot(v[0], v[1]);
    if (lu < 1e-9 || lv < 1e-9 || Math.abs(u[0] * v[0] + u[1] * v[1]) / (lu * lv) > 1e-6) return null;
  }
  const d = [pts[1][0] - pts[0][0], pts[1][1] - pts[0][1]];
  return { rotated: Math.abs(d[0]) > 1e-9 && Math.abs(d[1]) > 1e-9 };
};

const str = (v: unknown) => (typeof v === 'string' && v ? v : undefined);
const num = (v: unknown) => (typeof v === 'number' && Number.isFinite(v) ? v : undefined);

/** What Create similar starts for a drafted shape or hatch; null for any other annotation (a text, a dimension: their own tools). */
export function draftSimilar(node: NodeDto): DraftSimilar | null {
  if (node.type !== 'IfcAnnotation' || node.props.predefinedType !== 'DRAFT') return null;
  const p = node.props;
  const layer = str(p.layer) ?? '0';
  const pen: DraftPen = {};
  if (str(p.color)) pen.color = str(p.color);
  if (num(p.weight)) pen.weight = num(p.weight);
  if (str(p.lineType)) pen.lineType = str(p.lineType);
  const hatch = p.hatch as { pattern?: string; scale?: number } | undefined;
  if (hatch && typeof hatch === 'object') {
    return { command: 'HATCH', layer, pattern: str(hatch.pattern) ?? 'LINES45', hatchScale: num(hatch.scale) ?? 1 };
  }
  const shape = p.shape as { type?: string; pts?: Pt[]; closed?: boolean; bulges?: number[] } | undefined;
  if (!shape?.type) return null;
  const infill = p.infill as { pattern?: string; scale?: number; angle?: number; background?: string; fillOpacity?: number; wipeout?: boolean; frame?: string } | undefined;
  const fill: DrawFill | null = infill && typeof infill === 'object'
    ? { pattern: str(infill.pattern) ?? 'SOLID', scale: num(infill.scale), angle: num(infill.angle), background: str(infill.background) ?? null, ...(num(infill.fillOpacity) != null ? { fillOpacity: num(infill.fillOpacity) } : {}), ...(infill.wipeout === true ? { wipeout: true, ...(infill.frame === 'on' ? { frame: 'on' as const } : {}) } : {}) }
    : null;
  const base = { layer, role: str(p.role) ?? '', fill, ...(Object.keys(pen).length ? { pen } : {}) };
  switch (shape.type) {
    case 'line': return { command: 'LINE', ...base };
    case 'polyline': {
      const rect = shape.closed && !(shape.bulges ?? []).some((b) => Math.abs(b) > 1e-12) ? isRect(shape.pts ?? []) : null;
      return rect ? { command: 'RECTANGLE', ...base, rectRotated: rect.rotated } : { command: 'PLINE', ...base };
    }
    case 'spline': return { command: 'SPLINE', ...base };
    case 'circle': return { command: 'CIRCLE', ...base };
    case 'arc': return { command: 'ARC', ...base };
    case 'ellipse': return { command: 'ELLIPSE', ...base };
    default: return null;
  }
}
