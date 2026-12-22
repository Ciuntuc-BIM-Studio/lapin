import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { SupportGlyph, selectOnPrimary, supportKindTitle } from './SupportGlyphs';
import { SupportOption } from './SupportOption';
import { useClip3d } from '../../viewport/section3d';
import { SupportNodesDrawing, SupportNodesPlan, Supports3D } from './SupportOverlays';
import { presetStates, supportToolId, useSupportsCache, useSupportView, useViewAnnotations } from './nodeSupports';

/** The support symbols and the tool bar: a placed support draws solid with its kind, a derived one dashed, and both carry the click target. */
describe('support glyphs', () => {
  it('draws fixed, pinned, roller and custom shapes, placed solid and derived dashed', () => {
    const placed = renderToStaticMarkup(<SupportGlyph kind="fixed" x={10} y={20} placed label="S1" onSelect={() => {}} />);
    expect(placed).toContain('data-support-kind="fixed"');
    expect(placed).toContain('data-placed="true"');
    expect(placed).toContain('data-overlay-hit="true"');
    expect(placed).not.toContain('stroke-dasharray');
    expect(placed).toContain('S1');
    const derived = renderToStaticMarkup(<SupportGlyph kind="roller" x={10} y={20} placed={false} label="PF 1" />);
    expect(derived).toContain('data-support-kind="roller"');
    expect(derived).toContain('data-placed="false"');
    expect(derived).toContain('stroke-dasharray="3 2"');
    expect(derived).not.toContain('data-overlay-hit');
    expect(renderToStaticMarkup(<SupportGlyph kind="pinned" x={0} y={0} placed />)).toContain('data-support-kind="pinned"');
    expect(renderToStaticMarkup(<SupportGlyph kind="custom" x={0} y={0} placed />)).toContain('data-support-kind="custom"');
  });

  it('draws a roller that slides along X with a double arrow under its ground and one that slides along Y with a circled dot, the plain roller with neither', () => {
    const plain = renderToStaticMarkup(<SupportGlyph kind="roller" x={0} y={0} placed />);
    const alongX = renderToStaticMarkup(<SupportGlyph kind="rollerAlongX" x={0} y={0} placed />);
    const alongY = renderToStaticMarkup(<SupportGlyph kind="rollerAlongY" x={0} y={0} placed />);
    expect(alongX).toContain('data-support-kind="rollerAlongX"');
    expect(alongY).toContain('data-support-kind="rollerAlongY"');
    expect(plain.match(/<circle/g)).toHaveLength(2);
    expect(plain.match(/<polyline/g)).toHaveLength(1);
    expect(alongX.match(/<circle/g)).toHaveLength(2);
    expect(alongX.match(/<polyline/g)).toHaveLength(3);
    expect(alongY.match(/<circle/g)).toHaveLength(4);
    expect(alongY.match(/<polyline/g)).toHaveLength(1);
  });

  it('names each kind as its tool does', () => {
    expect(supportKindTitle('roller')).toBe('Roller (allows X and Y)');
    expect(supportKindTitle('rollerAlongX')).toBe('Roller (allows X only)');
    expect(supportKindTitle('rollerAlongY')).toBe('Roller (allows Y only)');
  });

  it('renders every developed-section occurrence of derived, placed and snap markers', () => {
    const at = [4.5, 0.5, 0.25];
    const nodes = new Map();
    const dofs = presetStates('pinned');
    const data = {
      supports: [{ id: 'S1', name: 'S1', at, hostId: null, hostName: null, node: 'N', nodeAt: at, detached: false, overrides: null, kind: 'pinned', held: 3, dofs, springs: [null, null, null, null, null, null], compressionOnly: false }],
      derived: [{ node: 'N', at, storeyId: 's', kind: 'pinned', source: null, name: 'PF 1800×1800', hostId: null }],
      nodes: [{ node: 'N', at, storeyId: 's', placed: null }],
    };
    // zustand's SSR snapshot reads the initial state object; seed only the fields this render reads and restore them afterwards.
    const session = useSession.getInitialState() as unknown as Record<string, unknown>;
    const cache = useSupportsCache.getInitialState() as unknown as Record<string, unknown>;
    const supportView = useSupportView.getInitialState() as unknown as Record<string, unknown>;
    const ui = useUi.getInitialState() as unknown as Record<string, unknown>;
    const saved = [session.nodes, cache.data, cache.at, supportView.show, ui.tool];
    session.nodes = nodes; cache.data = data; cache.at = nodes; supportView.show = true; ui.tool = supportToolId('pinned');
    try {
      const html = renderToStaticMarkup(<SupportNodesDrawing
        toScreen={(p) => ({ x: p.x * 10, y: p.y * 10 })}
        toWorld={(x, y) => ({ x, y })}
        scale={10}
        view={{ id: 'section' }}
        drawing={{
          developed: true,
          frames: [
            { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], x0: 0, x1: 5, clip: { from: 0, to: 1 } },
            { origin: [5, 0, 0], right: [0, 1, 0], up: [0, 0, 1], dir: [-1, 0, 0], x0: 5, x1: 10, clip: { from: 0, to: 1 } },
          ],
        }}
      />);
      expect(html).toContain('data-supports="4"');
      expect(html.match(/data-placed="false"/g)).toHaveLength(2);
      expect(html.match(/data-placed="true"/g)).toHaveLength(2);
      expect(html.match(/r="4"/g)).toHaveLength(2);
      expect(html.match(/translate\(45\.0 2\.5\)/g)).toHaveLength(2);
      expect(html.match(/translate\(55\.0 2\.5\)/g)).toHaveLength(2);
      expect(html.match(/cx="45\.0" cy="2\.5"/g)).toHaveLength(1);
      expect(html.match(/cx="55\.0" cy="2\.5"/g)).toHaveLength(1);
    } finally {
      [session.nodes, cache.data, cache.at, supportView.show, ui.tool] = saved;
    }
  });

  it('draws a beam\'s axis in each section or developed piece that shows it while the Support tool is on, and none seen end on', () => {
    const data = {
      supports: [], derived: [], nodes: [],
      bars: [{ id: 'beam', name: 'B1', storeyId: 's', points: [[0, 0.5, 2], [9, 0.5, 2]] }],
    };
    const nodes = new Map();
    const session = useSession.getInitialState() as unknown as Record<string, unknown>;
    const cache = useSupportsCache.getInitialState() as unknown as Record<string, unknown>;
    const supportView = useSupportView.getInitialState() as unknown as Record<string, unknown>;
    const ui = useUi.getInitialState() as unknown as Record<string, unknown>;
    const saved = [session.nodes, cache.data, cache.at, supportView.show, ui.tool];
    session.nodes = nodes; cache.data = data; cache.at = nodes; supportView.show = false; ui.tool = supportToolId('fixed');
    try {
      const html = renderToStaticMarkup(<SupportNodesDrawing
        toScreen={(p) => ({ x: p.x * 10, y: p.y * 10 })}
        toWorld={(x, y) => ({ x, y })}
        scale={10}
        view={{ id: 'section' }}
        drawing={{
          developed: true,
          frames: [
            // Looking along y: the beam runs across it, from x = 0 to 5 of this piece.
            { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], x0: 0, x1: 5, clip: { from: 0, to: 1 } },
            // Looking along x: the beam is seen end on.
            { origin: [5, 0, 0], right: [0, 1, 0], up: [0, 0, 1], dir: [-1, 0, 0], x0: 5, x1: 10, clip: { from: 0, to: 1 } },
          ],
        }}
      />);
      expect(html.match(/class="support-axis"/g)).toHaveLength(1);
      expect(html).toContain('points="0.0,20.0 50.0,20.0"');
    } finally {
      [session.nodes, cache.data, cache.at, supportView.show, ui.tool] = saved;
    }
  });

  it('draws no support symbol in a view whose Visibility / Graphics hides Supports, the toggle on or not; the Support tool\'s snap markers stay (decision 4302)', () => {
    const at = [4.5, 0.5, 0.25];
    const nodes = new Map();
    const data = {
      supports: [{ id: 'S1', name: 'S1', at, hostId: null, hostName: null, node: 'N', nodeAt: at, detached: false, overrides: null, kind: 'pinned', held: 3, dofs: presetStates('pinned'), springs: [null, null, null, null, null, null], compressionOnly: false }],
      derived: [{ node: 'N', at, storeyId: 's', kind: 'fixed', source: null, name: 'PF 180×180', hostId: null }],
      nodes: [{ node: 'N', at, storeyId: 's', placed: null }],
      bars: [],
    };
    const session = useSession.getInitialState() as unknown as Record<string, unknown>;
    const cache = useSupportsCache.getInitialState() as unknown as Record<string, unknown>;
    const supportView = useSupportView.getInitialState() as unknown as Record<string, unknown>;
    const ui = useUi.getInitialState() as unknown as Record<string, unknown>;
    const views = useViewAnnotations.getInitialState() as unknown as Record<string, unknown>;
    const saved = [session.nodes, cache.data, cache.at, supportView.show, ui.tool, views.hidden];
    session.nodes = nodes; cache.data = data; cache.at = nodes; supportView.show = true; ui.tool = null;
    const drawing = () => renderToStaticMarkup(<SupportNodesDrawing toScreen={(p) => ({ x: p.x * 10, y: p.y * 10 })} toWorld={(x, y) => ({ x, y })} scale={10} view={{ id: 'section' }}
      drawing={{ developed: false, frame: { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0] } }} />);
    const plan = (id: string | null) => renderToStaticMarkup(<SupportNodesPlan toScreen={(p) => ({ x: p.x * 10, y: p.y * 10 })} toWorld={(x, y) => ({ x, y })} scale={10} rotation={0} view={{ id, storeyId: 's' }} />);
    const cam = new THREE.PerspectiveCamera(60, 1.6, 0.1, 100);
    cam.position.set(4.5, -10, 2);
    cam.lookAt(4.5, 0.5, 0.25);
    cam.updateMatrixWorld();
    const in3d = () => renderToStaticMarkup(<Supports3D camera={{ current: cam }} canvas={{ current: { getBoundingClientRect: () => ({ width: 800, height: 500 }) } as HTMLElement }} />);
    try {
      // Shown by every view while no view's graphics say otherwise (a project made before).
      views.hidden = {};
      expect(drawing()).toContain('data-support-kind="fixed"');
      expect(plan('plan')).toContain('PF 180×180');
      expect(in3d()).toContain('data-supports="2"');
      // Hidden in the section, the plan and {3D}: the hidden view wins over the toggle; other views keep them.
      views.hidden = { section: ['supports'], plan: ['dimensions', 'supports'], '3d': ['supports'] };
      expect(drawing()).not.toContain('support-glyph');
      expect(plan('plan')).not.toContain('PF 180×180');
      expect(plan('other')).toContain('PF 180×180');
      expect(plan(null)).toContain('PF 180×180');
      expect(in3d()).not.toContain('support-glyph');
      // Another category hidden leaves them.
      views.hidden = { plan: ['dimensions'] };
      expect(plan('plan')).toContain('PF 180×180');
      // The Support tool keeps its snap markers where the view hides the symbols, so supports can still be placed.
      views.hidden = { section: ['supports'] };
      supportView.show = null; ui.tool = supportToolId('fixed');
      const tool = drawing();
      expect(tool).not.toContain('support-glyph');
      expect(tool).toContain('r="4"');
    } finally {
      [session.nodes, cache.data, cache.at, supportView.show, ui.tool, views.hidden] = saved;
    }
  });

  it('draws a long beam\'s axis in 3D only as far as the view\'s clipping planes keep it (review of the pull request)', () => {
    const data = { supports: [], derived: [], nodes: [], bars: [{ id: 'beam', name: 'B1', storeyId: 's', points: [[0, 0, 3], [24, 0, 3]] }] };
    const cam = new THREE.PerspectiveCamera(60, 1.6, 0.1, 100);
    cam.position.set(12, -20, 3);
    cam.up.set(0, 0, 1);
    cam.lookAt(12, 0, 3);
    cam.updateMatrixWorld();
    const [width, height] = [800, 500];
    const screen = (p: number[]) => { const v = new THREE.Vector3(p[0]!, p[1]!, p[2]!).project(cam); return `${(((v.x + 1) / 2) * width).toFixed(1)},${(((1 - v.y) / 2) * height).toFixed(1)}`; };
    const nodes = new Map();
    const session = useSession.getInitialState() as unknown as Record<string, unknown>;
    const cache = useSupportsCache.getInitialState() as unknown as Record<string, unknown>;
    const supportView = useSupportView.getInitialState() as unknown as Record<string, unknown>;
    const ui = useUi.getInitialState() as unknown as Record<string, unknown>;
    const clip = useClip3d.getInitialState() as unknown as Record<string, unknown>;
    const saved = [session.nodes, cache.data, cache.at, supportView.show, ui.tool, clip.planes];
    session.nodes = nodes; cache.data = data; cache.at = nodes; supportView.show = false; ui.tool = supportToolId('fixed');
    const draw = () => renderToStaticMarkup(<Supports3D camera={{ current: cam }} canvas={{ current: { getBoundingClientRect: () => ({ width, height }) } as HTMLElement }} />);
    try {
      clip.planes = [];
      expect(draw()).toContain(`points="${screen([0, 0, 3])} ${screen([24, 0, 3])}"`);
      // A section box that keeps x ≤ 10 (three.js: a point is kept where normal·p + constant ≥ 0).
      clip.planes = [{ normal: [-1, 0, 0], constant: 10 }];
      const cut = draw();
      expect(cut).toContain(`points="${screen([0, 0, 3])} ${screen([10, 0, 3])}"`);
      expect(cut).not.toContain(screen([24, 0, 3]));
      // Nothing of the beam kept: no axis.
      clip.planes = [{ normal: [-1, 0, 0], constant: -30 }];
      expect(draw()).not.toContain('class="support-axis"');
    } finally {
      [session.nodes, cache.data, cache.at, supportView.show, ui.tool, clip.planes] = saved;
    }
  });

  it('the Support tool bar names the preset of its choice and has the Supports visibility toggle', () => {
    for (const [preset, label] of [['fixed', 'Fixed'], ['pinned', 'Pinned'], ['roller', 'Roller (allows X and Y)'], ['rollerAlongX', 'Roller (allows X only)'], ['rollerAlongY', 'Roller (allows Y only)'], ['custom', 'Custom']] as const) {
      const html = renderToStaticMarkup(<SupportOption preset={preset} />);
      expect(html).toContain(`data-preset="${preset}"`);
      expect(html).toContain(`>${label}</b>`);
      expect(html).toContain('data-testid="support-show"');
    }
  });
});

describe('the glyph pointer handling (forum topic 602)', () => {
  it('selects on the primary button only, leaving the wheel and middle button to the viewport', () => {
    for (const [button, selects] of [[0, true], [1, false], [2, false]] as const) {
      let stopped = 0, picked = 0;
      selectOnPrimary({ button, stopPropagation: () => { stopped++; } }, () => { picked++; });
      expect([stopped, picked]).toEqual(selects ? [1, 1] : [0, 0]);
    }
  });
  it('lets the label take no pointer events', () => {
    const html = renderToStaticMarkup(<svg><SupportGlyph kind="pinned" x={0} y={0} placed label="PF 180×180" onSelect={() => {}} /></svg>);
    expect(html).toMatch(/<text[^>]*pointer-events:none/);
  });
});
