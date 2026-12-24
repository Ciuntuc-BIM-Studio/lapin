import { describe, expect, it } from 'vitest';
import { widgetMenu } from './widgetMenu';

describe('the menu of a floating widget (audit P12)', () => {
  it('offers What is this? and, where a switch exists, Hide this', () => {
    expect(widgetMenu('sel-mini-bar')?.map((i) => i.label)).toEqual(['What is this?', 'Hide this']);
    expect(widgetMenu('hud-card')?.map((i) => i.label)).toEqual(['What is this?']);
  });
  it('is null for anything else', () => { expect(widgetMenu('error')).toBeNull(); });
});
