import { beforeEach, describe, expect, it } from 'vitest';
import {
  chipLook, defaultRenderPath, existingLink, linkSignature, planSend, reduceLinkState, takeLinks, targetChoices, timeOf, useRenderLinks,
  type RenderLinkDto, type RenderOptions,
} from './renderLinks';

const OPTIONS: RenderOptions = { viewId: null, phase: null, origin: 'base', lights: true, cameras: true, sun: true, sunDate: '2026-06-21', sunHour: 14, flat: false, live: true, plants: 'realistic' };
const GLB = [{ id: 'glb' }, { id: 'gltf' }];
const WITH_FBX = [...GLB, { id: 'fbx' }];

function link(id: string, target: RenderLinkDto['target'], extra: Partial<RenderLinkDto> = {}): RenderLinkDto {
  return {
    id, name: `${target} · house.render.glb`, target, format: target === 'd5' ? 'fbx' : 'glb', path: `/p/house.render.${target === 'd5' ? 'fbx' : 'glb'}`,
    file: `house.render.${target === 'd5' ? 'fbx' : 'glb'}`, viewId: null, phase: null, origin: 'base', lights: true, cameras: true, sun: false,
    sunDate: null, sunHour: null, flat: false, live: true, renamedMaterials: 0,
    state: { id, state: 'none', at: null, writtenAt: null, message: null, notes: [], reparented: [], path: '', exists: false, bytes: null }, ...extra,
  };
}

describe('Send to renderer: the dialog', () => {
  it('offers D5 only when an extension registered FBX', () => {
    const without = targetChoices(GLB);
    expect(without.map((c) => [c.id, c.enabled])).toEqual([['twinmotion', true], ['d5', false], ['godot', true], ['other', true]]);
    expect(without[1].reason).toBe('Needs the FBX extension');
    expect(targetChoices(WITH_FBX).every((c) => c.enabled)).toBe(true);
    expect(planSend({ available: true, links: [], formats: GLB, target: 'd5', path: '/p/h.fbx', newLink: false, options: OPTIONS }).kind).toBe('unavailable');
    const d5 = planSend({ available: true, links: [], formats: WITH_FBX, target: 'd5', path: '/p/h.render.fbx', newLink: false, options: OPTIONS });
    expect(d5).toMatchObject({ kind: 'create', args: { target: 'd5', format: 'fbx', path: '/p/h.render.fbx' } });
  });

  it('edits the link a renderer has already instead of making a second one, unless a new link is asked for', () => {
    const links = [link('L1', 'twinmotion')];
    const plan = planSend({ available: true, links, formats: GLB, target: 'twinmotion', path: '/elsewhere.glb', newLink: false, options: { ...OPTIONS, flat: true } });
    expect(plan.kind).toBe('update');
    if (plan.kind !== 'update') return;
    expect(plan.id).toBe('L1');
    expect(plan.args).toMatchObject({ id: 'L1', flat: true, viewId: '', phase: '' });
    // render.update takes no path, target or format: those make another link.
    expect(plan.args).not.toHaveProperty('path');
    expect(plan.args).not.toHaveProperty('target');
    expect(planSend({ available: true, links, formats: GLB, target: 'twinmotion', path: '/elsewhere.glb', newLink: true, options: OPTIONS }))
      .toMatchObject({ kind: 'create', args: { target: 'twinmotion', format: 'glb', path: '/elsewhere.glb' } });
    // Another renderer is a link of its own.
    expect(planSend({ available: true, links, formats: GLB, target: 'other', path: '/p/o.glb', newLink: false, options: OPTIONS }).kind).toBe('create');
    expect(existingLink(links, 'other')).toBeNull();
  });

  it('sends nothing in the browser, and nothing without a path', () => {
    expect(planSend({ available: false, links: [], formats: GLB, target: 'twinmotion', path: '/p/h.glb', newLink: false, options: OPTIONS }))
      .toEqual({ kind: 'unavailable', reason: 'Needs the desktop app' });
    expect(planSend({ available: true, links: [], formats: GLB, target: 'twinmotion', path: '  ', newLink: false, options: OPTIONS }).kind).toBe('unavailable');
  });

  it('gives the sun\'s day and hour only when the sun goes', () => {
    const on = planSend({ available: true, links: [], formats: GLB, target: 'twinmotion', path: '/p/h.glb', newLink: false, options: OPTIONS });
    expect(on.kind === 'create' && on.args).toMatchObject({ sun: true, sunDate: '2026-06-21', sunHour: 14 });
    const off = planSend({ available: true, links: [], formats: GLB, target: 'twinmotion', path: '/p/h.glb', newLink: false, options: { ...OPTIONS, sun: false } });
    expect(off.kind === 'create' && off.args).not.toHaveProperty('sunDate');
  });

  it('puts the file beside the project by default', () => {
    expect(defaultRenderPath('/Users/a/House.lapin', 'twinmotion')).toBe('/Users/a/House.render.glb');
    expect(defaultRenderPath('C:\\Work\\House.lapin', 'd5')).toBe('C:\\Work\\House.render.fbx');
    expect(defaultRenderPath(null, 'other')).toBeNull();
  });
});

