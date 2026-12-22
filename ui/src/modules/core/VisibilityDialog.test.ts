import { describe, expect, it } from 'vitest';
import { categoryName, clean, hiddenParent, moveRow, sharedSetNotice, withLayerLines, withPattern } from './VisibilityDialog';

describe('Visibility / Graphics rows', () => {
  it('drop what says nothing, keeping a shown that is not the default', () => {
    expect(clean({ hidden: false, lineColor: '', fillColor: '#ff0000' }, false)).toEqual({ fillColor: '#ff0000' });
    expect(clean({ hidden: false }, true)).toEqual({ hidden: false });
    expect(clean({ hidden: true, sub: {} }, false)).toEqual({ hidden: true });
    expect(clean({ sub: { finishes: { hidden: true } } }, false)).toEqual({ sub: { finishes: { hidden: true } } });
  });

  it('name the categories and subcategories the engine sends', () => {
    expect(categoryName('steelConnections')).toBe('Steel connections');
    expect(categoryName('otherLayers')).toBe('Other layers');
    expect(categoryName('mep')).toBe('MEP');
    expect(categoryName('longitudinal')).toBe('Longitudinal bars');
    expect(categoryName('stirrups')).toBe('Stirrups and ties');
    expect(categoryName('sets')).toBe('Rebar sets');
    expect(categoryName('somethingNew')).toBe('SomethingNew');
  });

  it('name the site categories and the site levels, and show a platform hidden with Topography (forum topic 546)', () => {
    expect(categoryName('platforms')).toBe('Platforms and ditches');
    expect(categoryName('hardscapes')).toBe('Hardscapes');
    expect(categoryName('siteLevels')).toBe('Site levels');
    // The structural analysis' support symbols (decision 4302).
    expect(categoryName('supports')).toBe('Supports (analysis)');
    const parents = { platforms: 'topography' };
    expect(hiddenParent(parents, { topography: { hidden: true } }, 'platforms')).toBe('topography');
    expect(hiddenParent(parents, { topography: { hidden: false } }, 'platforms')).toBeNull();
    expect(hiddenParent(parents, undefined, 'platforms')).toBeNull();
    expect(hiddenParent(parents, { topography: { hidden: true } }, 'hardscapes')).toBeNull();
  });

  it('move a view\'s filters up and down, never past the ends', () => {
    expect(moveRow(['a', 'b', 'c'], 2, -1)).toEqual(['a', 'c', 'b']);
    expect(moveRow(['a', 'b', 'c'], 0, -1)).toEqual(['a', 'b', 'c']);
    expect(moveRow(['a', 'b', 'c'], 2, 1)).toEqual(['a', 'b', 'c']);
    expect(categoryName('roomTags')).toBe('Room tags');
  });

  it('give a category\'s layer lines (separation) a pen, a line type and a colour, apart from its cut and projection, and clear them', () => {
    const one = withLayerLines({ cut: { pen: 7 } }, { pen: 2 });
    expect(one).toEqual({ cut: { pen: 7 }, separation: { pen: 2 } });
    const two = withLayerLines(one, { color: '#ff0000', pattern: 'dashed' });
    expect(two).toEqual({ cut: { pen: 7 }, separation: { pen: 2, color: '#ff0000', pattern: 'dashed' } });
    expect(withLayerLines(two, { pen: undefined, pattern: '' })).toEqual({ cut: { pen: 7 }, separation: { color: '#ff0000' } });
    expect(withLayerLines(two, { pen: undefined, pattern: undefined, color: undefined })).toEqual({ cut: { pen: 7 } });
    // A pattern for the category's cut and projection leaves the layer lines as they are.
    expect(withPattern(two, 'hidden')?.separation).toEqual({ pen: 2, color: '#ff0000', pattern: 'dashed' });
    expect(clean({ lines: withLayerLines(undefined, { pen: undefined }) }, false)).toEqual({});
  });

  it('draw a category\'s cut and projection lines in a pattern, and as styled again', () => {
    const dashed = withPattern({ cut: { pen: 7 } }, 'dashed');
    expect(dashed).toEqual({ cut: { pen: 7, pattern: 'dashed' }, projection: { pattern: 'dashed' } });
    expect(withPattern(dashed, '')).toEqual({ cut: { pen: 7 } });
    expect(clean({ lines: {}, transparency: 0, halftone: true }, false)).toEqual({ halftone: true });
  });
});

describe('the shared graphics set notice', () => {
  const sets = [{ id: 's1', name: 'Plans' }];
  it('shows for a view following its style\'s set, naming the set and how many views use it', () => {
    expect(sharedSetNotice({ graphicsSet: 's1', fromStyle: true, usedBy: 4, sets })).toEqual({ name: 'Plans', views: 4, fromStyle: true });
    expect(sharedSetNotice({ graphicsSet: 's1', fromStyle: true, usedBy: 1, sets })?.views).toBe(1);
  });
  it('shows for a chosen set only when another view takes it too', () => {
    expect(sharedSetNotice({ graphicsSet: 's1', fromStyle: false, usedBy: 2, sets })).not.toBeNull();
    expect(sharedSetNotice({ graphicsSet: 's1', fromStyle: false, usedBy: 1, sets })).toBeNull();
  });
  it('stays away from a view\'s own graphics', () => {
    expect(sharedSetNotice({ graphicsSet: null, fromStyle: false, usedBy: 0, sets })).toBeNull();
  });
});
