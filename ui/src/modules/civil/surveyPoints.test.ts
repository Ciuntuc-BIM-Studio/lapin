import { describe, expect, it } from 'vitest';
import { hasSpacedDecimalComma, lowestElevation, surveyPoints } from './surveyPoints';

/** Terrain from points (in-app report #378): the points read as the engine reads them (CivilTests, the same cases). */
describe('survey points', () => {
  it('reads x y z and PENZD, a header and comments left out', () => {
    expect(surveyPoints('# header\n1,2,3\n4 5 6\n')).toEqual([{ x: 1, y: 2, z: 3 }, { x: 4, y: 5, z: 6 }]);
    expect(surveyPoints('7,4500.0,500.0,120.5,TREE')).toEqual([{ x: 500, y: 4500, z: 120.5 }]);
    expect(surveyPoints('x y z\n// a note\n0 0 100')).toEqual([{ x: 0, y: 0, z: 100 }]);
  });

  it('reads named points as a total station exports them (refused as "no points" before)', () => {
    const pts = surveyPoints('Name,N,E,Z,Code\nP1,512345.20,634210.55,245.37,CORNER\nST12;512350,00;634215,00;245,90;STATION\n');
    expect(pts).toEqual([{ x: 634210.55, y: 512345.2, z: 245.37 }, { x: 634215, y: 512350, z: 245.9 }]);
    expect(lowestElevation(pts)).toBe(245);
  });

  it('reads decimal commas between semicolons, a byte order mark and Windows line ends', () => {
    expect(surveyPoints('﻿X;Y;Z\r\n0;0;100,5\r\n10;0;101,2\r\n')).toEqual([{ x: 0, y: 0, z: 100.5 }, { x: 10, y: 0, z: 101.2 }]);
    expect(surveyPoints('﻿1 2 3\r\n4 5 6\r\n')).toEqual([{ x: 1, y: 2, z: 3 }, { x: 4, y: 5, z: 6 }]);
  });

  it('suggests the lowest point rounded down for ±0.00, none without points', () => {
    expect(lowestElevation(surveyPoints('0 0 100.5\n10 0 99.2\n10 10 102'))).toBe(99);
    expect(lowestElevation(surveyPoints('0 0 -3.5\n1 0 -2\n0 1 -1'))).toBe(-4);
    expect(lowestElevation([])).toBeNull();
    expect(surveyPoints('nothing here\n1 2')).toEqual([]);
  });
});

describe('a decimal comma between spaces', () => {
  it('is flagged, since it is read as two numbers', () => {
    expect(hasSpacedDecimalComma('0 0 100,50')).toBe(true);
    expect(surveyPoints('0 0 100,50')).toHaveLength(1);
  });
  it('is not flagged with ; or a tab, a point, or plain comma separators', () => {
    expect(hasSpacedDecimalComma('0;0;100,50')).toBe(false);
    expect(hasSpacedDecimalComma('0\t0\t100,50')).toBe(false);
    expect(hasSpacedDecimalComma('0 0 100.5')).toBe(false);
    expect(hasSpacedDecimalComma('1,2,3')).toBe(false);
    expect(hasSpacedDecimalComma('# 0 0 1,5')).toBe(false);
  });
});
