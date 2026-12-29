/** Forum topic 404, post 8 (decision 4947): a click on a dimension's value, the element selected moving and the other end staying. */

import { afterEach, describe, expect, it } from 'vitest';
import { dimensionValueAt, drivePrompt, moverOf } from './dimensionEdit';
import { setPrefs } from '../app/prefs';

describe('which element a typed dimension value moves', () => {
  const d = { segment: 1, ends: [['w0'], ['w3'], ['o1', 'door1'], null] };

  it('the selected element at one end of the segment, whichever end it is', () => {
    expect(moverOf(d, ['w3'])).toBe('w3');
    expect(moverOf(d, ['door1'])).toBe('door1');
  });

  it('none with nothing selected, several selected, or one at neither end: the dimension drives as before', () => {
    expect(moverOf(d, [])).toBeNull();
    expect(moverOf(d, ['w3', 'door1'])).toBeNull();
    expect(moverOf(d, ['w0'])).toBeNull();
    expect(moverOf({ segment: 2, ends: d.ends }, ['door1'])).toBe('door1');
  });

  it('asks naming what moves and what stays', () => {
    expect(drivePrompt({ moves: [{ id: 'door1', name: 'Door 1' }], stays: [{ id: 'w', name: 'Wall 2' }] }))
      .toEqual({ text: 'Dimension value ({unit}){which}: „{moves}” moves, „{stays}” stays', vars: { moves: 'Door 1', stays: 'Wall 2' } });
    expect(drivePrompt({ moves: [{ id: 'a', name: 'A' }, { id: 'b', name: 'B' }], stays: [{ id: 'c', name: 'C' }] }).text)
      .toBe('Dimension value ({unit}){which}: „{moves}” and what follows it move, „{stays}” stays');
    expect(drivePrompt({ moves: [{ id: 'a', name: 'A' }], stays: [] }).text).toBe('Dimension value ({unit}){which}: „{moves}” moves');
    expect(drivePrompt({}).text).toBe('Dimension value ({unit}){which}: the element moves to match');
  });
});

describe('the dimension value a click lands on', () => {
  afterEach(() => setPrefs({ dimensionValueClick: true }));
  const nodes = new Map([['d1', { props: { predefinedType: 'DIMENSION' } }], ['t1', { props: { predefinedType: 'TEXT' } }]]);
  const marks = [
    { id: 'd1', data: { texts: [[1, 0.2], null, [5, 0.2]] } },
    { id: 't1', data: { texts: [[1, 0.2]] } },
  ];

  it('the nearest value within reach, with its segment', () => {
    expect(dimensionValueAt({ x: 1.05, y: 0.2 }, 0.1, marks, nodes, [])).toEqual({ id: 'd1', segment: 0 });
    expect(dimensionValueAt({ x: 5, y: 0.25 }, 0.1, marks, nodes, ['wall'])).toEqual({ id: 'd1', segment: 2 });
    expect(dimensionValueAt({ x: 3, y: 0.2 }, 0.1, marks, nodes, [])).toBeNull();
  });

  it('not on a dimension selected alone (its value\'s grip), nor with the click turned off in Preferences', () => {
    expect(dimensionValueAt({ x: 1, y: 0.2 }, 0.1, marks, nodes, ['d1'])).toBeNull();
    setPrefs({ dimensionValueClick: false });
    expect(dimensionValueAt({ x: 1, y: 0.2 }, 0.1, marks, nodes, [])).toBeNull();
  });
});
