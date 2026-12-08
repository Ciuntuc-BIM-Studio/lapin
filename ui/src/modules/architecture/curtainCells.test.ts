import { describe, expect, it } from 'vitest';
import { CELL_NEW, clearKeys, fillArgs, lightArgs, panelJson, placeArgs, SASH_OPS } from './curtainCells';

describe('curtain panel types (report #133)', () => {
  it('send their kind\'s own fields only', () => {
    expect(panelJson({ kind: 'empty', thickness: 0.03, offset: 0.1 })).toEqual({ kind: 'empty' });
    expect(panelJson({ kind: 'glass', thickness: 0.024, offset: 0, frameWidth: 0.05, material: '' })).toEqual({ kind: 'glass', thickness: 0.024, offset: 0, material: null });
    expect(panelJson({ kind: 'framed', thickness: 0.03, offset: 0.02, infill: 'solid', material: 'Aluminium' })).toEqual({
      kind: 'framed', thickness: 0.03, offset: 0.02, frameWidth: 0.05, frameDepth: 0.06, inset: 0.01, infill: 'solid', frameMaterial: null, material: 'Aluminium',
    });
  });

  it('reset every cell\'s setting with the cells chosen', () => {
    expect(clearKeys(['panel'], ['panel:0:0', 'panel:1:0'])).toEqual(['panel', 'panel:0:0', 'panel:1:0']);
    expect(clearKeys(['panel:1:0'], ['panel:1:0'])).toEqual(['panel:1:0']);
  });
});

describe('a door or window in the chosen cells (forum topic 380)', () => {
  const place = { fit: false, align: 'left', offset: 0.1, sill: 0.9 };
  it('sends a window with its sill, a door without', () => {
    expect(placeArgs('window', 'w', ['panel:1:0'], 't', {}, place)).toEqual({ command: 'architecture.addCurtainWindow', args: { id: 'w', keys: ['panel:1:0'], fit: false, align: 'left', offset: 0.1, sill: 0.9, typeId: 't' } });
    expect(placeArgs('door', 'w', ['panel:1:0'], 't', {}, place).args).not.toHaveProperty('sill');
    expect(placeArgs('window', 'w', ['panel:1:0'], 't', {}, { ...place, fit: true }).args).not.toHaveProperty('sill');
  });

  it('makes a new type from its terms, under its kind', () => {
    const r = placeArgs('window', 'w', ['panel:0:0'], CELL_NEW, { lights: 2, operation: 'fixed' }, place);
    expect(r.args.window).toEqual({ lights: 2, operation: 'fixed' });
    expect(r.args).not.toHaveProperty('typeId');
    expect(placeArgs('door', 'w', ['panel:0:0'], CELL_NEW, { leaves: 1 }, place)).toMatchObject({ command: 'architecture.addCurtainDoor', args: { door: { leaves: 1 } } });
  });
});

describe('louvres, sashes and lights in the chosen cells (forum topic 420)', () => {
  it('sends a fixed louvre panel with its blades, a count only when one is given', () => {
    expect(panelJson({ kind: 'louvre', thickness: 0.03, offset: 0.01 })).toEqual({ kind: 'louvre', offset: 0.01, louvre: { blade: 'glass', width: 0.152, overlap: 0.012, angle: 0 }, material: null });
    expect(panelJson({ kind: 'louvre', thickness: 0.03, offset: 0, louvre: { blade: 'timber', width: 0.1, overlap: 0.01, angle: 30, count: 7 } }).louvre)
      .toEqual({ blade: 'timber', width: 0.1, overlap: 0.01, angle: 30, count: 7 });
  });

  it('fills a cell with a one-light window of the operation, its type reused', () => {
    expect(fillArgs('w', ['panel:0:0'], 'louvre')).toEqual({ id: 'w', keys: ['panel:0:0'], fit: true, window: { lights: 1, operation: 'louvre', reuse: true } });
    expect(SASH_OPS.map((o) => o.id)).not.toContain('louvre');
    expect(SASH_OPS.map((o) => o.id)).toContain('tilt-turn-left');
  });

  it('counts a light\'s column and row from 1 in the dialog, from 0 for the engine', () => {
    expect(lightArgs('t', 2, 1, 'w', ['panel:1:0'])).toEqual({ typeId: 't', col: 1, row: 0, id: 'w', keys: ['panel:1:0'] });
  });
});
