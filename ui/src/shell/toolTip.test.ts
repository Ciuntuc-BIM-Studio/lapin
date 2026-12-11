import { describe, expect, it } from 'vitest';
import { tipContent, tipPosition } from './toolTip';

describe('the tool tooltip', () => {
  it('says the name, the first key and the description', () => {
    expect(tipContent({ label: 'Line', tooltip: 'Draw a line' }, 'LI, L')).toEqual({ name: 'Line', keys: 'LI', description: 'Draw a line' });
  });
  it('shows the name only for a tool with no description or keys', () => {
    expect(tipContent({ label: 'Line' }, '')).toEqual({ name: 'Line' });
    expect(tipContent({ label: 'Line', tooltip: '  ' })).toEqual({ name: 'Line' });
  });
  it('stands under the button, inside the window, or above near the bottom', () => {
    const win = { w: 1000, h: 700 };
    expect(tipPosition({ left: 100, right: 140, top: 50, bottom: 80 }, { w: 200, h: 60 }, win)).toEqual({ left: 100, top: 86 });
    expect(tipPosition({ left: 950, right: 990, top: 50, bottom: 80 }, { w: 200, h: 60 }, win).left).toBe(796);
    expect(tipPosition({ left: 100, right: 140, top: 650, bottom: 680 }, { w: 200, h: 60 }, win).top).toBe(584);
  });
});
