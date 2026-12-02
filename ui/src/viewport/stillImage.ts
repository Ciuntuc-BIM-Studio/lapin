/**
 * The files a still image is written as (docs/plan-render.md, S5): a PNG of 8 or 16 bits per channel, or a JPEG, each
 * carrying what the picture is (the project, the view, the date, the sun). Written here after the public specifications
 * (PNG: ISO/IEC 15948, JPEG: ITU T.81), with no dependency: the compression is the platform's own (CompressionStream), so
 * a picture larger than a canvas can hold (a 16-bit or 16384 px one) is still written, rows fed in as they come.
 */

export type StillFormat = 'png8' | 'png16' | 'jpeg';

export const STILL_FORMATS: readonly StillFormat[] = ['png8', 'png16', 'jpeg'];

export const extensionOf = (f: StillFormat): string => (f === 'jpeg' ? 'jpg' : 'png');
export const mimeOf = (f: StillFormat): string => (f === 'jpeg' ? 'image/jpeg' : 'image/png');

/** What a picture says about itself. */
export interface StillMeta {
  project: string;
  view: string;
  /** When it was rendered (ISO 8601). */
  date: string;
  /** The sun of the view: "21 June, 14:00 · azimuth 231° · altitude 52°", or "no sun" (night). */
  sun: string;
  width: number;
  height: number;
  samples: number;
}

/** The text entries, in order: keyword (Latin-1, 1–79 characters) and value. */
export function metaEntries(m: StillMeta): [string, string][] {
  return [
    ['Software', 'Lapin'],
    ['Title', m.view],
    ['Lapin:Project', m.project],
    ['Lapin:View', m.view],
    ['Lapin:Date', m.date],
    ['Lapin:Sun', m.sun],
    ['Lapin:Size', `${m.width} x ${m.height}`],
    ['Lapin:Samples', String(m.samples)],
  ];
}

const te = new TextEncoder();

const CRC_TABLE = (() => {
  const t = new Uint32Array(256);
  for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; }
  return t;
})();

