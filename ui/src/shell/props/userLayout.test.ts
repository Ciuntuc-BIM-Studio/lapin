/** The user's arrangement of a class's Properties (forum topic 571, step 3; decision 5181). */

import { describe, expect, it, vi } from 'vitest';
import { mergeRegistries, registryOf, resolveLayout, type LayoutItem } from './descriptors';
import { applyUserLayout, hiddenNames, isEmptyUserLayout, moveRow, readUserLayout, setHidden, setStep, toggleStar } from './userLayout';
import shellProperties from './properties.json';
import architectureProperties from '../../modules/architecture/props/properties.json';
import wallLayout from '../../modules/architecture/props/wall.json';

const registry = mergeRegistries(registryOf(shellProperties), registryOf(architectureProperties));
const ROWS = new Set(['layer', 'storey', 'baseOffset', 'baseElevation', 'pinned', 'linkedTo', 'type', 'buildUp', 'ownMaterial', 'thickness', 'height', 'length', 'axisLength', 'referenceLine', 'referenceOffset', 'arcRise', 'arcRadius', 'arcAngle', 'lean', 'leanFrom', 'leanOpenings', 'profile', 'layersRun', 'top', 'topOffset', 'finishedFloor']);
const base = () => resolveLayout(wallLayout, registry, { rows: ROWS, sections: ['autoJoin'], fields: ['height', 'cutPriority'] });
const names = (items: readonly LayoutItem[]) => items.map((i) => (i.kind === 'section' ? `@${i.id}` : i.name));
const geometry = (r: ReturnType<typeof base>) => names(r.tabs.model?.main.basic?.find((g) => g.label === 'Geometry')?.items ?? []);

describe('an arrangement', () => {
  it('changes nothing when it is empty: the same layout, no starred rows', () => {
    const r = base();
    const a = applyUserLayout(r, undefined);
    expect(a.layout).toBe(r);
    expect(a.mine).toEqual([]);
    expect(isEmptyUserLayout({})).toBe(true);
  });

  it('collects the starred rows in the user\'s order and leaves them in their own places', () => {
    const r = base();
    const a = applyUserLayout(r, { myProperties: ['length', 'height'] });
    expect(names(a.mine)).toEqual(['length', 'height']);
    expect(geometry(a.layout)).toEqual(geometry(r));
  });

  it('moves a row to the end of another sub-category and leaves the rest as it was', () => {
    const a = applyUserLayout(base(), { move: { height: 'model.basic.Location' } });
    expect(geometry(a.layout)).not.toContain('height');
    expect(names(a.layout.tabs.model?.main.basic?.find((g) => g.label === 'Location')?.items ?? []).at(-1)).toBe('height');
  });

  it('hides a row, and a sub-category left without rows with it', () => {
    const r = base();
    const a = applyUserLayout(r, { hide: ['height', 'thickness'] });
    expect(geometry(a.layout)).not.toContain('height');
    expect(geometry(a.layout)).toContain('length');
    const all = applyUserLayout(r, { hide: ['hatchAlignment'] });
    expect(all.layout.tabs.view?.groups ?? []).toEqual([]);
  });

  it('skips a name or sub-category that is not there, with a message, and never empties the panel', () => {
    const warn = vi.fn();
    const r = base();
    const a = applyUserLayout(r, { myProperties: ['nope'], move: { height: 'model.basic.Gone', ghost: 'model.basic.Location' } }, warn);
    expect(warn).toHaveBeenCalledTimes(3);
    expect(geometry(a.layout)).toEqual(geometry(r));
    expect(a.mine).toEqual([]);
  });

  it('is edited by small changes that keep only what differs', () => {
    let u = toggleStar(undefined, 'height');
    expect(u).toEqual({ myProperties: ['height'] });
    u = moveRow(setStep(setHidden(toggleStar(u, 'length'), 'axisLength', true), 'height', 25), 'arcRise', 'model.basic.Location');
    expect(u).toEqual({ myProperties: ['height', 'length'], hide: ['axisLength'], move: { arcRise: 'model.basic.Location' }, step: { height: 25 } });
    expect(hiddenNames(u)).toEqual(['axisLength']);
    u = toggleStar(toggleStar(u, 'height'), 'length');
    u = setStep(moveRow(setHidden(u, 'axisLength', false), 'arcRise', null), 'height', null);
    expect(isEmptyUserLayout(u)).toBe(true);
  });

  it('reads a stored file that is not one as nothing', () => {
    expect(readUserLayout('x')).toEqual({});
    expect(readUserLayout({ hide: 'height', move: [1], step: { a: 'x' }, myProperties: [1, 'a', 'a'] })).toEqual({ myProperties: ['a'] });
  });
});
