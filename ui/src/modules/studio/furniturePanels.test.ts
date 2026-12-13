import { describe, expect, it } from 'vitest';
import { PANEL_FACING, faceProblem, grainEdgeRequest, inward, mitreRequest, otherPanels, panelArgs, panelForm, panelUpdate, type DrivingFace } from './panels';
import { blankFamily } from './families/familyModel';

const left: DrivingFace = { body: 'Body', key: 'side:3', label: 'Left', normal: [-1, 0, 0], local: [-1, 0, 0], outline: [[0, 0, 0], [0, 0.56, 0], [0, 0.56, 0.72], [0, 0, 0.72]], centre: [0, 0.28, 0.36] };
const mm = (m: number) => `${Math.round(m * 1000)} mm`;
const parse = (t: string) => (/^-?[\d.]+ ?mm$/.test(t) ? parseFloat(t) / 1000 : /^-?[\d.]+$/.test(t) ? parseFloat(t) : null);

describe('panels from a driving body (decisions 3180–3184)', () => {
  it('a new part\'s box is its driving body', () => {
    expect(blankFamily().bodies[0].mode).toBe('driving');
  });

  it('Panel from face takes the drag as its thickness: in, outside or centred', () => {
    expect(panelArgs('face', 'p1', left, 0.018)).toEqual({ partId: 'p1', face: 'side:3', from: 'Body', thickness: 0.018, align: 'inside' });
    expect(panelArgs('face', 'p1', left, -0.02)).toMatchObject({ thickness: 0.02, align: 'outside' });
    expect(panelArgs('face', 'p1', left, -0.02, 'centre')).toMatchObject({ thickness: 0.02, align: 'centre' });
    expect(inward(left)).toEqual({ x: 1, y: -0, z: -0 });
  });

  it('the vertical, horizontal and frontal tools take the drag as the shift and keep to their faces', () => {
    expect(panelArgs('vertical', 'p1', left, 0.3)).toEqual({ partId: 'p1', face: 'side:3', from: 'Body', shift: 0.3, align: 'inside' });
    expect(PANEL_FACING).toEqual({ face: undefined, vertical: 'x', horizontal: 'z', frontal: 'y' });
    expect(faceProblem('horizontal', null)).toMatch(/bottom or top/);
    expect(faceProblem('face', left)).toBeNull();
  });

  it('the panel\'s form sends only what changed: limits, insets, Active, a formula', () => {
    const was = panelForm({ name: 'Bottom panel', face: 'start', thickness: 0.018, limits: ['Left panel', 'Right panel'] }, mm);
    expect(was.thickness).toBe('18 mm');
    expect(was.active).toBe(true);
    expect(panelUpdate('p1', 'Bottom panel', was, was, parse)).toBeNull();
    const now = { ...was, thickness: '=T', limits: ['Left panel'], insets: { ...was.insets, front: '20 mm' }, active: false };
    expect(panelUpdate('p1', 'Bottom panel', was, now, parse)).toEqual({
      args: { partId: 'p1', name: 'Bottom panel', thickness: 'T', limits: ['Left panel'], insets: { front: 0.02 }, when: 0 },
    });
    expect(panelUpdate('p1', 'Bottom panel', was, { ...was, limits: [] }, parse)).toEqual({ args: { partId: 'p1', name: 'Bottom panel', limits: null } });
    expect(panelUpdate('p1', 'Bottom panel', was, { ...was, thickness: '0' }, parse)).toEqual({ problem: 'A panel is thicker than nothing.' });
    expect(panelForm({ when: 0 }, mm).active).toBe(false);
  });

  it('a panel stops at the part\'s other panels only', () => {
    expect(otherPanels([{ name: 'Body', op: 'extrude' }, { name: 'Left panel', op: 'panel' }, { name: 'Bottom panel', op: 'panel' }], 'Bottom panel')).toEqual(['Left panel']);
  });
});

describe('panel joints and grain (decisions 3187, 3188)', () => {
  it('a mitre is asked of both panels at once, unticked as none', () => {
    expect(mitreRequest('p1', 'Bottom panel', 'Slope panel', true)).toEqual({ partId: 'p1', a: 'Bottom panel', b: 'Slope panel', kind: 'mitre' });
    expect(mitreRequest('p1', 'Bottom panel', 'Slope panel', false)).toMatchObject({ kind: 'none' });
  });

  it('the form sends the edge that leads the grain, clearing a grain set otherwise', () => {
    const was = panelForm({ name: 'Left panel', face: 'side:3', grainEdge: 'bottom' }, mm);
    expect(was.grainEdge).toBe('bottom');
    expect(panelUpdate('p1', 'Left panel', was, { ...was, grainEdge: 'front' }, parse)).toEqual({ args: { partId: 'p1', name: 'Left panel', grainEdge: 'front', grain: null } });
    expect(panelUpdate('p1', 'Left panel', was, { ...was, grainEdge: '' }, parse)).toEqual({ args: { partId: 'p1', name: 'Left panel', grainEdge: null } });
  });

  it('Panel grain sets the edge picked on the panel under the cursor', () => {
    expect(grainEdgeRequest('id1', { body: 'Left panel', side: 'bottom' })).toEqual({ partId: 'id1', name: 'Left panel', grainEdge: 'bottom', grain: null });
  });
});
