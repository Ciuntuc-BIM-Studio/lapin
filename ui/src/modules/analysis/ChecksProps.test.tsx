import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { AxisLengths } from './ChecksProps';
import type { LengthsDto } from './checks';

/**
 * Found in the review of the change for GitHub #273 (pull request 351): once αcr had been worked out, a concrete column's
 * properties hid the length its checks used. The reading is analysis.check's for a corner column of a 6 m × 4 m frame with
 * Buckling lengths From αcr.
 */
describe("a concrete column's used length once αcr has been worked out", () => {
  const y = { used: 3.666, source: 'restraints', how: 'unbraced, EN 1992-1-1 5.8.3.2(3) eq. 5.16: k1 = 0.10, k2 = 0.15', kL: 2.465, alpha: 3.028, alphaCr: 327.16, mode: 2 };
  const z = { used: 3.771, source: 'restraints', how: 'unbraced, EN 1992-1-1 5.8.3.2(3) eq. 5.16: k1 = 0.10, k2 = 0.22', kL: 2.465, alpha: 3.062, alphaCr: 319.872, mode: 1 };
  const lengths: LengthsDto = { fromAlpha: true, informative: true, combination: 'uls/permanent', combinationName: '1.35 G1', y, z };

  it('shows it, from 5.8.3.2, beside the αcr one that is only shown', () => {
    const html = renderToStaticMarkup(<AxisLengths name="Strong axis (y-y)" a={y} l={lengths} />);
    expect(html).toContain('3.67 m (5.8.3.2)');
    expect(html).toContain('3.03 m (αcr = 327.16, mode 2)');
  });
});
