import { describe, expect, it } from 'vitest';
import { DEFAULT_UNDERLAY_STYLE, normalizeUnderlayStyle, setUnderlayStyle, tintMatrix, useUnderlayStyle } from './underlay';

describe('underlay style', () => {
  it('keeps the old grey look by default', () => {
    expect(normalizeUnderlayStyle(undefined)).toEqual(DEFAULT_UNDERLAY_STYLE);
  });
  it('refuses a bad colour and clamps the opacity', () => {
    expect(normalizeUnderlayStyle({ color: 'red', opacity: 7 })).toEqual({ color: null, opacity: 1 });
    expect(normalizeUnderlayStyle({ color: '#FF0000', opacity: 0 })).toEqual({ color: '#ff0000', opacity: 0.05 });
  });
  it('is set per plan and merged', () => {
    setUnderlayStyle('plan:a', { color: '#00ff00' });
    setUnderlayStyle('plan:a', { opacity: 0.5 });
    expect(useUnderlayStyle.getState().of['plan:a']).toEqual({ color: '#00ff00', opacity: 0.5 });
    expect(useUnderlayStyle.getState().of['plan:b']).toBeUndefined();
  });
  it('tints every pixel in the colour, alpha kept', () => {
    expect(tintMatrix('#ff8000')).toBe('0 0 0 0 1.0000 0 0 0 0 0.5020 0 0 0 0 0.0000 0 0 0 1 0');
  });
});
