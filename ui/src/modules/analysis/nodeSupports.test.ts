import { SUPPORTS_CATEGORY, supportsDrawn, supportsShown, useSupportView } from './nodeSupports';
import { afterEach, describe, expect, it } from 'vitest';
import { useShownHere } from '../../viewport/cad/shown';
import { useClip3d } from '../../viewport/section3d';
import { useTemporary } from '../../viewport/temporary';
import {
  DOF_NAMES, DOF_UNITS, SUPPORT_PRESETS, drawingAxisRuns, drawingPointOf, drawingPointsOf, freshSupports, heldCount, inFrameDepth, isSupportTool, kindOf, nearestBarPoint, nearestSupportNode, ownSupport, parseStiffness, pickCandidates, placeSupportArgs, presetOfKind, presetSprings, presetStates, shownBars, supportTarget, supportToolId, withDofState,
  type SupportBarDto, type SupportNodeDto, type SupportsDto,
} from './nodeSupports';
import { fixityPreset, fixitySprings } from './stability';

/**
 * Node support objects (the research task's recommendation): a preset fills the six degrees of freedom in global axes, the
 * six rows edit them (Held, Free, Spring with k), the pick resolves to the nearest analysis node, and the existing physical
 * support editor writes the same presets to its springs.
 */
describe('node support presets fill the six degrees of freedom', () => {
  it('Fixed holds all six, Pinned holds UX, UY, UZ, Roller holds only UZ, the other two Rollers hold UZ and the direction they do not slide along, Custom starts free', () => {
    expect(presetStates('fixed')).toEqual(['held', 'held', 'held', 'held', 'held', 'held']);
    expect(presetStates('pinned')).toEqual(['held', 'held', 'held', 'free', 'free', 'free']);
    expect(presetStates('roller')).toEqual(['free', 'free', 'held', 'free', 'free', 'free']);
    expect(presetStates('rollerAlongX')).toEqual(['free', 'held', 'held', 'free', 'free', 'free']);
    expect(presetStates('rollerAlongY')).toEqual(['held', 'free', 'held', 'free', 'free', 'free']);
    expect(presetStates('custom')).toEqual(['free', 'free', 'free', 'free', 'free', 'free']);
    expect(DOF_NAMES).toEqual(['UX', 'UY', 'UZ', 'RX', 'RY', 'RZ']);
    expect(DOF_UNITS).toEqual(['kN/m', 'kN/m', 'kN/m', 'kN·m/rad', 'kN·m/rad', 'kN·m/rad']);
    expect(heldCount(presetStates('pinned'))).toBe(3);
    expect(presetSprings()).toEqual([null, null, null, null, null, null]);
  });

  it('recognizes the preset the six states make and treats any spring or other pattern as Custom', () => {
    expect(kindOf(presetStates('fixed'), presetSprings())).toBe('fixed');
    expect(kindOf(presetStates('pinned'), presetSprings())).toBe('pinned');
    expect(kindOf(presetStates('roller'), presetSprings())).toBe('roller');
    expect(kindOf(presetStates('rollerAlongX'), presetSprings())).toBe('rollerAlongX');
    expect(kindOf(presetStates('rollerAlongY'), presetSprings())).toBe('rollerAlongY');
    expect(kindOf(presetStates('custom'), presetSprings())).toBe('custom');
    expect(kindOf(['free', 'held', 'held', 'free', 'free', 'free'], [null, null, null, null, null, null])).toBe('rollerAlongX');
    expect(kindOf(['free', 'spring', 'held', 'free', 'free', 'free'], [null, 800, null, null, null, null])).toBe('custom');
    expect(kindOf(['held', 'held', 'held', 'held', 'spring', 'held'], [null, null, null, null, 2500, null])).toBe('custom');
    expect(presetOfKind('roller')).toBe('roller');
    expect(presetOfKind('rollerZ')).toBe('roller');
    expect(presetOfKind('rollerAlongX')).toBe('rollerAlongX');
    expect(presetOfKind('rollerAlongY')).toBe('rollerAlongY');
    expect(presetOfKind('custom')).toBe('custom');
  });

  it('lists the six presets the picker offers in the order asked, and every one fills states the engine reads back as the same kind', () => {
    expect(SUPPORT_PRESETS.map((p) => p.id)).toEqual(['fixed', 'pinned', 'roller', 'rollerAlongX', 'rollerAlongY', 'custom']);
    for (const p of SUPPORT_PRESETS) expect(presetOfKind(kindOf(presetStates(p.id), presetSprings()))).toBe(p.id);
  });

  it('knows the Support tool by every one of its choices', () => {
    for (const p of SUPPORT_PRESETS) expect(isSupportTool(supportToolId(p.id))).toBe(true);
    expect(isSupportTool('analysis.support')).toBe(false);
    expect(isSupportTool('analysis.areaLoad')).toBe(false);
    expect(isSupportTool(null)).toBe(false);
  });

  it('edits one row: Spring starts with a stiffness, Free or Held clears it, and only spring rows keep k', () => {
    const start = { dofs: presetStates('fixed'), springs: presetSprings() };
    const springRow = withDofState(start.dofs, start.springs, 4, 'spring');
    expect(springRow.dofs).toEqual(['held', 'held', 'held', 'held', 'spring', 'held']);
    expect(springRow.springs).toEqual([null, null, null, null, 1000, null]);
    const freeRow = withDofState(springRow.dofs, springRow.springs, 4, 'free');
    expect(freeRow.springs[4]).toBeNull();
    expect(parseStiffness('2500')).toBe(2500);
    expect(parseStiffness('')).toBeNull();
    expect(parseStiffness('0')).toBeUndefined();
    expect(parseStiffness('-3')).toBeUndefined();
  });

  it('reads the placed support state from its entity\'s IFC boundary condition (true held, false free, a number a spring)', () => {
    const pinned = ownSupport({ appliedCondition: { translational: [true, true, true], rotational: [false, false, false] }, compressionOnly: true });
    expect(pinned.dofs).toEqual(['held', 'held', 'held', 'free', 'free', 'free']);
    expect(pinned.compressionOnly).toBe(true);
    expect(kindOf(pinned.dofs, pinned.springs)).toBe('pinned');
    const sprung = ownSupport({ appliedCondition: { translational: [false, false, 2000], rotational: [false, 500, false] } });
    expect(sprung.dofs).toEqual(['free', 'free', 'spring', 'free', 'spring', 'free']);
    expect(sprung.springs).toEqual([null, null, 2000, null, 500, null]);
    expect(kindOf(sprung.dofs, sprung.springs)).toBe('custom');
  });
});

