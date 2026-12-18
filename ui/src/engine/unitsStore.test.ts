import { describe, expect, it } from 'vitest';
import { areaText, formatLength, lengthText, parseImperial, parseLength, parseScaleText, plainAreaText, scaleText, toStep, useStandards, volumeText } from './unitsStore';

describe('area rounding (report #76, decision 471)', () => {
  it('rounds an area half up to the step, as the engine does', () => {
    expect(toStep(12.27, 0.5)).toBe(12.5);
    expect(toStep(12.27, 1)).toBe(12);
    expect(toStep(12.27, 0.1)).toBe(12.3);
    expect(toStep(12.25, 0.5)).toBe(12.5);
    expect(toStep(12.74, 0.5)).toBe(12.5);
    expect(toStep(12.75, 0.5)).toBe(13);
    expect(toStep(12.5, 1)).toBe(13);
    expect(toStep(12.25, 0.1)).toBe(12.3);
  });
  it('writes an area to the hundredth, or to the project step', () => {
    expect(areaText(12.27, null, 'mm')).toBe('12.27 m²');
    expect(areaText(12.27, 0.5, 'mm')).toBe('12.5 m²');
    expect(areaText(12.1, 0.5, 'm')).toBe('12.0 m²');
    expect(areaText(12.27, 1, 'cm')).toBe('12 m²');
    expect(areaText(12.27, 0.1, 'mm')).toBe('12.3 m²');
    // Square feet in an imperial project, rounded in square feet: 12.27 m² is 132.07 ft².
    expect(areaText(12.27, null, 'ft-in')).toBe('132.1 ft²');
    expect(areaText(12.27, 1, 'in')).toBe('132 ft²');
  });
  it('takes the project step from the standards', () => {
    useStandards.setState({ areaRounding: 0.5 });
    expect(areaText(12.27, undefined, 'mm')).toBe('12.5 m²');
    useStandards.setState({ areaRounding: null });
    expect(areaText(12.27, undefined, 'mm')).toBe('12.27 m²');
  });
});

