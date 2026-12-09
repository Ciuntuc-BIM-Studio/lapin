/**
 * The in-place text editor (forum topic 409): where it opens over a text and how large, a new text's box from its style, a
 * side dragged as the engine takes it, and the words read back (lines as paragraphs, no formatting kept as none).
 */

import { describe, expect, it } from 'vitest';
import { boxOfEdit, editorGeometry, editorTop, MIN_FONT_PX, sideMoved } from './geometry';
import { docOfParas, isPlain, mergeRuns, parasOfText, plainOf, resultOfDoc, type RichPara } from './richText';
import type { TextBoxData, TextEdit } from './store';

const box: TextBoxData = {
  x: 2, y: 1.25, w: 0.8, h: 0.25, pitch: 0.35, lines: 1, angle: 0, width: null, height: 2.5, font: 'sans', bold: false, italic: false,
  color: '#000000', align: 'left', left: [2, 1.1], right: [2.8, 1.1],
};
const toScreen = (p: { x: number; y: number }) => ({ x: p.x * 100, y: 500 - p.y * 100 });

describe('the in-place editor', () => {
  it('opens over the text at its size: its capitals as high as the text\'s', () => {
    // 100 px a metre: a 0.25 m text's capitals are 25 px high, its font 25 / 0.718.
    const g = editorGeometry(box, toScreen, 100);
    expect(g.k).toBe(1);
    expect(g.fontPx).toBeCloseTo(25 / 0.718, 6);
    expect(g.lineHeightPx).toBeCloseTo(35, 6);
    expect([g.left, g.top]).toEqual([200, 375]);
    expect(g.widthPx).toBeNull();
    // The line box's top over the capitals' top: half its leading and the ascent over the capitals.
    expect(editorTop(g)).toBeLessThan(375);
  });

  it('shows a text too small to type into larger, its box with it', () => {
    const g = editorGeometry({ ...box, width: 1 }, toScreen, 10);
    expect(g.fontPx).toBeCloseTo(MIN_FONT_PX, 6);
    expect(g.k).toBeGreaterThan(1);
    expect(g.widthPx).toBeCloseTo(10 * g.k, 6);
  });

  it('opens a new text where it goes: its top a height over its point, its box as drawn', () => {
    const edit: TextEdit = { key: 1, id: null, viewId: 'v', initial: '', initialRich: null, host: 1,
      fresh: { viewId: 'v', at: { x: 1, y: 2 }, width: 3, defaults: { mm: 0.1, height: 2.5, font: 'sans', bold: false, italic: false, color: '#000000' } } };
    const b = boxOfEdit(edit, undefined)!;
    expect([b.x, b.y, b.h, b.width, b.natural]).toEqual([1, 2.25, 0.25, 3, false]);
    expect(boxOfEdit({ ...edit, fresh: { ...edit.fresh!, width: undefined } }, undefined)!.natural).toBe(true);
  });

  it('gives a dragged side as the engine takes it: that side, where it now is', () => {
    const right = sideMoved(box, 'right', 1.2);
    expect(right[0]).toBeCloseTo(3.2, 9);
    expect(right[1]).toBeCloseTo(1.1, 9);
    expect(sideMoved(box, 'left', 1.2)[0]).toBeCloseTo(1.6, 9);
    const turned = sideMoved({ ...box, angle: 90 }, 'right', 1.8);
    expect(turned[0]).toBeCloseTo(2.8, 9);
    expect(turned[1]).toBeCloseTo(2.1, 9);
  });

  it('reads its words back: lines as paragraphs, plain words keep no formatting', () => {
    const doc = docOfParas(parasOfText('First line\nSecond {sheet.number}'));
    expect(doc.content!.map((p) => p.type)).toEqual(['paragraph', 'paragraph']);
    expect(resultOfDoc(doc)).toEqual({ text: 'First line\nSecond {sheet.number}', rich: null });
    // Empty lines typed at the end are no part of it.
    expect(resultOfDoc(docOfParas(parasOfText('Note\n\n'))).text).toBe('Note');
  });
});

describe('the text\'s formatting and the editor\'s document (forum topic 409)', () => {
  const paras: RichPara[] = [
    { runs: [{ t: 'Area 12 m' }, { t: '2', sup: true }, { t: ' red', color: '#cc0000', b: true }, { t: ' big', height: 5, u: true }] },
    { runs: [{ t: 'first' }], list: 'bullet' },
    { runs: [{ t: 'nested' }], list: 'bullet', level: 1 },
    { runs: [{ t: 'one' }], list: 'number' },
    { runs: [{ t: 'indented, centred' }], align: 'center', level: 2 },
  ];

  it('goes to the editor and back the same', () => {
    const doc = docOfParas(paras);
    expect(doc.content!.map((n) => n.type)).toEqual(['paragraph', 'bulletList', 'orderedList', 'paragraph']);
    // The nested item a list inside the first item.
    expect(doc.content![1].content![0].content!.map((n) => n.type)).toEqual(['paragraph', 'bulletList']);
    expect(doc.content![3].attrs).toEqual({ textAlign: 'center', indent: 2 });
    const back = resultOfDoc(doc);
    expect(back.text).toBe('Area 12 m2 red big\nfirst\nnested\none\nindented, centred');
    expect(back.rich).toEqual(paras);
  });

  it('keeps no formatting for plain words, and merges runs formatted alike', () => {
    expect(isPlain(parasOfText('a\nb'))).toBe(true);
    expect(mergeRuns([{ t: 'a', b: true }, { t: 'b', b: true }, { t: '' }, { t: 'c' }])).toEqual([{ t: 'ab', b: true }, { t: 'c' }]);
    expect(plainOf(paras)).toContain('nested');
  });
});