describe('picking an analysis node', () => {
  const nodes: SupportNodeDto[] = [
    { node: 'N1', at: [0, 0, 0], storeyId: 's', placed: null },
    { node: 'N2', at: [6, 0, 0], storeyId: 's', placed: null },
    { node: 'N3', at: [0, 0, 3], storeyId: 's', placed: null },
  ];
  it('takes the nearest node in a plan, in 3D, and projected on a section or elevation frame', () => {
    expect(nearestSupportNode(nodes, { points: [{ x: 5.7, y: 0.1 }] })?.node).toBe('N2');
    expect(nearestSupportNode(nodes, { points: [{ x: 0.05, y: 0.05 }] })?.node).toBe('N1'); // lowest when plan points coincide
    expect(nearestSupportNode(nodes, { points: [{ x: 0.1, y: 0.1 }], heights: [3] })?.node).toBe('N3');
    expect(nearestSupportNode(nodes, {
      points: [{ x: 6.05, y: 0.05 }],
      frame: { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1] },
    })?.node).toBe('N2');
    expect(nearestSupportNode(nodes, { points: [{ x: 2, y: 2 }] })).toBeNull();
  });
  it('picks only the displayed storey in plan, and respects a section frame at every node', () => {
    const two = [
      { node: 'G', at: [0, 0, 0], storeyId: 'g', placed: null },
      { node: 'U', at: [0, 0, 3], storeyId: 'u', placed: null },
    ];
    expect(pickCandidates(two, { points: [{ x: 0, y: 0 }] }, 'u').map((n) => n.node)).toEqual(['U']);
    expect(nearestSupportNode(pickCandidates(two, { points: [{ x: 0, y: 0 }] }, 'u'), { points: [{ x: 0, y: 0 }] })?.node).toBe('U');
    expect(pickCandidates(two, { points: [{ x: 0, y: 0 }], heights: [0] }, 'u')).toHaveLength(2);
    expect(pickCandidates(two, { points: [{ x: 0, y: 0 }], frame: { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1] } }, 'u')).toHaveLength(2);
    expect(nearestSupportNode(two, { points: [{ x: 0, y: 0 }] })?.node).toBe('G');

    const frame = { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], depth: 1 };
    const outside = { node: 'Out', at: [0, 10, 0.2], storeyId: 's', placed: null };
    const inside = { node: 'In', at: [0, 0.5, 0.2], storeyId: 's', placed: null };
    expect(inFrameDepth(outside.at, frame)).toBe(false);
    expect(inFrameDepth(inside.at, frame)).toBe(true);
    expect(inFrameDepth(outside.at, { ...frame, depth: undefined })).toBe(true);
    expect(nearestSupportNode([outside, inside], { points: [{ x: 0, y: 0.2 }], frame })?.node).toBe('In');
    expect(nearestSupportNode([outside], { points: [{ x: 0, y: 0.2 }], frame })).toBeNull();
  });

  it('uses a finite clip from either side of an elevation and the piece frame of a developed section', () => {
    const frame = { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], clip: { from: -2, to: 2 } };
    expect(inFrameDepth([3, 0, 2], frame)).toBe(true);
    expect(inFrameDepth([3, -2.5, 2], frame)).toBe(false);
    expect(inFrameDepth([3, 2.5, 2], frame)).toBe(false);
    const open = { ...frame, clip: { from: 0, to: null } };
    expect(inFrameDepth([3, -0.5, 2], open)).toBe(false);
    expect(inFrameDepth([3, 50, 2], open)).toBe(true);
    expect(drawingPointOf({ frame }, [3, 0.5, 2])).toEqual({ x: 3, y: 2 });
    expect(drawingPointOf({ frame }, [3, -3, 2])).toBeNull();
    expect(drawingPointOf({ frame }, [3, 2.5, 2])).toBeNull();
    expect(drawingPointOf({ frame: { ...frame, clip: undefined, depth: 1 } }, [3, 0.5, 2])).toEqual({ x: 3, y: 2 });
    expect(drawingPointOf({ frame: { ...frame, clip: undefined, depth: 1 } }, [3, 2, 2])).toBeNull();

    const developed = {
      frames: [
        { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], x0: 0, x1: 4, clip: { from: 0, to: 2 } },
        { origin: [4, 0, 0], right: [0, 1, 0], up: [0, 0, 1], dir: [1, 0, 0], x0: 4, x1: 8, clip: { from: 0, to: 1 } },
      ],
    };
    expect(drawingPointOf(developed, [2, 1.5, 0.5])).toEqual({ x: 2, y: 0.5 });
    expect(drawingPointOf(developed, [5, 1, 0.2])).toEqual({ x: 5, y: 0.2 });
    expect(drawingPointOf(developed, [5, 1, 0.2])).not.toBeNull();
    expect(drawingPointOf(developed, [5.5, 1, 0.2])).toBeNull();
    expect(drawingPointOf(developed, [2, 2.5, 0.5])).toBeNull();

    const path = {
      frames: [
        { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], x0: 0, x1: 5, clip: { from: 0, to: 1 } },
        { origin: [5, 0, 0], right: [0, 1, 0], up: [0, 0, 1], dir: [-1, 0, 0], x0: 5, x1: 10, clip: { from: 0, to: 1 } },
      ],
    };
    expect(drawingPointsOf(path, [4.5, 0.5, 0.25])).toEqual([{ x: 4.5, y: 0.25 }, { x: 5.5, y: 0.25 }]);
  });

  it('rejects nodes outside the picked developed piece horizontal span before measuring distance', () => {
    const frame = { origin: [5, -5, 0], right: [0, 1, 0], up: [0, 0, 1], dir: [1, 0, 0], clip: { from: 0, to: 1 }, x0: 5, x1: 10 };
    const outside = { node: 'A', at: [5.5, -0.125, 0.25], storeyId: 's', placed: null };
    const inside = { node: 'B', at: [5.5, 0.5, 0.25], storeyId: 's', placed: null };
    expect(nearestSupportNode([outside, inside], { points: [{ x: 5.125, y: 0.25 }], frame })?.node).toBe('B');
    expect(nearestSupportNode([outside], { points: [{ x: 4.9, y: 0.25 }], frame })).toBeNull();
  });

  it('hides a cached support answer from the model revision before the current one', () => {
    const data = { supports: [], derived: [], nodes: [] };
    const before = {};
    const current = {};
    expect(freshSupports(data, before, before)).toBe(data);
    expect(freshSupports(data, before, current)).toBeNull();
    expect(freshSupports(null, before, before)).toBeNull();
  });

});

