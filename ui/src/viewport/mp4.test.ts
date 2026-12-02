import { describe, expect, it } from 'vitest';
import { box, Mp4Writer, writeMp4 } from './mp4';

interface Parsed { type: string; start: number; size: number; children: Parsed[] }
const CONTAINERS = new Set(['moov', 'trak', 'mdia', 'minf', 'stbl', 'dinf']);

function parse(b: Uint8Array, from = 0, to = b.length): Parsed[] {
  const dv = new DataView(b.buffer, b.byteOffset, b.byteLength);
  const out: Parsed[] = [];
  for (let at = from; at < to;) {
    const size = dv.getUint32(at), type = String.fromCharCode(...b.subarray(at + 4, at + 8));
    expect(size).toBeGreaterThanOrEqual(8);
    out.push({ type, start: at, size, children: CONTAINERS.has(type) ? parse(b, at + 8, at + size) : [] });
    at += size;
  }
  return out;
}
const find = (list: Parsed[], ...path: string[]): Parsed => {
  let cur = list;
  let hit: Parsed | undefined;
  for (const p of path) { hit = cur.find((x) => x.type === p); if (!hit) throw new Error(`no ${p}`); cur = hit.children; }
  return hit!;
};

describe('the MP4 writer', () => {
  const avcC = new Uint8Array([1, 0x64, 0, 0x28, 0xff, 0xe1, 0, 2, 0x67, 0x64, 1, 0, 1, 0x68]);
  const frames = [0, 1, 2, 3, 4].map((i) => ({ data: new Uint8Array(10 + i).fill(i + 1), key: i % 3 === 0 }));
  const file = writeMp4({ width: 640, height: 360, fps: 30, avcC, created: 3_000_000_000 }, frames);
  const top = parse(file);

  it('writes the boxes in order, each as long as it says, covering the whole file', () => {
    expect(top.map((b) => b.type)).toEqual(['ftyp', 'moov', 'mdat']);
    expect(top.reduce((n, b) => n + b.size, 0)).toBe(file.length);
    expect(String.fromCharCode(...file.subarray(8, 12))).toBe('isom');
  });

  it('describes one video track of the frames', () => {
    const stbl = find(top, 'moov', 'trak', 'mdia', 'minf', 'stbl');
    expect(stbl.children.map((b) => b.type)).toEqual(['stsd', 'stts', 'stss', 'stsc', 'stsz', 'stco']);
    const dv = new DataView(file.buffer);
    const at = (b: Parsed, off: number) => dv.getUint32(b.start + 12 + off);
    const get = (t: string) => stbl.children.find((b) => b.type === t)!;
    expect(at(get('stts'), 4)).toBe(5); // five samples ...
    expect(at(get('stts'), 8)).toBe(3000); // ... of 1/30 s in a 90 kHz clock
    expect(at(get('stss'), 0)).toBe(2); expect(at(get('stss'), 4)).toBe(1); expect(at(get('stss'), 8)).toBe(4); // key frames: 1 and 4 (1-based)
    expect(at(get('stsz'), 4)).toBe(5);
    expect([0, 1, 2, 3, 4].map((i) => at(get('stsz'), 8 + 4 * i))).toEqual([10, 11, 12, 13, 14]);
    const mdhd = find(top, 'moov', 'trak', 'mdia', 'mdhd');
    expect(dv.getUint32(mdhd.start + 20)).toBe(90_000);
    expect(dv.getUint32(mdhd.start + 24)).toBe(15_000);
    // The sample description is avc1 at the size, with the decoder record in its avcC.
    const avc1 = find(top, 'moov', 'trak', 'mdia', 'minf', 'stbl', 'stsd');
    const text = String.fromCharCode(...file.subarray(avc1.start, avc1.start + avc1.size));
    expect(text).toContain('avc1'); expect(text).toContain('avcC');
    expect(dv.getUint16(avc1.start + 16 + 8 + 6 + 2 + 16)).toBe(640);
  });

  it('puts the chunk offset on the first sample of the mdat', () => {
    const stco = find(top, 'moov', 'trak', 'mdia', 'minf', 'stbl', 'stco');
    const offset = new DataView(file.buffer).getUint32(stco.start + 16);
    const mdat = top[2];
    expect(offset).toBe(mdat.start + 8);
    expect(Array.from(file.subarray(offset, offset + 10))).toEqual(Array(10).fill(1));
    expect(Array.from(file.subarray(offset + 10, offset + 21))).toEqual(Array(11).fill(2));
    expect(mdat.size).toBe(8 + 10 + 11 + 12 + 13 + 14);
  });

  it('collects what an encoder gives, and refuses an empty video or one with no configuration', () => {
    const w = new Mp4Writer(64, 48, 25);
    expect(() => w.finish()).toThrow();
    w.setConfig(avcC);
    expect(() => w.finish()).toThrow();
    w.add(new Uint8Array([0, 0, 0, 1, 0x65]), true);
    w.add(new Uint8Array([0, 0, 0, 1, 0x41]), false);
    expect(parse(w.finish()).map((b) => b.type)).toEqual(['ftyp', 'moov', 'mdat']);
    expect(box('free', new Uint8Array(3)).length).toBe(11);
  });
});