export function crc32(parts: Uint8Array[]): number {
  let c = 0xffffffff;
  for (const p of parts) for (let i = 0; i < p.length; i++) c = CRC_TABLE[(c ^ p[i]) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function chunk(type: string, data: Uint8Array): Uint8Array {
  const out = new Uint8Array(12 + data.length);
  const dv = new DataView(out.buffer);
  dv.setUint32(0, data.length);
  const t = te.encode(type);
  out.set(t, 4);
  out.set(data, 8);
  dv.setUint32(8 + data.length, crc32([t, data]));
  return out;
}

/** An international text chunk (UTF-8, uncompressed): keyword NUL flags(2) language NUL translated-keyword NUL text. */
export function iTXt(key: string, value: string): Uint8Array {
  const k = te.encode(key.replace(/[^\x20-\x7e]/g, '?').slice(0, 79) || 'Comment');
  const v = te.encode(value);
  const data = new Uint8Array(k.length + 5 + v.length);
  data.set(k, 0);
  // k, NUL, compression flag 0, method 0, language "" NUL, translated keyword "" NUL, text
  data.set(v, k.length + 5);
  return chunk('iTXt', data);
}

/** The pixels as the encoder takes them: top row first, tightly packed, 3 channels (RGB). */
export interface Raster {
  width: number;
  height: number;
  /** 8-bit: bytes; 16-bit: 16-bit values (written big-endian, as PNG wants). */
  data: Uint8Array | Uint16Array;
  bits: 8 | 16;
}

async function deflate(rows: (i: number) => Uint8Array, count: number, batch: number): Promise<Uint8Array[]> {
  const cs = new CompressionStream('deflate');
  const writer = cs.writable.getWriter();
  const reader = cs.readable.getReader();
  const out: Uint8Array[] = [];
  const drain = (async () => { for (;;) { const { done, value } = await reader.read(); if (done) return; out.push(value); } })();
  for (let y = 0; y < count; y += batch) {
    const n = Math.min(batch, count - y);
    const first = rows(y);
    if (n === 1) await writer.write(first.slice());
    else {
      const buf = new Uint8Array(first.length * n);
      buf.set(first, 0);
      for (let i = 1; i < n; i++) buf.set(rows(y + i), i * first.length);
      await writer.write(buf);
    }
  }
  await writer.close();
  await drain;
  return out;
}

/** A PNG: the raster, its text entries as iTXt. */
export async function encodePng(r: Raster, meta?: StillMeta): Promise<Uint8Array> {
  const { width, height, bits } = r;
  const ihdr = new Uint8Array(13);
  const dv = new DataView(ihdr.buffer);
  dv.setUint32(0, width); dv.setUint32(4, height);
  ihdr[8] = bits; ihdr[9] = 2; // RGB
  const bpp = bits / 8 * 3;
  const rowBytes = width * bpp;
  const row = new Uint8Array(1 + rowBytes);
  const rowOf = (y: number): Uint8Array => {
    row[0] = 0;
    if (bits === 8) row.set((r.data as Uint8Array).subarray(y * width * 3, (y + 1) * width * 3), 1);
    else {
      const src = r.data as Uint16Array, o = y * width * 3;
      for (let i = 0; i < width * 3; i++) { const v = src[o + i]; row[1 + 2 * i] = v >> 8; row[2 + 2 * i] = v & 255; }
    }
    return row;
  };
  // A batch of rows is copied into one buffer by deflate(); `row` is reused between calls, so it is copied there (n > 1) or written at once (n = 1).
  const batch = Math.max(1, Math.floor((1 << 20) / (rowBytes + 1)));
  const z = await deflate(rowOf, height, batch);
  const parts: Uint8Array[] = [new Uint8Array([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr)];
  if (meta) for (const [k, v] of metaEntries(meta)) parts.push(iTXt(k, v));
  for (const piece of z) for (let o = 0; o < piece.length; o += 1 << 20) parts.push(chunk('IDAT', piece.subarray(o, Math.min(piece.length, o + (1 << 20)))));
  parts.push(chunk('IEND', new Uint8Array(0)));
  let total = 0;
  for (const p of parts) total += p.length;
  const out = new Uint8Array(total);
  let at = 0;
  for (const p of parts) { out.set(p, at); at += p.length; }
  return out;
}

/** The text entries of a PNG (iTXt and tEXt), as written by encodePng. */
export function readPngText(png: Uint8Array): [string, string][] {
  const dv = new DataView(png.buffer, png.byteOffset, png.byteLength);
  const td = new TextDecoder();
  const out: [string, string][] = [];
  for (let o = 8; o + 12 <= png.length;) {
    const len = dv.getUint32(o), type = td.decode(png.subarray(o + 4, o + 8)), data = png.subarray(o + 8, o + 8 + len);
    if (type === 'iTXt' || type === 'tEXt') {
      const nul = data.indexOf(0);
      const key = td.decode(data.subarray(0, nul));
      out.push([key, td.decode(type === 'iTXt' ? data.subarray(nul + 5) : data.subarray(nul + 1))]);
    }
    if (type === 'IEND') break;
    o += 12 + len;
  }
  return out;
}

/** The text a JPEG's comment carries: "Lapin" and one "Key: value" per line. */
export function jpegComment(m: StillMeta): string {
  return ['Lapin', ...metaEntries(m).filter(([k]) => k.startsWith('Lapin:')).map(([k, v]) => `${k.slice(6)}: ${v}`)].join('\n');
}

/** A JPEG with a comment segment (COM, FF FE) after its SOI and any JFIF/Exif header; one that is no JPEG comes back as it is. */
export function withJpegComment(jpeg: Uint8Array, text: string): Uint8Array {
  if (jpeg.length < 4 || jpeg[0] !== 0xff || jpeg[1] !== 0xd8) return jpeg;
  let at = 2;
  // Keep the application headers (APP0 JFIF, APP1 Exif) first, as the specifications want.
  while (at + 4 <= jpeg.length && jpeg[at] === 0xff && (jpeg[at + 1] === 0xe0 || jpeg[at + 1] === 0xe1)) at += 2 + ((jpeg[at + 2] << 8) | jpeg[at + 3]);
  const body = te.encode(text).subarray(0, 65533);
  const seg = new Uint8Array(4 + body.length);
  seg[0] = 0xff; seg[1] = 0xfe; seg[2] = (body.length + 2) >> 8; seg[3] = (body.length + 2) & 255;
  seg.set(body, 4);
  const out = new Uint8Array(jpeg.length + seg.length);
  out.set(jpeg.subarray(0, at), 0);
  out.set(seg, at);
  out.set(jpeg.subarray(at), at + seg.length);
  return out;
}

/** The comment of a JPEG, or null. */
export function readJpegComment(jpeg: Uint8Array): string | null {
  for (let o = 2; o + 4 <= jpeg.length && jpeg[o] === 0xff;) {
    const len = (jpeg[o + 2] << 8) | jpeg[o + 3];
    if (jpeg[o + 1] === 0xfe) return new TextDecoder().decode(jpeg.subarray(o + 4, o + 2 + len));
    if (jpeg[o + 1] === 0xda) break;
    o += 2 + len;
  }
  return null;
}