describe('picking a point along a beam (a support may stand anywhere on it)', () => {
  // A 24 m beam at 3 m on storey s, a column under its left end; the nodes are the beam's ends and the column's foot.
  const nodes: SupportNodeDto[] = [
    { node: 'N1', at: [0, 0, 0], storeyId: 's', placed: null },
    { node: 'N2', at: [0, 0, 3], storeyId: 's', placed: null },
    { node: 'N3', at: [24, 0, 3], storeyId: 's', placed: null },
  ];
  const bars: SupportBarDto[] = [
    { id: 'beam', name: 'B1', storeyId: 's', points: [[0, 0, 3], [24, 0, 3]] },
    { id: 'column', name: 'C1', storeyId: 's', points: [[0, 0, 0], [0, 0, 3]] },
  ];
  const data: SupportsDto = { supports: [], derived: [], nodes, bars };

  it('puts a plan pick beside the beam on the point of its axis under the pick, at the beam\'s height', () => {
    expect(supportTarget(data, { points: [{ x: 6.1, y: 0.2 }] }, 's')).toEqual({ kind: 'bar', host: 'beam', at: [6.1, 0, 3] });
    expect(nearestBarPoint(bars, { points: [{ x: 18, y: -0.4 }] }, 's')).toEqual({ host: 'beam', at: [18, 0, 3] });
  });

  it('takes the node when the pick, or the point it falls on, is within 15 cm of one', () => {
    expect(supportTarget(data, { points: [{ x: 23.9, y: 0.05 }] }, 's')).toEqual({ kind: 'node', node: 'N3' });
    // 31 cm from the node but its point on the beam is 10 cm from it: the node.
    expect(supportTarget(data, { points: [{ x: 23.9, y: 0.3 }] }, 's')).toEqual({ kind: 'node', node: 'N3' });
    // 30 cm along the beam from its end: a point of the beam, not the node.
    expect(supportTarget(data, { points: [{ x: 23.7, y: 0 }] }, 's')).toEqual({ kind: 'bar', host: 'beam', at: [23.7, 0, 3] });
  });

  it('puts a pick within 15 cm of a beam\'s end on the end node, though that node belongs to another storey than the displayed one', () => {
    // The beam under the first floor's slab has first-floor nodes: the ground plan lists none of them, the end is still the beam's.
    const upper: SupportsDto = { ...data, nodes: nodes.map((n) => ({ ...n, storeyId: 'u' })) };
    expect(supportTarget(upper, { points: [{ x: 23.9, y: 0.05 }] }, 's')).toEqual({ kind: 'node', node: 'N3' });
    expect(supportTarget(upper, { points: [{ x: 23.7, y: 0.05 }] }, 's')).toEqual({ kind: 'bar', host: 'beam', at: [23.7, 0, 3] });
  });

  it('takes a node along the beam that belongs to another storey than the displayed one, so a second support is not put 10 cm from it', () => {
    // A support stands 6 m along the beam; its node is the first floor's, the beam is drawn in the ground plan (review of the pull request).
    const upper: SupportsDto = { ...data, nodes: [...nodes, { node: 'N4', at: [6, 0, 3], storeyId: 'u', placed: 'S1' }] };
    expect(supportTarget(upper, { points: [{ x: 6.1, y: 0.05 }] }, 's')).toEqual({ kind: 'node', node: 'N4' });
    // 40 cm along the beam is beyond the node's snap: a point of the beam.
    const far = supportTarget(upper, { points: [{ x: 6.4, y: 0.05 }] }, 's');
    expect(far).toMatchObject({ kind: 'bar', host: 'beam' });
    expect((far as { at: number[] }).at).toEqual([expect.closeTo(6.4, 9), 0, 3]);
  });

  it('does not hand the support to another storey\'s node merely beside the beam: only its own nodes count there (review of the pull request)', () => {
    // A node of an unrelated element on storey u, 10 cm off the beam's axis: the ground plan does not list it and it is not on the beam.
    const beside: SupportsDto = { ...data, nodes: [...nodes, { node: 'Other', at: [12, 0.1, 3], storeyId: 'u', placed: null }] };
    expect(supportTarget(beside, { points: [{ x: 12, y: 0 }] }, 's')).toEqual({ kind: 'bar', host: 'beam', at: [12, 0, 3] });
    // The same node on the beam's axis is the beam's own.
    const on: SupportsDto = { ...data, nodes: [...nodes, { node: 'Own', at: [12, 0.004, 3], storeyId: 'u', placed: null }] };
    expect(supportTarget(on, { points: [{ x: 12, y: 0 }] }, 's')).toEqual({ kind: 'node', node: 'Own' });
  });

  it('places a node with the point where it was read, so the engine can refuse an id another placement renumbered, and a beam point with its host', () => {
    expect(placeSupportArgs(data, { kind: 'node', node: 'N3' }, 'pinned')).toEqual({ node: 'N3', nodeAt: [24, 0, 3], preset: 'pinned' });
    expect(placeSupportArgs(data, { kind: 'bar', host: 'beam', at: [6, 0, 3] }, 'fixed')).toEqual({ at: [6, 0, 3], host: 'beam', preset: 'fixed' });
  });

  it('finds nothing farther than the reach from a bar or a node', () => {
    expect(supportTarget(data, { points: [{ x: 12, y: 0.6 }] }, 's')).toBeNull();
    expect(supportTarget({ ...data, bars: undefined }, { points: [{ x: 12, y: 0.1 }] }, 's')).toBeNull();
  });

  it('shows a plan the displayed storey\'s beams only, and never a column (its axis is a point there)', () => {
    expect(supportTarget(data, { points: [{ x: 6, y: 0 }] }, 'other')).toBeNull();
    expect(nearestBarPoint(bars.slice(1), { points: [{ x: 0, y: 0.2 }] }, 's')).toBeNull();
    // The column's top is the beam's end node, which is where a plan pick beside it lands.
    expect(supportTarget(data, { points: [{ x: 0.05, y: 0.2 }] }, 's')).toEqual({ kind: 'node', node: 'N2' });
  });

  it('in 3D takes the bar at the height clicked, a column between its ends too, and in a section the frame\'s own coordinates', () => {
    expect(supportTarget(data, { points: [{ x: 0, y: 0 }], heights: [1.5] }, 's')).toEqual({ kind: 'bar', host: 'column', at: [0, 0, 1.5] });
    expect(supportTarget(data, { points: [{ x: 6, y: 0 }], heights: [3.1] }, 's')).toEqual({ kind: 'bar', host: 'beam', at: [6, 0, 3] });
    const frame = { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1] };
    expect(supportTarget(data, { points: [{ x: 6, y: 3.1 }], frame }, 's')).toEqual({ kind: 'bar', host: 'beam', at: [6, 0, 3] });
    // Behind the section's visible depth the bar is not shown, so it is not picked.
    expect(supportTarget(data, { points: [{ x: 6, y: 3 }], frame: { ...frame, dir: [0, 1, 0], clip: { from: 1, to: 2 } } }, 's')).toBeNull();
  });

  it('picks the part of a beam a developed piece or a section shows, though both its ends lie outside it', () => {
    // The 24 m beam in a developed piece of the section that spans x = 5 to 10: its ends are at 0 and 24, the pick at 6 is on it.
    const piece = { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], depth: 1, x0: 5, x1: 10 };
    expect(supportTarget(data, { points: [{ x: 6, y: 3 }], frame: piece }, 's')).toEqual({ kind: 'bar', host: 'beam', at: [6, 0, 3] });
    // A piece that shows none of the beam picks nothing, and a pick beside the shown part (its clipped end) is not taken for the hidden rest.
    expect(supportTarget(data, { points: [{ x: 6, y: 3 }], frame: { ...piece, x0: 30, x1: 40 } }, 's')).toBeNull();
    expect(nearestBarPoint(bars, { points: [{ x: 11, y: 3 }], frame: piece }, 's', 0.5)).toBeNull();
    // Cut at the section's depth clip, not only its span: a beam running from depth -2 to 6 shows from depth 0 to 1, that is from x = 2 to 3.
    const oblique: SupportBarDto[] = [{ id: 'oblique', name: 'B2', storeyId: 's', points: [[0, -2, 3], [8, 6, 3]] }];
    const clipped = { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], clip: { from: 0, to: 1 } };
    const at = nearestBarPoint(oblique, { points: [{ x: 2.5, y: 3 }], frame: clipped }, 's');
    expect(at?.host).toBe('oblique');
    expect(at?.at).toEqual([expect.closeTo(2.5, 5), expect.closeTo(0.5, 5), 3]);
    // Beside the shown part, the pick takes the end of what shows (its clip), not a point of the hidden rest.
    const edge = nearestBarPoint(oblique, { points: [{ x: 3.2, y: 3 }], frame: clipped }, 's');
    expect(edge?.at).toEqual([expect.closeTo(3, 5), expect.closeTo(1, 5), 3]);
  });

  it('never takes a node the section or elevation does not show, though it is within 15 cm of the beam point', () => {
    // A frame looking along y that shows depths 0 to 1: the beam is at y = 0.05, a node of another element at y = -0.05 is hidden.
    const frame = { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], clip: { from: 0, to: 1 } };
    const shown: SupportsDto = {
      supports: [], derived: [],
      nodes: [{ node: 'Hidden', at: [12, -0.05, 3], storeyId: 's', placed: null }],
      bars: [{ id: 'beam', name: 'B1', storeyId: 's', points: [[0, 0.05, 3], [24, 0.05, 3]] }],
    };
    expect(supportTarget(shown, { points: [{ x: 12, y: 3 }], frame }, 's')).toEqual({ kind: 'bar', host: 'beam', at: [12, 0.05, 3] });
    // The same node, when it is in view, wins.
    const visible: SupportsDto = { ...shown, nodes: [{ node: 'Shown', at: [12, 0.1, 3], storeyId: 's', placed: null }] };
    expect(supportTarget(visible, { points: [{ x: 12, y: 3 }], frame }, 's')).toEqual({ kind: 'node', node: 'Shown' });
  });
});

