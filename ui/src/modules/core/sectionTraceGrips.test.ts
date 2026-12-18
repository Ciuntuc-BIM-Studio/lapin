import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { sectionGrips, sectionTraceGrips } from './sections';

// Forum topic 552 (decision PLACEHOLDER-MARKS): a section's mark in another section or elevation moved in that view only.
const section = { id: 's', type: 'LapinView', name: 'A-A', parentId: null, props: { kind: 'section', start: [6, -2], end: [6, 10] } } as unknown as NodeDto;
const mark = { id: 's', segments: [], data: { traces: [{ top: [8, 4], bottom: [8, -1], up: [0, 1], tip: [7.3, 4], topBy: 0.5, bottomBy: 0, head: [0, 0] }] } };

describe("a section's mark in another view (forum topic 552)", () => {
  it('has a grip at each end and on its head, in that view only', () => {
    const grips = sectionTraceGrips(section, { mark, view: 'b' });
    expect(grips.map((g) => [g.key, g.at.x, g.at.y, g.view])).toEqual([['trace0-top', 8, 4, 'b'], ['trace0-bottom', 8, -1, 'b'], ['trace0-head', 7.3, 4, 'b']]);
    // Drawn in another view, the section's plan grips are not offered.
    expect(sectionGrips(section, { mark, view: 'b' }).map((g) => g.key)).toEqual(['trace0-top', 'trace0-bottom', 'trace0-head']);
  });

  it('draws it longer or shorter along itself and moves its head, never the cut', () => {
    const [top, bottom, head] = sectionTraceGrips(section, { mark, view: 'b' });
    expect(top.step!({ x: 9, y: 5 })).toEqual({ command: 'view.moveTraceMark', args: { viewId: 'b', sectionId: 's', top: 1.5 } });
    expect(bottom.step!({ x: 8, y: 0 })).toEqual({ command: 'view.moveTraceMark', args: { viewId: 'b', sectionId: 's', bottom: -1 } });
    expect(head.step!({ x: 5.3, y: 4.5 })).toEqual({ command: 'view.moveTraceMark', args: { viewId: 'b', sectionId: 's', head: [-2, 0.5] } });
    // Ctrl/⌘-click: back as drawn, only where it was moved.
    expect(top.remove!()).toEqual({ command: 'view.moveTraceMark', args: { viewId: 'b', sectionId: 's', top: null } });
    expect(bottom.remove!()).toBeNull();
    expect(head.remove!()).toBeNull();
  });

  it('has none without the trace the engine drew, nor outside a view', () => {
    expect(sectionTraceGrips(section, { view: 'b' })).toEqual([]);
    expect(sectionTraceGrips(section, { mark })).toEqual([]);
  });
});
