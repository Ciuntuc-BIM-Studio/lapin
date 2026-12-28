import { describe, expect, it } from 'vitest';
import { nextVisualStyle } from './visualStyle';

describe('visual style', () => {
  it('cycles shaded, edges, X-ray, wireframe, hidden line and round', () => {
    expect(nextVisualStyle('shaded')).toBe('edges');
    expect(nextVisualStyle('edges')).toBe('xray');
    expect(nextVisualStyle('xray')).toBe('wireframe');
    expect(nextVisualStyle('wireframe')).toBe('hidden');
    expect(nextVisualStyle('hidden')).toBe('shaded');
  });
});

import { styleName, xraySwitched } from './visualStyle';

describe('X-ray over a style (forum topic 551)', () => {
  it('goes back to the style it was switched on over', () => {
    expect(xraySwitched('wireframe')).toBe('xray');
    expect(xraySwitched('xray')).toBe('wireframe');
    expect(xraySwitched('shaded')).toBe('xray');
    expect(xraySwitched('xray')).toBe('shaded');
  });
  it('also when the style button cycled into it', () => {
    expect(nextVisualStyle('edges')).toBe('xray');
    expect(xraySwitched('xray')).toBe('edges');
  });
  it('names the styles', () => {
    expect(styleName('edges')).toBe('shaded with edges');
    expect(styleName('hidden')).toBe('hidden line');
  });
});