describe('a beam\'s axis drawn on a section, an elevation or a developed piece (review of the pull request)', () => {
  it('draws the part of a 24 m beam a developed piece shows, in the drawing\'s coordinates, though both its ends lie outside it', () => {
    // The piece shows x = 5 to 10 of the model, drawn from 0 to 5 (its origin at 5); the beam runs at y = 0.5 from x = 0 to 24, at 3 m.
    const piece = { frames: [{ origin: [5, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], x0: 0, x1: 5, clip: { from: 0, to: 1 } }] };
    expect(drawingAxisRuns(piece, [[0, 0.5, 3], [24, 0.5, 3]])).toEqual([[{ x: 0, y: 3 }, { x: 5, y: 3 }]]);
    // A piece that shows none of it draws nothing.
    expect(drawingAxisRuns({ frames: [{ ...piece.frames[0]!, x0: 30, x1: 40, origin: [30, 0, 0] }] }, [[0, 0.5, 3], [24, 0.5, 3]])).toEqual([]);
  });

  it('cuts a section\'s axis at its depth clip, and draws a column as the vertical line it is there', () => {
    const section = { frame: { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0], clip: { from: 0, to: 1 } } };
    // Running from depth -2 to 6 over 8 m of x, the beam shows from depth 0 to 1: x = 2 to 3.
    const [run] = drawingAxisRuns(section, [[0, -2, 3], [8, 6, 3]]);
    expect(run).toEqual([{ x: expect.closeTo(2, 6), y: 3 }, { x: expect.closeTo(3, 6), y: 3 }]);
    expect(drawingAxisRuns(section, [[0, 0.5, 0], [0, 0.5, 3]])).toEqual([[{ x: 0, y: 0 }, { x: 0, y: 3 }]]);
    // Wholly behind the clip: nothing.
    expect(drawingAxisRuns(section, [[0, 2, 3], [8, 4, 3]])).toEqual([]);
    // Seen end on (the section looks along the beam) it is a point: nothing to draw along.
    expect(drawingAxisRuns({ frame: { ...section.frame, right: [0, 1, 0], dir: [1, 0, 0], clip: { from: 0, to: 24 } } }, [[0, 0.5, 3], [24, 0.5, 3]])).toEqual([]);
  });
});

