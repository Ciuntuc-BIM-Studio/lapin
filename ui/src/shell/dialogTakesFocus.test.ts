/** The top dialog takes the focus when it opens or when the focus is lost, not from a box asked over it (filming, decision 1154). */

import { describe, expect, it } from 'vitest';
import { dialogTakesFocus } from './Dialog';

describe('dialogTakesFocus', () => {
  it('a dialog that just opened takes the focus', () => {
    expect(dialogTakesFocus({ topIsNew: true, focusLost: false, focusInTop: false })).toBe(true);
  });
  it('the focus fallen to nothing goes back to the dialog', () => {
    expect(dialogTakesFocus({ topIsNew: false, focusLost: true, focusInTop: false })).toBe(true);
  });
  it('a field outside the dialog that has the focus keeps it as the page changes (the Save as box over Export 3D)', () => {
    expect(dialogTakesFocus({ topIsNew: false, focusLost: false, focusInTop: false })).toBe(false);
  });
  it('the focus already in the dialog stays where it is', () => {
    expect(dialogTakesFocus({ topIsNew: true, focusLost: false, focusInTop: true })).toBe(false);
  });
});
