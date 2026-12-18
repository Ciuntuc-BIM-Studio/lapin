import { describe, expect, it } from 'vitest';
import { cardOrder, finishOf, pictureOf, roofKind, saveArgs, wallThickness, withFrame, withRoof, withWallThickness } from './styleRules';
import type { LayoutStyle } from './StylesDialog';

const TRADITIONAL = {
  types: { shell: { name: 'Rendered clay block 435', layers: [
    { material: 'Lime render', thickness: 0.02 }, { material: 'Mineral wool insulation', thickness: 0.1 },
    { material: 'Clay masonry block', thickness: 0.3, core: true }, { material: 'Interior plaster', thickness: 0.015 }] } },
  roof: { kind: 'gable', pitch: 40, overhang: 0.6 },
  frame: '#f4f1ea',
};

describe('the Look step\'s style cards (decision 3849): three fields mapped onto the style\'s rules', () => {
  it('reads the shell walls\' thickness from a thickness, a type\'s layers, or Lapin\'s default; none for a type named', () => {
    expect(wallThickness(TRADITIONAL)).toBeCloseTo(0.435, 9);
    expect(wallThickness({ types: { shell: 0.38 } })).toBe(0.38);
    expect(wallThickness({})).toBe(0.3);
    expect(wallThickness({ types: { shell: 'My wall type' } })).toBeNull();
  });

  it('sets the thickness on the core of a layered type, naming the type again so the build makes it anew', () => {
    const r = withWallThickness(TRADITIONAL, 0.485) as typeof TRADITIONAL;
    expect(r.types.shell.name).toBe('Rendered clay block 485');
    expect(r.types.shell.layers[2]!.thickness).toBeCloseTo(0.35, 9);
    expect(wallThickness(r)).toBeCloseTo(0.485, 9);
    expect(TRADITIONAL.types.shell.layers[2]!.thickness).toBe(0.3); // the style given is not changed
    // Thinner than the other layers: a plain thickness.
    expect((withWallThickness(TRADITIONAL, 0.1) as { types: { shell: unknown } }).types.shell).toBe(0.1);
    expect(withWallThickness({ types: { partition: 0.12 } }, 0.4)).toEqual({ types: { partition: 0.12, shell: 0.4 } });
  });

  it('maps the roof to the card\'s four kinds, keeping a sloped roof\'s pitch and eaves', () => {
    expect(roofKind(TRADITIONAL.roof)).toBe('gable');
    expect(roofKind('hipped')).toBe('hipped');
    expect(roofKind({ kind: 'flat', parapet: 0.6 })).toBe('flat');
    expect(roofKind(undefined)).toBe('none');
    expect(withRoof(TRADITIONAL, 'hipped').roof).toEqual({ kind: 'hipped', pitch: 40, overhang: 0.6 });
    expect(withRoof(TRADITIONAL, 'flat').roof).toEqual({ kind: 'flat', parapet: 0.6 });
    expect(withRoof({}, 'gable').roof).toEqual({ kind: 'gable', pitch: 40, overhang: 0.5 });
    expect('roof' in withRoof(TRADITIONAL, 'none')).toBe(false);
    expect(withFrame(TRADITIONAL, '#112233').frame).toBe('#112233');
  });

  it('draws each card from its rules: the walls\' finish by their outer layer, the roof, the frames', () => {
    expect(finishOf(TRADITIONAL).label).toBe('lime render');
    expect(finishOf({ types: { shell: { layers: [{ material: 'Facing brick', thickness: 0.115 }] } } }).label).toBe('brick');
    expect(finishOf({}).label).toBe('render');
    expect(pictureOf({ rules: TRADITIONAL, frame: '#f4f1ea' })).toEqual({ wall: '#efe7d6', roof: 'gable', frame: '#f4f1ea', label: 'lime render' });
  });

  it('saves a built-in style by its id as the project\'s copy of the same name, and orders the cards Lapin\'s first', () => {
    const modern: LayoutStyle = { id: 'builtin:modern', name: 'Modern', rules: {}, builtIn: true };
    expect(saveArgs(modern, { frame: '#000000' })).toEqual({ id: 'builtin:modern', name: 'Modern', rules: { frame: '#000000' } });
    const styles: LayoutStyle[] = [{ id: 'a', name: 'Brick house', rules: {} }, { id: 'builtin:brick', name: 'Brick', rules: {} }, modern, { id: 'builtin:traditional', name: 'Traditional', rules: {} }];
    expect(cardOrder(styles).map((s) => s.name)).toEqual(['Modern', 'Traditional', 'Brick', 'Brick house']);
  });
});