describe('bars that share one element id (a framed roof\'s rafters and plates; review of the pull request)', () => {
  const bars: SupportBarDto[] = [
    { id: 'roof', name: 'Roof: rafter 1', storeyId: 's', points: [[0, 0, 3], [12, 0, 3]] },
    { id: 'roof', name: 'Roof: rafter 2', storeyId: 's', points: [[0, 8, 3], [12, 8, 3]] },
  ];
  // An intermediate node of the second bar, which belongs to the storey above the displayed one.
  const data: SupportsDto = { supports: [], derived: [], nodes: [{ node: 'R', at: [6, 8, 3], storeyId: 'u', placed: null }], bars };

  it('takes a node on the axis of the bar the pick fell on, not on the first bar of the element', () => {
    expect(supportTarget(data, { points: [{ x: 6.1, y: 8.05 }] }, 's')).toEqual({ kind: 'node', node: 'R' });
    // The first bar is 8 m from that node: its pick is a point of that bar.
    expect(supportTarget(data, { points: [{ x: 6.1, y: 0.05 }] }, 's')).toEqual({ kind: 'bar', host: 'roof', at: [6.1, 0, 3] });
  });
});

describe('the 3D view\'s clipping planes cut what the Support tool picks (review of the pull request)', () => {
  const bars: SupportBarDto[] = [{ id: 'beam', name: 'B1', storeyId: 's', points: [[0, 0, 3], [24, 0, 3]] }];
  afterEach(() => useClip3d.setState({ planes: [] }));

  it('picks only the part of a long beam the view keeps, in 3D', () => {
    // A section box that keeps x ≤ 10 (three.js: a point is kept where normal·p + constant ≥ 0).
    useClip3d.setState({ planes: [{ normal: [-1, 0, 0], constant: 10 }] });
    expect(nearestBarPoint(bars, { points: [{ x: 9, y: 0.1 }], heights: [3] }, 's')).toEqual({ host: 'beam', at: [9, 0, 3] });
    expect(nearestBarPoint(bars, { points: [{ x: 12, y: 0.1 }], heights: [3] }, 's')).toBeNull();
    // Just past the cut the nearest kept point is the cut itself.
    const edge = nearestBarPoint(bars, { points: [{ x: 10.3, y: 0.1 }], heights: [3] }, 's');
    expect(edge?.at).toEqual([expect.closeTo(10, 9), 0, 3]);
  });

  it('cuts nothing in a plan or a section, which the 3D view\'s planes are not for', () => {
    useClip3d.setState({ planes: [{ normal: [-1, 0, 0], constant: 10 }] });
    expect(nearestBarPoint(bars, { points: [{ x: 12, y: 0.1 }] }, 's')).toEqual({ host: 'beam', at: [12, 0, 3] });
  });
});