describe('project units', () => {
  it('formats a length in the project unit', () => {
    expect(formatLength(2.4, 'mm')).toBe('2400');
    expect(formatLength(2.4, 'cm')).toBe('240');
    expect(formatLength(2.4, 'm')).toBe('2.4');
    expect(formatLength(12 * 0.3048, 'ft-in')).toBe("12'-0\"");
    expect(formatLength(147.5 * 0.0254, 'ft-in')).toBe("12'-3 1/2\"");
    expect(formatLength(147.5 * 0.0254, 'in')).toBe('147 1/2"');
    expect(formatLength(0.5 * 0.0254, 'ft-in')).toBe('1/2"');
    expect(formatLength(0, 'ft-in')).toBe('0"');
    expect(lengthText(2.4, 'mm')).toBe('2400 mm');
    expect(lengthText(0.3048, 'ft-in')).toBe("1'-0\"");
  });
  it('reads feet and inches however they are typed', () => {
    expect(parseImperial("12'-3 1/2\"")).toBeCloseTo(147.5 * 0.0254, 9);
    expect(parseImperial("3'6\"")).toBeCloseTo(42 * 0.0254, 9);
    expect(parseImperial("3' 6")).toBeCloseTo(42 * 0.0254, 9);
    expect(parseImperial("42\"")).toBeCloseTo(42 * 0.0254, 9);
    expect(parseImperial("3.5'")).toBeCloseTo(42 * 0.0254, 9);
    expect(parseImperial("6 1/2\"")).toBeCloseTo(6.5 * 0.0254, 9);
    expect(parseImperial("1/2\"")).toBeCloseTo(0.5 * 0.0254, 9);
    expect(parseImperial('2400')).toBeNull();
  });
  it('reads a typed length in the project unit unless it names its own', () => {
    expect(parseLength('2400', 'mm')).toBeCloseTo(2.4, 9);
    expect(parseLength('2.4m', 'mm')).toBeCloseTo(2.4, 9);
    expect(parseLength('3000+250', 'mm')).toBeCloseTo(3.25, 9);
    expect(parseLength('240', 'cm')).toBeCloseTo(2.4, 9);
    expect(parseLength('2,5', 'm')).toBeCloseTo(2.5, 9);
    expect(parseLength('12', 'ft-in')).toBeCloseTo(12 * 0.3048, 9);
    expect(parseLength('6', 'in')).toBeCloseTo(6 * 0.0254, 9);
    expect(parseLength('12in', 'mm')).toBeCloseTo(0.3048, 9);
    expect(parseLength("3'6\"", 'mm')).toBeCloseTo(42 * 0.0254, 9);
    useStandards.setState({ units: 'ft-in' });
    expect(parseLength('10')).toBeCloseTo(3.048, 9);
    expect(formatLength(3.048)).toBe("10'-0\"");
    useStandards.setState({ units: 'mm' });
  });
  it('keeps a metric length to a tenth of a millimetre, whole ones without decimals (report #94)', () => {
    // A 12.5 mm gypsum board typed, kept and shown as typed, in each metric unit.
    expect(parseLength('12.5', 'mm')).toBeCloseTo(0.0125, 12);
    expect(parseLength('12,5', 'mm')).toBeCloseTo(0.0125, 12);
    expect(parseLength('1.25', 'cm')).toBeCloseTo(0.0125, 12);
    expect(parseLength('1,25', 'cm')).toBeCloseTo(0.0125, 12);
    expect(parseLength('0.1', 'mm')).toBeCloseTo(0.0001, 12);
    expect(formatLength(0.0125, 'mm')).toBe('12.5');
    expect(formatLength(0.0125, 'cm')).toBe('1.25');
    expect(formatLength(0.0125, 'm')).toBe('0.0125');
    expect(formatLength(0.0001, 'mm')).toBe('0.1');
    expect(formatLength(0.3375, 'mm')).toBe('337.5');
    expect(lengthText(0.0125, 'mm')).toBe('12.5 mm');
    // Whole values stay whole (no trailing zeros), finer ones round to the tenth, no "-0".
    expect(formatLength(0.012, 'mm')).toBe('12');
    expect(formatLength(0.1 + 0.2, 'mm')).toBe('300');
    expect(formatLength(1.23456, 'mm')).toBe('1234.6');
    expect(formatLength(1.23456, 'cm')).toBe('123.46');
    expect(formatLength(-0.00001, 'mm')).toBe('0');
    expect(formatLength(-0.0125, 'mm')).toBe('-12.5');
    for (const u of ['mm', 'cm', 'm'] as const) expect(parseLength(formatLength(0.0125, u), u)).toBeCloseTo(0.0125, 12);
    // Imperial keeps its sixteenths.
    expect(formatLength(0.0125, 'in')).toBe('1/2"');
  });
});

describe('imperial scales, areas and volumes (in-app report #229, decision 1131)', () => {
  it('writes the architectural and engineering scales in an imperial project, 1:n in a metric one', () => {
    expect(scaleText(48, 'ft-in')).toBe(`1/4" = 1'-0"`);
    expect(scaleText(96, 'in')).toBe(`1/8" = 1'-0"`);
    expect(scaleText(8, 'ft-in')).toBe(`1 1/2" = 1'-0"`);
    expect(scaleText(240, 'ft-in')).toBe(`1" = 20'-0"`);
    expect(scaleText(50, 'ft-in')).toBe('1:50');
    expect(scaleText(48, 'mm')).toBe('1:48');
    expect(scaleText(100, 'm')).toBe('1:100');
  });
  it('reads a scale typed in either notation', () => {
    expect(parseScaleText(`1/4" = 1'-0"`)).toBe(48);
    expect(parseScaleText(`1/4"=1'`)).toBe(48);
    expect(parseScaleText('1/4"')).toBe(48);
    expect(parseScaleText(`1 1/2" = 1'-0"`)).toBe(8);
    expect(parseScaleText(`1" = 20'`)).toBe(240);
    expect(parseScaleText('1:48')).toBe(48);
    expect(parseScaleText('1/48')).toBe(48);
    expect(parseScaleText('1:12,5')).toBe(12.5);
    expect(parseScaleText('1:20000')).toBeNull();
    expect(parseScaleText('quarter')).toBeNull();
  });
  it('shows areas in ft² and volumes in ft³ or yd³, following the project or its own choice', () => {
    useStandards.setState({ units: 'ft-in', areaUnit: null, volumeUnit: null, areaRounding: null });
    expect((10 * 10.763910417).toFixed(2)).toBe('107.64');
    expect(areaText(10)).toBe('107.6 ft²');
    expect(plainAreaText(10)).toBe('107.6 ft²');
    expect(volumeText(1)).toBe('35.3 ft³');
    useStandards.setState({ volumeUnit: 'yd3', areaUnit: 'm2' });
    expect(volumeText(1)).toBe('1.31 yd³');
    expect(areaText(10)).toBe('10.00 m²');
    // A metric project shows what it showed before.
    useStandards.setState({ units: 'mm', areaUnit: null, volumeUnit: null });
    expect(areaText(12.27)).toBe('12.27 m²');
    expect(plainAreaText(12.27)).toBe('12.27 m²');
    expect(volumeText(1.5)).toBe('1.500 m³');
  });
});

