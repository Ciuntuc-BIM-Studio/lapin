import { describe, expect, it } from 'vitest';
import { crsFile, paramsFromCheck, projFromParams, readCrsFile } from './crs';

const GREEK = '+proj=tmerc +lat_0=0 +lon_0=24 +k=0.9996 +x_0=500000 +y_0=0 +ellps=GRS80 +towgs84=-199.87,74.79,246.62,0,0,0,0 +units=m +no_defs';

describe('custom coordinate systems', () => {
  it('writes the Greek Grid by its parameters as the PROJ string of forum topic 427', () => {
    expect(projFromParams({ kind: 'tmerc', ellps: 'GRS80', lat0: 0, lon0: 24, k: 0.9996, x0: 500000, y0: 0, towgs84: [-199.87, 74.79, 246.62] })).toBe(GREEK);
  });

  it('writes UTM by its zone, a Lambert conic by its parallels, and no shift when none is given', () => {
    expect(projFromParams({ kind: 'utm', ellps: 'WGS84', zone: 34, south: true })).toBe('+proj=utm +zone=34 +south +ellps=WGS84 +units=m +no_defs');
    expect(projFromParams({ kind: 'lcc', ellps: 'clrk80ign', lat1: 49.5, lon0: 0, k: 0.999877341, x0: 600000, y0: 200000, towgs84: [-168, -60, 320, 0, 0, 0, 0] }))
      .toBe('+proj=lcc +lat_0=49.5 +lon_0=0 +lat_1=49.5 +lat_2=49.5 +k_0=0.999877341 +x_0=600000 +y_0=200000 +ellps=clrk80ign +towgs84=-168,-60,320,0,0,0,0 +units=m +no_defs');
    expect(projFromParams({ kind: 'merc', ellps: 'WGS84', towgs84: [1, 2] })).toBe('+proj=merc +lon_0=0 +k=1 +x_0=0 +y_0=0 +ellps=WGS84 +units=m +no_defs');
  });

  it('takes a checked system back into the form, not a geographic one', () => {
    expect(paramsFromCheck({ kind: 'tmerc', ellipsoid: 'GRS80', lon0: 24, k: 0.9996, x0: 500000, towgs84: [-199.87, 74.79, 246.62, 0, 0, 0, 0] }))
      .toMatchObject({ kind: 'tmerc', ellps: 'GRS80', lon0: 24 });
    expect(paramsFromCheck({ kind: 'longlat', ellipsoid: 'WGS84' })).toBeNull();
    expect(paramsFromCheck({ kind: 'tmerc', ellipsoid: null })).toBeNull();
  });

  it('keeps a system in a library file and reads it back; refuses another file', () => {
    const text = crsFile(' Greek Grid (survey) ', GREEK);
    expect(JSON.parse(text)).toMatchObject({ format: 'lapin-crs', version: 1, name: 'Greek Grid (survey)', proj: GREEK });
    expect(readCrsFile(text)).toEqual({ name: 'Greek Grid (survey)', proj: GREEK });
    expect(() => readCrsFile('{"format":"lapin-rules"}')).toThrow('This is not a coordinate system file.');
    expect(() => readCrsFile('not json')).toThrow('This is not a coordinate system file.');
    expect(() => readCrsFile('{"format":"lapin-crs","name":"x","proj":"EPSG:2100"}')).toThrow('no PROJ string');
  });
});
