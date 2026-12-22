/** The support symbols shared by the plan, drawing and 3D views: solid for a placed support, hollow (dashed) for a derived one. */

import type { ReactNode } from 'react';
import { DERIVED_COLOUR, SUPPORT_COLOUR } from './nodeSupports';
import { t } from '../../i18n';

export interface GlyphProps {
  kind: string;
  x: number; y: number; size?: number;
  placed: boolean;
  label?: string | null;
  selected?: boolean;
  onSelect?: () => void;
}

/** One support glyph in screen pixels, apex at (x, y); `kind` fixed, pinned, roller, rollerAlongX, rollerAlongY or custom. */
export function SupportGlyph({ kind, x, y, size = 7, placed, label, selected = false, onSelect }: GlyphProps): ReactNode {
  const color = placed ? SUPPORT_COLOUR : DERIVED_COLOUR;
  const k = kind === 'roller' || kind === 'rollerZ' ? 'roller' : kind;
  const s = size;
  const common = {
    fill: 'none', stroke: color, strokeWidth: placed ? 2 : 1.4, strokeLinecap: 'round' as const, strokeLinejoin: 'round' as const,
    strokeDasharray: placed ? undefined : '3 2', opacity: placed ? 1 : 0.9,
  };
  const shapes: ReactNode[] = [];
  if (k === 'fixed') {
    shapes.push(<line key="base" x1={-1.2 * s} y1={0.55 * s} x2={1.2 * s} y2={0.55 * s} {...common} />);
    for (let i = -2; i <= 2; i++) shapes.push(<line key={`h${i}`} x1={i * 0.5 * s} y1={0.55 * s} x2={i * 0.5 * s - 0.4 * s} y2={1.15 * s} {...common} />);
    shapes.push(<line key="stem" x1={0} y1={0} x2={0} y2={0.55 * s} {...common} />);
  } else if (k === 'pinned') {
    shapes.push(<polyline key="tri" points={`${-s},${1.0 * s} 0,0 ${s},${1.0 * s} ${-s},${1.0 * s}`} {...common} />);
    shapes.push(<line key="ground" x1={-1.3 * s} y1={1.0 * s} x2={1.3 * s} y2={1.0 * s} {...common} />);
  } else if (k === 'roller' || k === 'rollerAlongX' || k === 'rollerAlongY') {
    shapes.push(<polyline key="tri" points={`${-s},${0.8 * s} 0,0 ${s},${0.8 * s} ${-s},${0.8 * s}`} {...common} />);
    shapes.push(<circle key="r1" cx={-0.45 * s} cy={1.08 * s} r={0.22 * s} {...common} />);
    shapes.push(<circle key="r2" cx={0.45 * s} cy={1.08 * s} r={0.22 * s} {...common} />);
    shapes.push(<line key="ground" x1={-1.3 * s} y1={1.38 * s} x2={1.3 * s} y2={1.38 * s} {...common} />);
    // Under the ground, as the tool's icons draw them: a double arrow when it slides along X, a circled dot (the way into the view) when it slides along Y.
    if (k === 'rollerAlongX') {
      shapes.push(<line key="slide" x1={-1.0 * s} y1={1.9 * s} x2={1.0 * s} y2={1.9 * s} {...common} />);
      shapes.push(<polyline key="slide-l" points={`${-0.6 * s},${1.6 * s} ${-1.0 * s},${1.9 * s} ${-0.6 * s},${2.2 * s}`} {...common} />);
      shapes.push(<polyline key="slide-r" points={`${0.6 * s},${1.6 * s} ${1.0 * s},${1.9 * s} ${0.6 * s},${2.2 * s}`} {...common} />);
    } else if (k === 'rollerAlongY') {
      shapes.push(<circle key="slide" cx={0} cy={1.95 * s} r={0.35 * s} {...common} />);
      shapes.push(<circle key="slide-dot" cx={0} cy={1.95 * s} r={0.06 * s} {...common} />);
    }
  } else {
    const zz = [-0.45, 0.45, -0.45, 0.45, -0.45, 0.45];
    const pts = Array.from({ length: 7 }, (_, i) => `${(i === 0 ? 0 : zz[i - 1]! * s).toFixed(2)},${(i * 0.14 * s).toFixed(2)}`);
    shapes.push(<polyline key="spring" points={pts.join(' ')} {...common} />);
    shapes.push(<line key="ground" x1={-1.2 * s} y1={0.95 * s} x2={1.2 * s} y2={0.95 * s} {...common} />);
  }
  return (
    <g className={`support-glyph${selected ? ' selected' : ''}`} transform={`translate(${x.toFixed(1)} ${y.toFixed(1)})`}
      data-support-kind={k} data-placed={String(placed)} data-overlay-hit={onSelect ? true : undefined}
      style={onSelect ? { pointerEvents: 'all', cursor: 'pointer' } : undefined}
      onPointerDown={onSelect ? (e) => selectOnPrimary(e, onSelect) : undefined}>
      {shapes}
      {label ? <text x={1.7 * s} y={-0.3 * s} fill={color} style={{ pointerEvents: 'none', font: '600 11px system-ui, sans-serif', paintOrder: 'stroke', stroke: 'var(--bg)', strokeWidth: 3 }} data-no-i18n>{label}</text> : null}
    </g>
  );
}

/** Only the primary button selects a support; the wheel and the middle button go on to the viewport (orbit, pan, zoom). */
export function selectOnPrimary(e: { button: number; stopPropagation: () => void }, onSelect: () => void): void {
  if (e.button !== 0) return;
  e.stopPropagation();
  onSelect();
}

export const supportKindTitle = (kind: string): string => {
  const k = kind === 'roller' || kind === 'rollerZ' ? 'Roller (allows X and Y)'
    : kind === 'rollerAlongX' ? 'Roller (allows X only)'
    : kind === 'rollerAlongY' ? 'Roller (allows Y only)'
    : kind === 'fixed' ? 'Fixed' : kind === 'pinned' ? 'Pinned' : 'Custom';
  return t(k, 'support');
};
