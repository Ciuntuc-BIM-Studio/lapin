/** Printing a sheet draws its pens at their paper widths, as the PDF does, whatever thin lines says (issue #281). */

import { afterEach, describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { DrawingLayer } from './DrawingLayer';
import { setDisplay } from '../app/display';

const pens = [{ layer: 'Cut', stroke: '#ff0000', fill: null, width: 2, segments: [0, 0, 10, 0] }, { layer: 'Cut', stroke: '#000000', fill: null, width: 0.5, segments: [0, 5, 10, 5] }];
// As printSheet draws a sheet: 10 units per paper mm, a sheet's pens at scale 1000.
const print = () => renderToStaticMarkup(<svg><DrawingLayer drawing={{ pens, scale: 1000 }} toScreen={(p) => ({ x: p.x * 10, y: p.y * 10 })} pxPerMetre={10} widths="paper" /></svg>);

describe('printing a sheet', () => {
  afterEach(() => setDisplay({ thinLines: false }));
  it('keeps a 2 mm pen 2 mm on paper, thin lines or not', () => {
    for (const thin of [false, true]) {
      setDisplay({ thinLines: thin });
      const html = print();
      expect(html).toContain('stroke-width="20"');
      expect(html).toContain('stroke-width="5"');
    }
  });
});
