/**
 * A line type drawn: its dashes (paper mm) across a short line at a scale of pixels to a millimetre. A complex one (texts, marks,
 * runs; decision 1110) is drawn as the engine lays it for print (standards.lineTypePreview), so the sample is what prints.
 */

import { useEffect, useState } from 'react';
import { dashSegments, type LineElement } from './lineTypeModel';
import { previewLineType, type LinePreview } from './lineTypes';
import { drawingFontFamily, fontSizeOf } from '../../../viewport/drawingText';

export function LineSample({ dashes, elements, repeat, width = 150, scale = 4, stroke = 1.6, corner = false }: {
  dashes: number[]; elements?: LineElement[] | null; repeat?: number | null; width?: number; scale?: number; stroke?: number; corner?: boolean;
}) {
  if (elements && elements.length > 0) return <ComplexSample dashes={dashes} elements={elements} repeat={repeat} width={width} scale={scale} stroke={stroke} corner={corner} />;
  const segs = dashes.length >= 2 ? dashSegments(dashes, width / scale) : [[0, width / scale] as [number, number]];
  const d = segs.map(([a, b]) => `M${(a * scale).toFixed(2)} 6H${(b * scale).toFixed(2)}`).join('');
  return (
    <svg className="line-sample" width={width} height={12} viewBox={`0 0 ${width} 12`} aria-hidden="true" data-no-i18n>
      <path d={d} stroke="currentColor" strokeWidth={stroke} fill="none" />
    </svg>
  );
}

function ComplexSample({ dashes, elements, repeat, width, scale, stroke, corner }: {
  dashes: number[]; elements: LineElement[]; repeat?: number | null; width: number; scale: number; stroke: number; corner: boolean;
}) {
  const [laid, setLaid] = useState<LinePreview | null>(null);
  const length = width / scale - 2;
  const key = JSON.stringify([dashes, elements, repeat, length, corner]);
  useEffect(() => {
    let live = true;
    void previewLineType({ dashes, elements, repeat }, length, corner).then((r) => { if (live) setLaid(r); });
    return () => { live = false; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key]);
  // A straight sample as high as its widest element; one with a bend as high as the bend rises.
  const across = Math.max(1.5, ...elements.map((e) => (e.size ?? 2) / 2 + Math.abs(e.y ?? 0) + (e.kind === 'text' ? e.size : 0)));
  const height = Math.round(corner ? length * 0.2 * scale + 2 * across * scale + 4 : Math.max(12, 2 * across * scale + 4));
  const ox = scale;
  const oy = corner ? height - across * scale - 2 : height / 2;
  const P = (x: number, y: number) => `${(ox + x * scale).toFixed(2)} ${(oy - y * scale).toFixed(2)}`;
  const path = (pts: number[], close: boolean) => {
    let d = '';
    for (let i = 0; i + 1 < pts.length; i += 2) d += `${i === 0 ? 'M' : 'L'}${P(pts[i], pts[i + 1])}`;
    return close && d ? `${d}Z` : d;
  };
  return (
    <svg className="line-sample" width={width} height={height} viewBox={`0 0 ${width} ${height}`} aria-hidden="true" data-no-i18n data-line-preview>
      {laid?.fills.map((f, i) => <path key={`f${i}`} d={path(f, true)} fill="currentColor" stroke="none" />)}
      {laid && <path d={laid.strokes.map((s) => path(s, false)).join('')} stroke="currentColor" strokeWidth={stroke * 0.6} fill="none" strokeLinejoin="round" />}
      {laid?.texts.map((t, i) => {
        const [x, y] = [ox + t.x * scale, oy - t.y * scale];
        return (
          <text key={`t${i}`} x={x} y={y} fontSize={fontSizeOf(t.height * scale)} fontFamily={drawingFontFamily()} fill="currentColor"
            textAnchor={t.anchor === 'end' ? 'end' : t.anchor === 'middle' ? 'middle' : 'start'}
            transform={t.angle ? `rotate(${-t.angle} ${x} ${y})` : undefined}>{t.text}</text>
        );
      })}
    </svg>
  );
}
