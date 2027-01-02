import { describe, expect, it } from 'vitest';
import { pastLimit, rowsInSight, typedNumber, undulationOf, type SurveyedPoint } from './surveyTable';

const point = (index: number, more: Partial<SurveyedPoint> = {}): SurveyedPoint => ({ index, name: String(index), code: '', e: 0, n: 0, z: 0, on: true, ...more });

describe('the table of a survey', () => {
  it('reads a number with a comma or a point, and nothing that is not one', () => {
    expect([typedNumber('0,05'), typedNumber(' 0.05 '), typedNumber(''), typedNumber('a'), typedNumber('1e309')]).toEqual([0.05, 0.05, null, null, null]);
  });
  it('takes an undulation the geoid can have, or none', () => {
    expect([undulationOf('45,4'), undulationOf('-30'), undulationOf('0'), undulationOf('  ')]).toEqual([45.4, -30, 0, undefined]);
    expect([undulationOf('450'), undulationOf('N')]).toEqual([null, null]);
  });
  it('counts what a limit turns off: on, less precise, on no line', () => {
    const points = [point(0, { sigmaZ: 0.02 }), point(1, { sigmaZ: 0.3 }), point(2, { sigmaZ: 0.3, on: false }), point(3, { sigmaZ: 0.3, line: 'wall1 F' }), point(4)];
    expect([pastLimit(points, 0.1), pastLimit(points, 0.01), pastLimit(points, null), pastLimit(points, 0)]).toEqual([1, 2, 0, 0]);
  });
  it('draws the rows in sight of a long one, and never past its end', () => {
    expect(rowsInSight(5, 0, 380, 24)).toEqual({ from: 0, to: 5 });
    expect(rowsInSight(5000, 24_000, 380, 24)).toEqual({ from: 992, to: 1024 });
    expect(rowsInSight(5000, 119_620, 380, 24).to).toBe(5000);
    // Scrolled far down, then the table is a short one.
    expect(rowsInSight(3, 24_000, 380, 24)).toEqual({ from: 0, to: 3 });
  });
});
