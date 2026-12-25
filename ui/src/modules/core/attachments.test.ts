import { describe, expect, it } from 'vitest';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { attachable, endText, setAttachableClasses } from './AttachmentsSection';
import { attachGhost } from '../architecture/index';
import { ghostLines, ghostProblems } from '../../viewport/pickGhost';

const n = (id: string, type: string) => ({ id, type, name: id, props: {} } as unknown as NodeDto);

describe("an element's attachments in its Properties and the Attach tools' ghost (element.attachments, element.attachPreview)", () => {
  it('says what an end goes to, a level with its offset apart', () => {
    const name = (id: string) => (id === 's2' ? 'Floor 2' : id);
    expect(endText({ end: 'top', attached: false }, name)).toEqual({ text: 'Its own height', offset: null, raw: false });
    expect(endText({ end: 'bottom', attached: false }, name).text).toBe('Its own base');
    expect(endText({ end: 'top', attached: true, everyRoof: true }, name).text).toBe('Every roof over it');
    expect(endText({ end: 'top', attached: false, level: { storey: 's2', offset: 0.1 } }, name)).toMatchObject({ text: 'Floor 2', raw: true });
    expect(endText({ end: 'top', attached: false, level: { storey: 'above', offset: -0.2 } }, name).offset).toMatch(/^− /);
  });
  it("shows only for the classes the engine attaches", () => {
    setAttachableClasses(['IfcWall', 'IfcColumn']);
    expect(attachable('IfcWall')).toBe(true);
    expect(attachable('IfcSlab')).toBe(false);
  });
  it('asks the preview for the selected walls on the element under the cursor, and draws its outlines', () => {
    useSession.setState({ nodes: new Map([['w1', n('w1', 'IfcWall')], ['w2', n('w2', 'IfcWall')], ['c', n('c', 'IfcColumn')], ['s', n('s', 'IfcSlab')]]) });
    useUi.setState({ selected: ['w1', 'c', 'w2'] });
    expect(attachGhost(['IfcWall'], 'bottom', n('s', 'IfcSlab'))).toEqual({ query: 'element.attachPreview', args: { ids: ['w1', 'w2'], end: 'bottom', targets: ['s'] } });
    useUi.setState({ selected: ['c'] });
    expect(attachGhost(['IfcWall'], 'top', n('s', 'IfcSlab'))).toBeNull();
    const r = { elements: [{ outline: [[0, 0, 3], [4, 0, 3], [4, 0.2, 3]], top: [[0, 0.1, 3], [4, 0.1, 3]], problems: ['p'] }, { problems: ['p', 'q'] }] };
    expect(ghostLines(r)).toEqual([[[0, 0, 3], [4, 0, 3], [4, 0.2, 3], [0, 0, 3]], [[0, 0.1, 3], [4, 0.1, 3]]]);
    expect(ghostProblems(r)).toEqual(['p', 'q']);
  });
});
