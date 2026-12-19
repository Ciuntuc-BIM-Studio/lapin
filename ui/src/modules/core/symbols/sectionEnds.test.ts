import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../../engine/protocol';
import { sectionLook, sectionLookStep } from './sectionEnds';
import { slotsFor } from './SlotPicker';
import { automaticMark } from './viewMark';
import { sectionTraceGrips } from '../sections';

// Forum topic 565: a section's heads, its cut line and each end's own symbol in its properties.
const section = (props: Record<string, unknown> = {}) => ({ id: 's', type: 'LapinView', name: 'A-A', parentId: null, props: { kind: 'section', ...props } }) as unknown as NodeDto;

describe("a section's heads and cut line in its properties", () => {
  it("reads what the section says, the project's where it says nothing", () => {
    expect(sectionLook(section())).toEqual({ ends: null, line: null, length: null });
    expect(sectionLook(section({ markEnds: 'end', markLine: 'ends', markLineLength: 6 }))).toEqual({ ends: 'end', line: 'ends', length: 6 });
    expect(sectionLook(section({ markEnds: 'left' })).ends).toBeNull();
  });

  it('sends one step for every section selected, empty for the project\'s', () => {
    expect(sectionLookStep(['s', 't'], 'ends', 'start')).toEqual({ command: 'view.sectionMarkLook', args: { ids: ['s', 't'], ends: 'start' } });
    expect(sectionLookStep(['s'], 'line', '')).toEqual({ command: 'view.sectionMarkLook', args: { ids: ['s'], line: null } });
    expect(sectionLookStep(['s'], 'length', '8')).toEqual({ command: 'view.sectionMarkLook', args: { ids: ['s'], length: 8 } });
    expect(sectionLookStep(['s'], 'length', 'long')).toBeNull();
  });

  it('offers a symbol for each end besides the head and the title', () => {
    expect(slotsFor(section())).toEqual(['sectionHead', 'sectionHeadStart', 'sectionHeadEnd', 'viewTitle']);
  });

  it("writes the number when either end has a symbol", () => {
    const slot = (id: string, own: string | null = null) => ({ id, label: id, owner: 'section', category: 'section', project: null, own });
    const mark = { name: 'A-A', number: '2', sheet: 'A-101', own: null };
    expect(automaticMark('section', [slot('sectionHead'), slot('sectionHeadEnd')], mark)).toBe('A-A');
    expect(automaticMark('section', [slot('sectionHead'), slot('sectionHeadEnd', 'mine')], mark)).toBe('2');
  });

  it('has no head grip in a view where its mark has no head at the top', () => {
    const mark = { id: 's', segments: [], data: { traces: [{ top: [8, 4], bottom: [8, -1], up: [0, 1], tip: [7.3, 4], topBy: 0, bottomBy: 0, head: [0, 0], topHead: false }] } };
    expect(sectionTraceGrips(section(), { mark, view: 'b' }).map((g) => g.key)).toEqual(['trace0-top', 'trace0-bottom']);
  });
});