describe('the beams the view in front hides cannot take a support (review of the pull request)', () => {
  const bars: SupportBarDto[] = ['b1', 'b2', 'b3'].map((id) => ({ id, name: id, storeyId: 's', points: [[0, 0, 3], [24, 0, 3]] }));
  afterEach(() => { useShownHere.setState({ owner: null, hides: null }); useTemporary.setState({ hidden: new Set(), isolated: null }); });

  it('leaves out what a plan\'s drawing hides, and what Hide or Isolate took out of 3D', () => {
    expect(shownBars(bars).map((b) => b.id)).toEqual(['b1', 'b2', 'b3']);
    useShownHere.setState({ owner: 'plan', hides: (id) => id === 'b2' });
    expect(shownBars(bars).map((b) => b.id)).toEqual(['b1', 'b3']);
    useShownHere.setState({ owner: null, hides: null });
    useTemporary.setState({ hidden: new Set(['b3']), isolated: new Set(['b1', 'b3']) });
    expect(shownBars(bars).map((b) => b.id)).toEqual(['b1']);
    expect(shownBars(undefined)).toEqual([]);
  });
});

describe('the existing physical support editor shares the presets', () => {
  it('fixed clears the overrides, pinned zeros RX RY RZ, roller Z zeros all but UZ', () => {
    expect(fixitySprings('fixed')).toBeNull();
    expect(fixitySprings('pinned')).toEqual([null, null, null, 0, 0, 0]);
    expect(fixitySprings('roller')).toEqual([0, 0, null, 0, 0, 0]);
    expect(fixityPreset([null, null, null, null, null, null])).toBe('fixed');
    expect(fixityPreset([null, null, null, 0, 0, 0])).toBe('pinned');
    expect(fixityPreset([0, 0, null, 0, 0, 0])).toBe('roller');
    expect(fixityPreset([null, null, 50000, null, null, null])).toBe('custom');
  });
});

describe('the supports visibility (forum topic 602)', () => {
  it('is off by default, with no explicit choice', () => {
    expect(useSupportView.getInitialState().show).toBeNull();
    expect(supportsShown(null, false, false)).toBe(false);
  });
  it('shows automatically while the Support tool is active or results are displayed', () => {
    expect(supportsShown(null, true, false)).toBe(true);
    expect(supportsShown(null, false, true)).toBe(true);
  });
  it('an explicit choice overrides the automatic one', () => {
    expect(supportsShown(false, true, true)).toBe(false);
    expect(supportsShown(true, false, false)).toBe(true);
  });
});

describe('the Supports annotation category of Visibility / Graphics (decision 4302)', () => {
  it('is the engine\'s category key', () => {
    expect(SUPPORTS_CATEGORY).toBe('supports');
  });
  it('a view that hides it draws no symbol, whatever the toggle or the automatic rule says', () => {
    expect(supportsDrawn(supportsShown(true, false, false), true)).toBe(false);
    expect(supportsDrawn(supportsShown(null, true, true), true)).toBe(false);
    expect(supportsDrawn(supportsShown(true, false, false), false)).toBe(true);
    expect(supportsDrawn(supportsShown(null, false, false), false)).toBe(false);
  });
});
