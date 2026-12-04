import { afterEach, describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { besidePoint, clampPalette, FOLLOW_OFFSET, Palette } from './MethodPalette';
import { barMethods, methodsOf, methodTitle, type DrawMethods } from '../platform/drawMethods';
import { chainMethods, chainMode, CHAIN_METHODS, setChainMode } from '../modules/core/chainTool';
import { EllipseShapeBar, FloorShapeBar, PLAIN_OUTLINE_METHODS, PlainShapeBar, useOutlineShape } from '../viewport/outlineShape';
import { plineMethods } from '../viewport/cad/PlineOptions';
import { rectangleMethods } from '../viewport/cad/RectangleOptions';
import { findCommand, useCad } from '../viewport/cad/session';
import { setPrefs } from '../app/prefs';

const ids = (m: DrawMethods) => m.get().items.map((i) => i.id);

describe('the drawing methods palette (forum topic 352, decision 1021)', () => {
  afterEach(() => {
    useOutlineShape.setState({ shape: 'polygon', arcs: false });
    useCad.setState({ plineArc: false, rectRotated: false });
    setPrefs({ methodPaletteFolded: false, methodPaletteFollow: false, methodPalettePos: null });
  });

  it('gives a chain tool its Line and four Arc methods, chosen through its own mode', () => {
    const m = chainMethods('test.chain');
    expect(ids(m)).toEqual(['line', 'arc', 'arcCenter', 'arcTangent', 'arcTanTanPt']);
    expect(m.get().on).toEqual(['line']);
    m.choose('arcTangent');
    expect(chainMode('test.chain')).toBe('arcTangent');
    expect(m.get().on).toEqual(['arcTangent']);
    m.choose('nonsense');
    expect(chainMode('test.chain')).toBe('arcTangent');
    setChainMode('test.chain', 'line');
    expect(CHAIN_METHODS.map((c) => c.label)).toContain('Arc (2 Tangents + Pt)');
  });

  it('finds an outline tool\'s methods by its bar, Arcs offered while drawing a polygon', () => {
    const plain = methodsOf({ options: PlainShapeBar });
    expect(plain).toBe(PLAIN_OUTLINE_METHODS);
    expect(ids(plain!)).toEqual(['polygon', 'rectangle', 'rotated', 'circle', 'inside', 'drawn', 'room', 'arcs']);
    expect(ids(methodsOf({ options: EllipseShapeBar })!)).toContain('ellipse');
    expect(ids(methodsOf({ options: FloorShapeBar })!)).toEqual(expect.arrayContaining(['ellipse', 'building']));
    plain!.choose('arcs');
    expect(useOutlineShape.getState().arcs).toBe(true);
    expect(plain!.get().on).toEqual(['polygon', 'arcs']);
    plain!.choose('rectangle');
    expect(useOutlineShape.getState().shape).toBe('rectangle');
    expect(ids(plain!)).not.toContain('arcs');
    // An id the bar does not offer changes nothing.
    plain!.choose('building');
    expect(useOutlineShape.getState().shape).toBe('rectangle');
  });

  it('shows nothing for a tool without methods; a tool\'s own methods come before its bar\'s', () => {
    expect(methodsOf(null)).toBeNull();
    expect(methodsOf({})).toBeNull();
    const Bar = () => null;
    expect(methodsOf({ options: Bar })).toBeNull();
    const own = chainMethods('test.own');
    barMethods(Bar, PLAIN_OUTLINE_METHODS);
    expect(methodsOf({ options: Bar })).toBe(PLAIN_OUTLINE_METHODS);
    expect(methodsOf({ options: Bar, methods: own })).toBe(own);
  });

  it('gives PLINE Line and Arc, and in arc mode the arc\'s options, with their keys', () => {
    expect(findCommand('PLINE')?.methods).toBe(plineMethods);
    expect(ids(plineMethods)).toEqual(['line', 'arc']);
    expect(plineMethods.get().on).toEqual(['line']);
    useCad.setState({ plineArc: true });
    expect(ids(plineMethods)).toEqual(['line', 'arc', 'A', 'D', 'S', 'R', 'CE']);
    expect(plineMethods.get().on).toEqual(['arc']);
    expect(plineMethods.get().items.map((i) => i.key)).toEqual(['L', 'A', 'A', 'D', 'S', 'R', 'CE']);
  });

  it('gives RECTANGLE Corners and Rotated, the way chosen kept for the next one (forum topic 353)', () => {
    expect(findCommand('RECTANGLE')?.methods).toBe(rectangleMethods);
    expect(ids(rectangleMethods)).toEqual(['corners', 'rotated']);
    expect(rectangleMethods.get().on).toEqual(['corners']);
    rectangleMethods.choose('rotated');
    expect(useCad.getState().rectRotated).toBe(true);
    expect(rectangleMethods.get().on).toEqual(['rotated']);
    expect(rectangleMethods.get().items.map((i) => i.key)).toEqual(['C', 'R']);
  });

  it('says each method\'s name, what it asks for and its key', () => {
    const arcs = PLAIN_OUTLINE_METHODS.get().items.find((i) => i.id === 'arcs')!;
    expect(methodTitle(arcs)).toBe('Arcs: The next edges are arcs, each going on tangent from the edge before (Space)');
    expect(methodTitle(CHAIN_METHODS[0])).toBe('Line: Straight pieces, each end the start of the next');
  });

  it('stands inside the window, beside the point clicked or on its other side at the edge', () => {
    const win = { w: 1000, h: 800 }, size = { w: 200, h: 40 };
    expect(clampPalette({ x: -50, y: 900 }, size, win)).toEqual({ x: 4, y: 756 });
    expect(besidePoint({ x: 100, y: 100 }, size, win)).toEqual({ x: 100 + FOLLOW_OFFSET, y: 100 + FOLLOW_OFFSET });
    expect(besidePoint({ x: 900, y: 790 }, size, win)).toEqual({ x: 900 - FOLLOW_OFFSET - 200, y: 790 - FOLLOW_OFFSET - 40 });
  });

  it('draws an icon button for each method, the one on pressed, with fold, follow and close', () => {
    const html = renderToStaticMarkup(<Palette methods={chainMethods('test.render')} />);
    for (const id of ['line', 'arc', 'arcCenter', 'arcTangent', 'arcTanTanPt']) expect(html).toContain(`data-method="${id}"`);
    expect(html).toMatch(/data-method="line" aria-pressed="true"/);
    expect(html).toContain('data-action="method-fold"');
    expect(html).toContain('data-action="method-follow"');
    expect(html).toContain('data-action="method-close"');
    expect(html).toContain('role="toolbar"');
  });

  it('offers Parallel and Perpendicular to a tool that draws straight segments (forum topic 358)', () => {
    const html = renderToStaticMarkup(<Palette methods={chainMethods('test.render')} refs />);
    expect(html).toContain('data-method="ref-parallel"');
    expect(html).toContain('data-method="ref-perpendicular"');
    expect(renderToStaticMarkup(<Palette methods={chainMethods('test.render')} />)).not.toContain('ref-parallel');
  });

  it('folds to one icon, the method on', () => {
    const html = renderToStaticMarkup(<Palette methods={PLAIN_OUTLINE_METHODS} look={{ folded: true, follow: false }} />);
    expect(html).not.toContain('data-method=');
    expect(html).toContain('data-action="method-unfold"');
    expect(html).toContain('Polygon: Click the corners');
  });

  it('keeps its settings as preferences, a bad position dropped', () => {
    setPrefs({ methodPalettePos: { x: 10, y: Number.NaN } as never });
    setPrefs({ methodPaletteFollow: true });
    return import('../app/prefs').then(({ usePrefs }) => {
      expect(usePrefs.getState().methodPalettePos).toBeNull();
      expect(usePrefs.getState().methodPaletteFollow).toBe(true);
      expect(usePrefs.getState().methodPalette).toBe(true);
    });
  });
});
