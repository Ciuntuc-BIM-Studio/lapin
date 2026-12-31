/** The Properties panel's two columns (forum topic 661 item 1.1, topic 571; decision 5180). */

import { describe, expect, it } from 'vitest';
import { DEFAULT_PREFS, readPrefs } from '../../app/prefs';
import { dragNameWidth, NAME_WIDTH_DEFAULT, NAME_WIDTH_MAX, NAME_WIDTH_MIN, nameWidthByKey, STACK_BELOW, stacked } from './columns';

describe('the divider', () => {
  it('moves by the share of the panel the pointer travelled, within its limits', () => {
    expect(dragNameWidth(40, 50, 500)).toBe(50);
    expect(dragNameWidth(40, -50, 500)).toBe(30);
    expect(dragNameWidth(40, 5000, 500)).toBe(NAME_WIDTH_MAX);
    expect(dragNameWidth(40, -5000, 500)).toBe(NAME_WIDTH_MIN);
    expect(dragNameWidth(40, 30, 0)).toBe(40);
  });

  it('moves by the arrow keys (Shift: further) and returns to the default on Home', () => {
    expect(nameWidthByKey(40, 'ArrowRight', false)).toBe(42);
    expect(nameWidthByKey(40, 'ArrowLeft', true)).toBe(30);
    expect(nameWidthByKey(64, 'ArrowRight', true)).toBe(NAME_WIDTH_MAX);
    expect(nameWidthByKey(52, 'Home', false)).toBe(NAME_WIDTH_DEFAULT);
    expect(nameWidthByKey(40, 'a', false)).toBeNull();
  });

  it('stacks the names over the values under the least width, never for an unmeasured panel', () => {
    expect(stacked(STACK_BELOW - 1)).toBe(true);
    expect(stacked(STACK_BELOW)).toBe(false);
    expect(stacked(0)).toBe(false);
  });
});

describe('what is kept on this computer', () => {
  it('has no divider of its own until the user moves it, and keeps it within limits', () => {
    expect(DEFAULT_PREFS.propsNameWidth).toBeNull();
    expect(readPrefs({}).propsNameWidth).toBeNull();
    expect(readPrefs({ propsNameWidth: 52 }).propsNameWidth).toBe(52);
    expect(readPrefs({ propsNameWidth: 5 }).propsNameWidth).toBe(NAME_WIDTH_MIN);
    expect(readPrefs({ propsNameWidth: 'wide' }).propsNameWidth).toBeNull();
  });

  it('reads the arrangement of each class and drops what is not one', () => {
    expect(readPrefs({}).propsUser).toEqual({});
    expect(readPrefs({ propsUser: { IfcWall: { myProperties: ['height', 3], step: { height: 25, length: -1 } }, IfcDoor: 'x', IfcSlab: {} } }).propsUser)
      .toEqual({ IfcWall: { myProperties: ['height'], step: { height: 25 } } });
  });
});
