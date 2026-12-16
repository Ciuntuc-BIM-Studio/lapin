import { describe, expect, it } from 'vitest';
import { groupHeight, hexOf, keyOut, nameOf, widthFor } from './billboardPicture';

describe('a billboard\'s picture (in-app idea #312)', () => {
  it('stands at its group\'s height, as wide as its proportion says, named after its file', () => {
    expect(groupHeight('plant')).toBe(6);
    expect(groupHeight('unknown')).toBe(1.75);
    expect(widthFor(1.75, 2.5)).toBe(0.7);
    expect(widthFor(6, 0.001)).toBe(40);
    expect(nameOf('Birch tree.png')).toBe('Birch tree');
    expect(nameOf(undefined)).toBe('Picture');
    expect(hexOf(255, 0, 16)).toBe('#ff0010');
  });

  it('makes a colour see-through, its near shades half way, the rest kept', () => {
    // White, near-white, light grey, red.
    const px = new Uint8ClampedArray([255, 255, 255, 255, 250, 252, 249, 255, 235, 235, 235, 255, 200, 20, 20, 255]);
    expect(keyOut(px, [255, 255, 255], 10)).toBe(2);
    expect(px[3]).toBe(0);
    expect(px[7]).toBe(0);
    // 20 off: between the tolerance and twice it, half see-through.
    expect(px[11]).toBe(255);
    expect(px[15]).toBe(255);
    const grey = new Uint8ClampedArray([240, 240, 240, 255]);
    keyOut(grey, [255, 255, 255], 10);
    expect(grey[3]).toBe(128);
  });
});
