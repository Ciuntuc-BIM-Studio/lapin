import { describe, expect, it } from 'vitest';
import { wheelNavigates } from './wheelNavigates';

const el = (inside: Element | null) => ({ closest: (sel: string) => (sel === 'svg' ? inside : null) }) as unknown as Element;

describe('wheelNavigates', () => {
  const canvas = {} as EventTarget;
  it('navigates over the canvas', () => expect(wheelNavigates(canvas, canvas, { contains: () => false })).toBe(true));
  it('navigates over an SVG overlay inside the host (a support label)', () => {
    const svg = {} as Element;
    expect(wheelNavigates(el(svg), canvas, { contains: (n) => n === svg })).toBe(true);
  });
  it('does not take an SVG outside the host, or a target with no SVG', () => {
    const svg = {} as Element;
    expect(wheelNavigates(el(svg), canvas, { contains: () => false })).toBe(false);
    expect(wheelNavigates(el(null), canvas, { contains: () => true })).toBe(false);
    expect(wheelNavigates(null, canvas, { contains: () => true })).toBe(false);
  });
});
