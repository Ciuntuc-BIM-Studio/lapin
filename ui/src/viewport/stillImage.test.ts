import { inflateSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import { crc32, encodePng, jpegComment, metaEntries, readJpegComment, readPngText, withJpegComment, type StillMeta } from './stillImage';

const meta: StillMeta = { project: 'Casa Ionescu', view: 'Fațadă sud', date: '2026-12-02T10:00:00Z', sun: '21 June, 14:00 · azimuth 231° · altitude 52°', width: 3, height: 2, samples: 256 };

/** The raw scanlines of a PNG: every IDAT joined and inflated. */
function scanlines(png: Uint8Array): Buffer {
  const dv = new DataView(png.buffer, png.byteOffset, png.byteLength);
  const parts: Buffer[] = [];
  for (let o = 8; o < png.length;) {
    const len = dv.getUint32(o), type = String.fromCharCode(...png.subarray(o + 4, o + 8));
    if (type === 'IDAT') parts.push(Buffer.from(png.subarray(o + 8, o + 8 + len)));
    o += 12 + len;
  }
  return inflateSync(Buffer.concat(parts));
}

describe('PNG', () => {
  it('writes 8-bit RGB the decoder gets back, with a good CRC on every chunk', async () => {
    const data = new Uint8Array([255, 0, 0, 0, 255, 0, 0, 0, 255, 1, 2, 3, 4, 5, 6, 7, 8, 9]);
    const png = await encodePng({ width: 3, height: 2, data, bits: 8 }, meta);
    expect(Array.from(png.subarray(0, 8))).toEqual([137, 80, 78, 71, 13, 10, 26, 10]);
    const dv = new DataView(png.buffer, png.byteOffset, png.byteLength);
    for (let o = 8; o < png.length;) {
      const len = dv.getUint32(o);
      expect(dv.getUint32(o + 8 + len)).toBe(crc32([png.subarray(o + 4, o + 8 + len)]));
      o += 12 + len;
    }
    expect(dv.getUint32(16)).toBe(3);
    expect(dv.getUint32(20)).toBe(2);
    expect(png[24]).toBe(8);
    expect(Array.from(scanlines(png))).toEqual([0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9]);
  });

  it('writes 16-bit values big-endian', async () => {
    const data = new Uint16Array([65535, 0, 258, 1, 2, 3, 4, 5, 6, 7, 8, 9]);
    const png = await encodePng({ width: 2, height: 2, data, bits: 16 });
    expect(png[24]).toBe(16);
    const s = scanlines(png);
    expect(Array.from(s.subarray(0, 13))).toEqual([0, 255, 255, 0, 0, 1, 2, 0, 1, 0, 2, 0, 3]);
    expect(s.length).toBe(2 * (1 + 12));
  });

  it('carries the project, view, date and sun, in UTF-8', async () => {
    const png = await encodePng({ width: 1, height: 1, data: new Uint8Array(3), bits: 8 }, meta);
    const text = new Map(readPngText(png));
    expect(text.get('Lapin:Project')).toBe('Casa Ionescu');
    expect(text.get('Lapin:View')).toBe('Fațadă sud');
    expect(text.get('Lapin:Date')).toBe('2026-12-02T10:00:00Z');
    expect(text.get('Lapin:Sun')).toBe(meta.sun);
    expect(text.get('Software')).toBe('Lapin');
    expect(metaEntries(meta).every(([k]) => k.length >= 1 && k.length <= 79)).toBe(true);
  });

  it('feeds many rows through the compressor in batches', async () => {
    const w = 64, h = 700;
    const data = new Uint8Array(w * h * 3).map((_, i) => (i * 7) & 255);
    const s = scanlines(await encodePng({ width: w, height: h, data, bits: 8 }));
    expect(s.length).toBe(h * (1 + w * 3));
    const row5 = 5 * (1 + w * 3);
    expect(Array.from(s.subarray(row5 + 1 + 15, row5 + 1 + 18))).toEqual(Array.from(data.subarray(5 * w * 3 + 15, 5 * w * 3 + 18)));
  });
});

describe('JPEG comment', () => {
  const jpeg = new Uint8Array([0xff, 0xd8, 0xff, 0xe0, 0, 4, 0x4a, 0x46, 0xff, 0xdb, 0, 2, 0xff, 0xd9]);
  it('is put after the JFIF header, and the rest is untouched', () => {
    const out = withJpegComment(jpeg, jpegComment(meta));
    expect(Array.from(out.subarray(0, 8))).toEqual([0xff, 0xd8, 0xff, 0xe0, 0, 4, 0x4a, 0x46]);
    expect(out[8]).toBe(0xff);
    expect(out[9]).toBe(0xfe);
    expect(Array.from(out.subarray(out.length - 6))).toEqual([0xff, 0xdb, 0, 2, 0xff, 0xd9]);
    const text = readJpegComment(out)!;
    expect(text).toContain('Project: Casa Ionescu');
    expect(text).toContain('Sun: 21 June');
  });
  it('leaves a file that is no JPEG as it is', () => {
    const x = new Uint8Array([1, 2, 3, 4, 5]);
    expect(withJpegComment(x, 'a')).toBe(x);
  });
});
