import { afterEach, describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { inScope, useScope } from '../platform/scope';
import { DEFAULT_SKETCH_COLOR, halftoneOf, halftoneOpacity, isSketchLine, scopeOpacity, sketchColorOf } from './halftone';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);
const nodes = (...ns: NodeDto[]) => new Map(ns.map((n) => [n.id, n]));

describe('the project halftone (forum topic 392)', () => {
  it('reads the brightness and the sketch colour off the project, the defaults without', () => {
    expect(halftoneOf(nodes())).toBe(50);
    expect(halftoneOf(nodes(node('p', 'IfcProject')))).toBe(50);
    expect(halftoneOf(nodes(node('p', 'IfcProject', { viewDefaults: { halftone: 80 } })))).toBe(80);
    expect(halftoneOf(nodes(node('p', 'IfcProject', { viewDefaults: { halftone: 400 } })))).toBe(100);
    expect(sketchColorOf(nodes(node('p', 'IfcProject')))).toBe(DEFAULT_SKETCH_COLOR);
    expect(sketchColorOf(nodes(node('p', 'IfcProject', { viewDefaults: { sketchColor: '#00AAFF' } })))).toBe('#00aaff');
    expect(sketchColorOf(nodes(node('p', 'IfcProject', { viewDefaults: { sketchColor: 'red' } })))).toBe(DEFAULT_SKETCH_COLOR);
  });

  it('fades 3D as the engine does, an edit scope keeping its 18 % at the default', () => {
    expect(halftoneOpacity(50)).toBe(0.35);
    expect(halftoneOpacity(0)).toBe(0.6);
    expect(halftoneOpacity(100)).toBe(0.12);
    expect(scopeOpacity(50)).toBe(0.18);
    expect(scopeOpacity(100)).toBeLessThan(0.18);
    expect(scopeOpacity(0)).toBeGreaterThan(0.18);
  });

  it('takes a board\'s drawn lines as its sketch, not the construction lines or a coloured one', () => {
    expect(isSketchLine(node('d', 'IfcAnnotation', { layer: '0' }))).toBe(true);
    expect(isSketchLine(node('d', 'IfcAnnotation', { layer: '0', role: 'draft' }))).toBe(false);
    expect(isSketchLine(node('d', 'IfcAnnotation', { layer: 'CONSTRUCTION' }))).toBe(false);
    expect(isSketchLine(node('d', 'IfcAnnotation', { layer: '0', color: '#ff0000' }))).toBe(false);
  });
});

describe('picking inside an edit scope', () => {
  afterEach(() => useScope.setState({ scope: null }));

  it('takes anything outside a scope; inside one only what it includes, a part by its owner', () => {
    const ns = nodes(node('w', 'IfcWall'), node('d', 'IfcAnnotation', { viewId: 'v' }), node('s', 'IfcSlab'));
    expect(inScope('s', ns)).toBe(true);
    expect(inScope('grid#A', ns)).toBe(true);
    useScope.setState({ scope: { id: 'x', label: 'x', includes: (n) => n.id === 'w' || n.props.viewId === 'v' } });
    expect(inScope('w', ns)).toBe(true);
    expect(inScope('w#layer1', ns)).toBe(true);
    expect(inScope('d', ns)).toBe(true);
    expect(inScope('s', ns)).toBe(false);
    expect(inScope('grid#A', ns)).toBe(false);
  });
});