describe('Send to renderer: the status bar\'s chips', () => {
  beforeEach(() => useRenderLinks.setState({ available: true, links: [], states: {} }));

  it('follows render.linkState: writing keeps the last write\'s time until the next one ends', () => {
    let s = reduceLinkState({}, { id: 'L1', state: 'written', at: '2026-12-03T12:03:00Z', writtenAt: '2026-12-03T12:03:00Z', notes: ['1 area light(s) written as spots'], reparented: [], path: '/p/h.glb', exists: true, bytes: 10 });
    expect(s.L1.state).toBe('written');
    s = reduceLinkState(s, { id: 'L1', state: 'writing', at: '2026-12-03T12:10:00Z' });
    expect(s.L1).toMatchObject({ state: 'writing', writtenAt: '2026-12-03T12:03:00Z', notes: ['1 area light(s) written as spots'] });
    s = reduceLinkState(s, { id: 'L1', state: 'unchanged', at: '2026-12-03T12:10:01Z', writtenAt: null, reparented: ['Wall A [x]'] });
    expect(s.L1).toMatchObject({ state: 'unchanged', writtenAt: '2026-12-03T12:03:00Z', reparented: ['Wall A [x]'] });
    s = reduceLinkState(s, { id: 'L1', state: 'failed', at: '2026-12-03T12:11:00Z', message: 'The file is locked.' });
    expect(s.L1).toMatchObject({ state: 'failed', message: 'The file is locked.' });
    expect(reduceLinkState(s, { state: 'written' })).toBe(s);
    expect(reduceLinkState(s, null)).toBe(s);
  });

  it('looks busy, done or failed, and warns of elements that changed storey', () => {
    const l = link('L1', 'twinmotion');
    expect(chipLook(l, { ...l.state, state: 'writing' }).tone).toBe('busy');
    expect(chipLook(l, { ...l.state, state: 'written' }).tone).toBe('ok');
    expect(chipLook(l, { ...l.state, state: 'unchanged' }).tone).toBe('ok');
    const failed = chipLook(l, { ...l.state, state: 'failed', message: 'Access denied.' });
    expect(failed.tone).toBe('failed');
    expect(failed.title.text).toBe('Access denied.');
    expect(chipLook(l, l.state).warning).toBeNull();
    const moved = chipLook(l, { ...l.state, state: 'written', reparented: ['Wall 1 [a]', 'Door 2 [b]'] });
    expect(moved.warning?.vars).toEqual({ renderer: 'Twinmotion', names: 'Wall 1 [a], Door 2 [b]' });
  });

  it('takes render.links\' answer, keeping a write in flight', () => {
    useRenderLinks.setState({ states: { L1: { id: 'L1', state: 'writing', at: '2026-12-03T12:10:00Z', writtenAt: null, message: null, notes: [], reparented: [], path: '', exists: false, bytes: null } } });
    takeLinks({ available: false, links: [link('L1', 'twinmotion'), link('L2', 'other', { state: { id: 'L2', state: 'written', at: '2026-12-03T09:00:00Z', writtenAt: '2026-12-03T09:00:00Z', message: null, notes: [], reparented: [], path: '/p/o.glb', exists: true, bytes: 5 } })] });
    const s = useRenderLinks.getState();
    expect(s.available).toBe(false);
    expect(s.links.map((l) => l.id)).toEqual(['L1', 'L2']);
    expect(s.states.L1.state).toBe('writing');
    expect(s.states.L2.state).toBe('written');
    takeLinks(null);
    expect(useRenderLinks.getState().links).toEqual([]);
  });

  it('shows the hour of the last write, and asks the links again only when a link node changes', () => {
    const at = new Date(2026, 11, 3, 9, 5).toISOString();
    expect(timeOf({ ...link('L', 'other').state, writtenAt: at })).toBe('09:05');
    expect(timeOf(undefined)).toBe('');
    const nodes = [{ id: 'w', type: 'IfcWall', name: 'W', props: {} }, { id: 'L', type: 'LapinRenderLink', name: 'T', props: { flat: false } }];
    const before = linkSignature(nodes);
    expect(linkSignature([{ ...nodes[0], name: 'W2' }, nodes[1]])).toBe(before);
    expect(linkSignature([nodes[0], { ...nodes[1], props: { flat: true } }])).not.toBe(before);
    expect(linkSignature([nodes[0]])).toBe('');
  });
});