describe('imperial fractions as typed (forum topic 547)', () => {
  const IN = 0.0254;
  it('reads feet and inches with fractions in their common forms', () => {
    expect(parseLength("5'-6 1/2\"", 'ft-in')).toBeCloseTo(66.5 * IN, 9);
    expect(parseLength("5' 6-1/2\"", 'ft-in')).toBeCloseTo(66.5 * IN, 9);
    expect(parseLength("5'-6-1/2\"", 'ft-in')).toBeCloseTo(66.5 * IN, 9);
    expect(parseLength("3'-4 1/2\"", 'ft-in')).toBeCloseTo(40.5 * IN, 9);
    expect(parseLength('6 1/2"', 'ft-in')).toBeCloseTo(6.5 * IN, 9);
    expect(parseLength('6-1/2"', 'ft-in')).toBeCloseTo(6.5 * IN, 9);
    expect(parseLength('1/2"', 'ft-in')).toBeCloseTo(0.5 * IN, 9);
    expect(parseLength('9/16"', 'ft-in')).toBeCloseTo(9 / 16 * IN, 9);
    expect(parseLength("5'6.5\"", 'ft-in')).toBeCloseTo(66.5 * IN, 9);
    expect(parseLength("5'-1/2\"", 'ft-in')).toBeCloseTo(60.5 * IN, 9);
    expect(parseLength('-6 1/2"', 'ft-in')).toBeCloseTo(-6.5 * IN, 9);
  });
  it('reads a fraction with no mark in the project unit: feet in feet and inches, inches in inches', () => {
    expect(parseLength('5 3/8', 'in')).toBeCloseTo(5.375 * IN, 9);
    expect(parseLength('5-3/8', 'in')).toBeCloseTo(5.375 * IN, 9);
    expect(parseLength('1/2', 'in')).toBeCloseTo(0.5 * IN, 9);
    expect(parseLength('1/2', 'ft-in')).toBeCloseTo(6 * IN, 9);
    expect(parseLength('5 3/8in', 'ft-in')).toBeCloseTo(5.375 * IN, 9);
    expect(parseLength('2 1/2ft', 'in')).toBeCloseTo(30 * IN, 9);
    expect(parseLength('10 1/2+1/2', 'in')).toBeCloseTo(11 * IN, 9);
    expect(parseLength('5.5', 'ft-in')).toBeCloseTo(66 * IN, 9);
  });
  it('refuses what is not a fraction, and keeps metric as it was', () => {
    for (const bad of ['1/0', '1/', '/2', '1//2', '1/2/3']) expect(parseLength(bad, 'in'), bad).toBeNull();
    expect(parseLength('24 00', 'mm')).toBeCloseTo(2.4, 9);
    expect(parseLength('3000 - 250', 'mm')).toBeCloseTo(2.75, 9);
    expect(parseLength('2400', 'mm')).toBeCloseTo(2.4, 9);
  });
});
