import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { CAP_HEIGHT, drawingFontFamily, fontSizeOf, middleDrop } from './drawingText';

describe('a drawing text on screen as the PDF prints it', () => {
  it('has the engine\'s cap height: one value, the engine\'s TextMeasure.CapHeight', () => {
    const cs = readFileSync(new URL('../../../engine/src/Platform/Lapin.Drawing/TextMeasure.cs', import.meta.url), 'utf8');
    const m = /public const double CapHeight = ([0-9.]+);/.exec(cs);
    expect(m).not.toBeNull();
    expect(CAP_HEIGHT).toBe(Number(m![1]));
  });

  it('sizes the font from the height as the PDF does: 2.5 mm capitals are a 3.48 mm font', () => {
    expect(fontSizeOf(2.5)).toBeCloseTo(3.482, 3);
    expect(fontSizeOf(2.5) * CAP_HEIGHT).toBeCloseTo(2.5);
  });

  it('prints in Helvetica, Times only for "times"', () => {
    expect(drawingFontFamily('sans')).toMatch(/^Helvetica, Arial/);
    expect(drawingFontFamily('serif')).toMatch(/^Helvetica/);
    expect(drawingFontFamily('mono')).toMatch(/^Helvetica/);
    expect(drawingFontFamily(undefined)).toMatch(/^Helvetica/);
    expect(drawingFontFamily('times')).toMatch(/Times/);
  });

  it('draws an installed font by its name before Helvetica (decision 1601)', () => {
    expect(drawingFontFamily('Inter')).toBe('"Inter", Helvetica, Arial, sans-serif');
    expect(drawingFontFamily('My "Font"')).toBe('"My Font", Helvetica, Arial, sans-serif');
  });

  it('centres a text on its point by its capitals: the baseline half its height lower', () => {
    expect(middleDrop(2.5, 'middle')).toBeCloseTo(1.25);
    expect(middleDrop(2.5, 'bottom')).toBe(0);
  });
});
