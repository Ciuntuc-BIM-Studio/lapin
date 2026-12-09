import { describe, expect, it } from 'vitest';
import { decodeFrame, encodeFrame } from './frame';

describe('engine frames', () => {
  it('reads the header and turns buffer references into typed arrays', () => {
    const positions = new Float32Array([0, 1, 2, 3.5]);
    const indices = new Int32Array([0, 1, 2]);
    const frame = encodeFrame({ id: 4, result: { name: 'wall', positions: { $buf: 0, n: 4, t: 'f32' }, indices: { $buf: 16, n: 3, t: 'i32' }, list: [1, 2] } }, [positions, indices]);
    const msg = decodeFrame<{ id: number; result: { name: string; positions: Float32Array; indices: Int32Array; list: number[] } }>(frame);
    expect(msg.id).toBe(4);
    expect(msg.result.name).toBe('wall');
    expect(msg.result.positions).toBeInstanceOf(Float32Array);
    expect([...msg.result.positions]).toEqual([0, 1, 2, 3.5]);
    expect([...msg.result.indices]).toEqual([0, 1, 2]);
    expect(msg.result.list).toEqual([1, 2]);
  });

  it('copies small arrays out of the frame, so they do not keep it alive; big ones stay views on it', () => {
    const matrix = new Float32Array(12).fill(1);
    const big = new Float32Array(300);
    const frame = encodeFrame({ m: { $buf: 0, n: 12, t: 'f32' }, big: { $buf: 48, n: 300, t: 'f32' }, none: { $buf: 1248, n: 0, t: 'i32' } }, [matrix, big]);
    const msg = decodeFrame<{ m: Float32Array; big: Float32Array; none: Int32Array }>(frame);
    expect(msg.m.buffer).not.toBe(frame);
    expect([...msg.m]).toEqual([...matrix]);
    expect(msg.none.buffer).not.toBe(frame);
    expect(msg.big.buffer).toBe(frame);
  });

  it('reads a file\'s bytes as a view on the frame, the floats after them still aligned (report #156)', () => {
    const file = new TextEncoder().encode('ISO-10303-21;\n'); // 14 bytes: the next buffer starts at 16
    const floats = new Float32Array([1.5, 2.5]);
    const padded = new Uint8Array(16); padded.set(file);
    const frame = encodeFrame({ result: { data: { $buf: 0, n: file.length, t: 'u8' }, p: { $buf: 16, n: 2, t: 'f32' } } }, [padded, floats]);
    const msg = decodeFrame<{ result: { data: Uint8Array; p: Float32Array } }>(frame);
    expect(msg.result.data).toBeInstanceOf(Uint8Array);
    expect(new TextDecoder().decode(msg.result.data)).toBe('ISO-10303-21;\n');
    expect(msg.result.data.buffer).toBe(frame);
    expect([...msg.result.p]).toEqual([1.5, 2.5]);
  });

  it('finds references deep in lists and objects, and as the whole header, as the reviver it replaced did (in-app report #265)', () => {
    const a = new Float32Array(100).fill(2), b = new Int32Array([7, 8]);
    const frame = encodeFrame({ render: [{ parts: [{ p: { $buf: 0, n: 100, t: 'f32' }, i: { $buf: 400, n: 2, t: 'i32' } }], plan: [[1, 2], [3, { k: 'cut' }]] }, null, 5, 'x'], ok: true }, [a, b]);
    const msg = decodeFrame<{ render: [{ parts: [{ p: Float32Array; i: Int32Array }]; plan: unknown }, null, number, string]; ok: boolean }>(frame);
    expect(msg.render[0].parts[0].p).toBeInstanceOf(Float32Array);
    expect(msg.render[0].parts[0].p.length).toBe(100);
    expect([...msg.render[0].parts[0].i]).toEqual([7, 8]);
    expect(msg.render[0].plan).toEqual([[1, 2], [3, { k: 'cut' }]]);
    expect(msg.render.slice(1)).toEqual([null, 5, 'x']);
    expect(msg.ok).toBe(true);
    const whole = decodeFrame<Int32Array>(encodeFrame({ $buf: 0, n: 2, t: 'i32' }, [b]));
    expect([...whole]).toEqual([7, 8]);
    expect(decodeFrame<number>(encodeFrame(3, []))).toBe(3);
  });

  it('refuses what is not a frame', () => {
    expect(() => decodeFrame(new TextEncoder().encode('{"id":1}').buffer)).toThrow(/Not a Lapin frame/);
  });
});
