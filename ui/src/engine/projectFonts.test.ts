import { describe, expect, it } from 'vitest';
import { faceDescriptors, fontChanges, keptFonts, touchesFonts } from './projectFonts';
import { refusedLine, sizeText } from '../modules/core/ProjectFontsPanel';
import type { Diff, NodeDto } from './protocol';

const node = (id: string, type: string, props: Record<string, unknown> = {}) =>
  ({ id, type, name: id, parentId: null, px: 0, py: 0, props, editable: false, module: 'core', storeyId: null }) as unknown as NodeDto;

const diff = (over: Partial<Diff>) => ({ version: 1, reset: false, nodes: [], removedNodes: [], edges: [], removedEdges: [], render: [], renderRemoved: [], state: null, relations: [], removedRelations: [], ...over }) as unknown as Diff;

/** The fonts a project keeps, drawn on screen from their files (decision 1860). */
describe('project fonts on screen', () => {
  const nodes = new Map<string, NodeDto>([
    ['w', node('w', 'IfcWall')],
    ['f1', node('f1', 'LapinFont', { sha256: 'aaa', faces: [{ family: 'Nimbus Sans', style: 'Regular', weight: 400 }, { family: 'Nimbus Sans', style: 'Bold Italic', weight: 700, italic: true, index: 1 }] })],
    ['f2', node('f2', 'LapinFont', { sha256: '', faces: [{ family: 'Broken' }] })],
  ]);

  it('reads the fonts the project keeps from its nodes, each with a file', () => {
    expect(keptFonts(nodes).map((f) => [f.id, f.sha, f.faces.length])).toEqual([['f1', 'aaa', 2]]);
  });

  it('registers what is new and takes out what went', () => {
    const wanted = keptFonts(nodes);
    expect(fontChanges([], wanted).add.map((f) => f.sha)).toEqual(['aaa']);
    expect(fontChanges(['aaa'], wanted)).toEqual({ add: [], remove: [] });
    expect(fontChanges(['aaa', 'old'], wanted).remove).toEqual(['old']);
  });

  it('looks again only when a diff may change the fonts', () => {
    expect(touchesFonts(diff({ nodes: [node('w', 'IfcWall')] }), new Set(['f1']))).toBe(false);
    expect(touchesFonts(diff({ reset: true }), new Set())).toBe(true);
    expect(touchesFonts(diff({ nodes: [nodes.get('f1')!] }), new Set())).toBe(true);
    expect(touchesFonts(diff({ removedNodes: ['f1'] }), new Set(['f1']))).toBe(true);
  });

  it('gives each face its weight and slant', () => {
    expect(faceDescriptors({ family: 'X', weight: 700, italic: true })).toEqual({ weight: '700', style: 'italic' });
    expect(faceDescriptors({ family: 'X' })).toEqual({ weight: '400', style: 'normal' });
  });

  it('says what a load refused, and a file\'s size', () => {
    expect(refusedLine({ added: [{}], refused: [] })).toBeNull();
    expect(refusedLine({ refused: [{ name: 'a.ttf', reason: 'A.' }, { name: 'b.ttf', reason: 'B.' }] })).toBe('A. B.');
    expect(sizeText(2048)).toBe('2 KB');
    expect(sizeText(3 * 1024 * 1024)).toBe('3.0 MB');
  });
});
