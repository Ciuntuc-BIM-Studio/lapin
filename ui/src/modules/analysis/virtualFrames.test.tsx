import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { VirtualFrames } from './VirtualFrames';
import type { FlatSlabFramesDto } from './checks';

/**
 * Issue #120: a flat slab's checks show its virtual frames and their column and middle strips (EN 1992-1-1 Annex I). The reading is
 * analysis.check's for a 250 mm slab on 3 × 3 columns at 6 × 5 m: the first column line along x, up to its second support.
 */
const reading: FlatSlabFramesDto = {
  p: 15.474, combination: 'uls/0Ov7NxTIP1efXHDrR4myj1', combinationName: '1.35 G1 + 1.35 G2 + 1.5 Q-A:West + 1.5 Q-A:East', spanish: false, walls: false, unevenSpans: false, reason: null,
  frames: [{
    axis: 'x', line: 1, lines: 3, width: 2.7, spans: [6, 6],
    sections: [
      { kind: 'exterior', support: 1, total: 56.404, column: { width: 1.45, m: 27.23, as: 3.133 }, middle: { width: 1.25, m: 13.537, as: 2.721 }, concentrated: null, halfWidth: null, limit: null, over: null },
      { kind: 'span', support: 1, total: 97.767, column: { width: 1.45, m: 40.455, as: 4.703 }, middle: { width: 1.25, m: 31.285, as: 3.611 }, concentrated: null, halfWidth: null, limit: null, over: null },
      { kind: 'interior', support: 2, total: 131.609, column: { width: 1.45, m: 63.536, as: 7.525 }, middle: { width: 1.25, m: 31.586, as: 3.646 }, concentrated: 12.376, halfWidth: 0.625, limit: null, over: null },
    ],
  }],
};

const text = (f: FlatSlabFramesDto) => renderToStaticMarkup(<VirtualFrames f={f} />).replace(/<\/(div|p|td|th|summary|tr)>/g, '\n').replace(/<[^>]+>/g, '');

describe('a flat slab\'s virtual frames (issue #120)', () => {
  it('shows each section\'s total moment, its two strips and the bars over the interior column', () => {
    const lines = text(reading).split('\n').filter(Boolean);
    expect(lines).toContain('p = 15.47 kN/m² · 1.35 G1 + 1.35 G2 + 1.5 Q-A:West + 1.5 Q-A:East');
    expect(lines).toContain('Frame along x, column line 1 of 3: 2.7 m wide');
    const at = lines.indexOf('Support 2');
    expect(lines.slice(at, at + 9)).toEqual([
      'Support 2', 'M = 131.61 kN·m',
      '63.54 kN·m/m', '7.53 cm²/m', 'b = 1.45 m',
      '31.59 kN·m/m', '3.65 cm²/m', 'b = 1.25 m',
      'Over the column, within 0.63 m of its line: 12.4 cm²/m',
    ]);
    expect(lines).toContain('Span 1–2');
  });

  it('says why there are none where the columns make no grid', () => {
    const out = text({ ...reading, reason: 'grid', frames: [] });
    expect(out).toContain('The columns make no rectangular grid, so there are no virtual frames.');
    expect(out).not.toContain('Top steel at supports');
  });
});
