import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { averageColour, imagesWithoutAverage, watchImageAverages } from './imageAverage';

const node = (id: string, type: string, props: Record<string, unknown>): NodeDto => ({ id, type, name: id, parentId: null, px: 0, py: 0, props } as unknown as NodeDto);

describe('averageColour (GitHub issue #236)', () => {
  it('a 2 × 2 image of known pixels gives its average', () => {
    // Red, green, blue and white: (255+0+0+255)/4, (0+255+0+255)/4, (0+0+255+255)/4 = 127.5 each, rounded to 128.
    const px = [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 255];
    expect(averageColour(px)).toBe('#808080');
    // Two brick reds and two mortar greys: 180, 141, 122.5 → 123.
    expect(averageColour([160, 82, 45, 255, 160, 82, 45, 255, 200, 200, 200, 255, 200, 200, 200, 255])).toBe('#b48d7b');
  });

  it('see-through pixels count for nothing, and an image all see-through has none', () => {
    expect(averageColour([160, 82, 45, 255, 0, 0, 0, 0, 255, 255, 255, 0, 160, 82, 45, 255])).toBe('#a0522d');
    // Half see-through counts half: (255·1 + 0·0.5) / 1.5 = 170.
    expect(averageColour([255, 255, 255, 255, 0, 0, 0, 127.5])).toBe('#aaaaaa');
    expect(averageColour([10, 20, 30, 0])).toBeNull();
    expect(averageColour([])).toBeNull();
  });
});

describe('imagesWithoutAverage', () => {
  const nodes = new Map<string, NodeDto>([
    ['m1', node('m1', 'IfcMaterial', { textureImage: 'i1', normalImage: 'i3' })],
    ['m2', node('m2', 'IfcMaterial', { textureImage: 'i1' })],
    ['m3', node('m3', 'IfcMaterial', { textureImage: 'i2' })],
    ['i1', node('i1', 'LapinImage', { mime: 'image/png', data: 'AAA' })],
    ['i2', node('i2', 'LapinImage', { mime: 'image/jpeg', data: 'BBB', average: '#123456' })],
    ['i3', node('i3', 'LapinImage', { mime: 'image/png', data: 'CCC' })],
  ]);

  it('lists the textures without an average once each, not relief maps nor those with one', () => {
    expect(imagesWithoutAverage(nodes)).toEqual([{ id: 'i1', mime: 'image/png', data: 'AAA' }]);
    expect(imagesWithoutAverage(nodes, new Set(['i1']))).toEqual([]);
  });

  it('sends the averages it works out in one call, and tries each image once', async () => {
    let listener: ((n: Map<string, NodeDto>) => void) | null = null;
    const sent: Record<string, string>[] = [];
    watchImageAverages((fn) => { listener = fn; }, async (a) => { sent.push(a); }, async () => '#a0522d');
    listener!(nodes);
    await new Promise((r) => setTimeout(r, 0));
    expect(sent).toEqual([{ i1: '#a0522d' }]);
    // The step undone (the image without its average again): not sent a second time.
    listener!(new Map(nodes));
    await new Promise((r) => setTimeout(r, 0));
    expect(sent).toHaveLength(1);
  });
});
