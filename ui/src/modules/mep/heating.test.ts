import { describe, expect, it } from 'vitest';
import { emitterText, pipeText, roomHeatText } from './heating';

describe('heating in Properties (decisions 3415–3419)', () => {
  it('says a heating pipe in one line', () => {
    const r = { heat: 1924.88, emitters: 2, flow: 0.031156, size: 0.02, velocity: 0.0992, gradient: 9.58, rate: 200, limit: 0.7, length: 10, friction: 0.15, fittings: 0.01, suggested: 0.012, velocityOk: true, frictionOk: true, ok: true };
    expect(pipeText(r)).toBe('1925 W · 0.031 L/s · 20 mm · 0.1 m/s ≤ 0.7 · R 9.6 Pa/m ≤ 200 · 0.16 kPa');
    expect(pipeText({ ...r, velocity: 0.9, velocityOk: false, rate: 0 })).toBe('1925 W · 0.031 L/s · 20 mm · 0.9 m/s > 0.7 · R 9.6 Pa/m · 0.16 kPa');
  });

  it('says a room\'s heat loss and an emitter\'s valve in one line', () => {
    expect(roomHeatText({ temperature: 20, transmission: 812.4, ventilation: 290.1, load: 1102.5, output: 962.44 })).toBe('θi 20 °C · 812 + 290 = 1103 W · emitters 962 W');
    expect(emitterText({ rated: 1200, output: 962.44, heat: 962.44, flow: 0.015578, loss: 0.2, needed: 10.2, valve: 10.05, kv: 0.177 })).toBe('962 W · 0.016 L/s · 10.2 kPa · valve 10.1 kPa · Kv 0.18');
  });
});
