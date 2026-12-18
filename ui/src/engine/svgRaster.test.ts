import { describe, expect, it } from 'vitest';
import { SVG_MAX_PIXELS, SVG_MAX_PX, SVG_MIN_PX, isSvgName, sizedSvg, svgRasterSize } from './svgRaster';

// SVG pictures (forum topic 562, decision PLACEHOLDER-SVG): rasterised by the browser at print resolution for their size on paper.
describe('svgRasterSize', () => {
  it('makes 600 dpi at the size on paper, in the SVG’s proportions', () => {
    // 40 mm wide: 945 px; a 2 : 1 logo, half as high.
    expect(svgRasterSize(200, 100, 40)).toEqual({ width: 945, height: 473 });
  });
  it('keeps a small logo’s longer side at 512 px at least', () => {
    expect(svgRasterSize(100, 100, 5)).toEqual({ width: SVG_MIN_PX, height: SVG_MIN_PX });
    const tall = svgRasterSize(50, 100, 5);
    expect(tall.height).toBe(SVG_MIN_PX);
    expect(tall.width).toBe(256);
  });
  it('caps a large one at 4096 px a side and twelve million pixels', () => {
    expect(svgRasterSize(400, 100, 1000)).toEqual({ width: SVG_MAX_PX, height: 1024 });
    const square = svgRasterSize(100, 100, 1000);
    expect(square.width * square.height).toBeLessThanOrEqual(SVG_MAX_PIXELS);
    expect(square.width).toBe(square.height);
  });
});

describe('sizedSvg', () => {
  it('sets the root’s pixel size and keeps its viewBox', () => {
    const s = sizedSvg('<?xml version="1.0"?><svg xmlns="http://www.w3.org/2000/svg" width="40mm" height=\'20mm\' viewBox="0 0 40 20"><rect width="40" height="20"/></svg>', 800, 400, 151, 75.5);
    expect(s).toContain('<svg width="800" height="400" xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 20">');
    expect(s).not.toContain('mm');
    expect(s).toContain('<rect width="40" height="20"/>');
  });
  it('gives a viewBox from its own size when it has none, so it scales rather than crops', () => {
    expect(sizedSvg('<svg width="100" height="50"><circle r="5"/></svg>', 1000, 500, 100, 50))
      .toBe('<svg width="1000" height="500" viewBox="0 0 100 50"><circle r="5"/></svg>');
  });
});

describe('isSvgName', () => {
  it('knows an SVG by its name', () => {
    expect(isSvgName('Logo.SVG')).toBe(true);
    expect(isSvgName('logo.png')).toBe(false);
  });
});
