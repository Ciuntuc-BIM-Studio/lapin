import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { escalatorAbout, escalatorGrips, escalatorOutline, escalatorSize, isConveyor, profilePath } from './escalator';

const node = (props: Record<string, unknown>): NodeDto => ({ id: 'e', type: 'IfcTransportElement', name: 'e', props } as unknown as NodeDto);

describe('escalators and moving walkways (issue #4)', () => {
  it('tells an escalator or a walkway from an elevator', () => {
    expect(isConveyor(node({ predefinedType: 'ESCALATOR' }))).toBe(true);
    expect(isConveyor(node({ predefinedType: 'MOVINGWALKWAY' }))).toBe(true);
    expect(isConveyor(node({ predefinedType: 'ELEVATOR', drive: 'mrl' }))).toBe(false);
  });

  it('is as long as the engine builds it: two ends and the incline, a horizontal walkway as drawn', () => {
    const esc = escalatorSize({ conveyor: 'escalator', stepWidth: 1, inclination: 30, flatSteps: 2 }, 4.5, 3);
    expect(esc.width).toBeCloseTo(1.6, 6);
    expect(esc.length).toBeCloseTo(2 * 2.4 + 4.5 / Math.tan(Math.PI / 6), 6);
    const walk = escalatorSize({ conveyor: 'walkway', palletWidth: 1.2, inclination: 0 }, 4.5, 25);
    expect(walk.length).toBe(25);
    expect(walk.width).toBeCloseTo(1.8, 6);
    expect(escalatorAbout({ conveyor: 'escalator', stepWidth: 0.8, inclination: 30, speed: 0.5 })).toBe('800 mm · 30° · 0.5 m/s');
  });

  it('draws its outline along the way it climbs, and turns about its lower end', () => {
    const o = escalatorOutline({ x: 0, y: 0 }, { x: 0, y: 5 }, 10, 2);
    expect(o.map((p) => [Math.round(p.x * 1000) / 1000, Math.round(p.y * 1000) / 1000])).toEqual([[1, 0], [1, 10], [-1, 10], [-1, 0]]);
    const [move, turn] = escalatorGrips(node({ at: [1, 2], rotation: 0 }));
    expect(move.at).toEqual({ x: 1, y: 2 });
    expect(turn.at).toEqual({ x: 3, y: 2 });
    expect(turn.step!({ x: 1, y: 5 })).toEqual({ command: 'element.transform', args: { ids: ['e'], op: 'rotate', center: [1, 2], angle: 90 } });
    expect(profilePath([0, 0, 1, 1, 2, 1], true)).toBe('M0.000 0.000 L1.000 -1.000 L2.000 -1.000 Z');
  });
});
