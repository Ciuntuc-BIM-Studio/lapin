/** Editing a placed symbol's symbol from the drawing (in-app idea #291). */

import { beforeEach, describe, expect, it, vi } from 'vitest';

const sym = vi.hoisted(() => ({
  getSymbol: vi.fn(),
  listSymbols: vi.fn(async () => ({ items: [{ id: 'builtin:north', name: 'North arrow' }, { id: 'p1', name: 'North arrow (copy)' }], categories: [] })),
  createSymbol: vi.fn(async () => ({ id: 'p2', name: 'North arrow (copy) 2' })),
  setSymbol: vi.fn(async () => ({})),
}));
vi.mock('./symbols', () => sym);
const ui = vi.hoisted(() => ({ notify: vi.fn(), state: {} as Record<string, unknown> }));
vi.mock('../../../app/store', () => ({ notify: ui.notify, useUi: { setState: (p: Record<string, unknown>) => Object.assign(ui.state, p) } }));

import { editPlacedSymbol } from './symbolEdit';
import { placedSymbolOf, symbolsDialog } from './symbolModel';

beforeEach(() => {
  vi.clearAllMocks();
  symbolsDialog.open = null; symbolsDialog.edit = false;
  for (const k of Object.keys(ui.state)) delete ui.state[k];
});

describe('a placed symbol\'s symbol in the editor', () => {
  it('opens the project\'s own symbol as it is', async () => {
    sym.getSymbol.mockResolvedValueOnce({ id: 'p1', name: 'Mine', builtin: false, uses: 1, def: {} });
    await editPlacedSymbol('inst', 'p1');
    expect(sym.createSymbol).not.toHaveBeenCalled();
    expect(symbolsDialog).toMatchObject({ open: 'p1', edit: true });
    expect(ui.state.dialog).toBe('symbols');
  });

  it('copies a built-in one (read only) into the project, points the placed symbol at the copy, says so and opens the copy', async () => {
    sym.getSymbol.mockResolvedValueOnce({ id: 'builtin:north', name: 'North arrow', builtin: true, uses: 3, def: {} });
    await editPlacedSymbol('inst', 'builtin:north');
    expect(sym.createSymbol).toHaveBeenCalledWith({ from: 'builtin:north', name: 'North arrow (copy) 2' });
    expect(sym.setSymbol).toHaveBeenCalledWith(['inst'], { symbolId: 'p2' });
    expect(ui.notify).toHaveBeenCalledWith(expect.stringMatching(/read only.*copy in the project/));
    expect(symbolsDialog).toMatchObject({ open: 'p2', edit: true });
  });

  it('says so when its symbol is gone, and opens nothing', async () => {
    sym.getSymbol.mockResolvedValueOnce(null);
    await editPlacedSymbol('inst', 'gone');
    expect(ui.notify).toHaveBeenCalled();
    expect(symbolsDialog.open).toBeNull();
  });
});

describe('placedSymbolOf', () => {
  it('is the symbol id of a placed symbol, else null', () => {
    expect(placedSymbolOf({ type: 'IfcAnnotation', props: { predefinedType: 'SYMBOL', symbolId: 's1' } })).toBe('s1');
    expect(placedSymbolOf({ type: 'IfcAnnotation', props: { predefinedType: 'TEXT' } })).toBeNull();
    expect(placedSymbolOf({ type: 'IfcWall', props: { predefinedType: 'SYMBOL', symbolId: 's1' } })).toBeNull();
    expect(placedSymbolOf(undefined)).toBeNull();
  });
});
