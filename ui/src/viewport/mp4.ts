/**
 * A small MP4 writer (docs/plan-render.md, S7), after ISO/IEC 14496-12 (the file format) and 14496-15 (AVC in it), with no
 * dependency: one video track of H.264 samples as the browser's VideoEncoder makes them (length-prefixed NAL units, the
 * decoder configuration record it gives with the first one), the index (`moov`) before the data so a player starts at
 * once. The samples are in display order (no B-frames: the encoder is asked for none). The whole file is built in memory.
 */

const te = new TextEncoder();

const u32 = (v: number): Uint8Array => { const b = new Uint8Array(4); new DataView(b.buffer).setUint32(0, v >>> 0); return b; };
const u16 = (v: number): Uint8Array => { const b = new Uint8Array(2); new DataView(b.buffer).setUint16(0, v); return b; };
const zeros = (n: number): Uint8Array => new Uint8Array(n);

function concat(parts: Uint8Array[]): Uint8Array {
  let n = 0;
  for (const p of parts) n += p.length;
  const out = new Uint8Array(n);
  let at = 0;
  for (const p of parts) { out.set(p, at); at += p.length; }
  return out;
}

/** A box: size, four-character type, its content. */
export function box(type: string, ...content: Uint8Array[]): Uint8Array {
  const body = concat(content);
  return concat([u32(8 + body.length), te.encode(type), body]);
}

/** A full box: a box whose content begins with a version and 24 bits of flags. */
const full = (type: string, version: number, flags: number, ...content: Uint8Array[]): Uint8Array => box(type, new Uint8Array([version, (flags >> 16) & 255, (flags >> 8) & 255, flags & 255]), ...content);

export interface Mp4Options {
  width: number;
  height: number;
  /** Frames a second (the track's clock is 90 kHz; a sample lasts 90000 / fps). */
  fps: number;
  /** The AVCDecoderConfigurationRecord (the encoder's decoderConfig.description). */
  avcC: Uint8Array;
  /** Seconds since 1904-01-01 for the header's dates (default: now). */
  created?: number;
}

export interface Mp4Sample { data: Uint8Array; key: boolean }

const TIMESCALE = 90_000;
/** Seconds between 1904-01-01 and 1970-01-01. */
const EPOCH_1904 = 2_082_844_800;

const MATRIX = concat([0x00010000, 0, 0, 0, 0x00010000, 0, 0, 0, 0x40000000].map(u32));

/** The `moov` box for the samples (sizes, key frames) with the data starting at `dataOffset` in the file. */
function movie(o: Mp4Options, samples: readonly Mp4Sample[], dataOffset: number): Uint8Array {
  const created = o.created ?? Math.floor(Date.now() / 1000) + EPOCH_1904;
  const frame = Math.round(TIMESCALE / o.fps);
  const duration = frame * samples.length;
  const movieDuration = Math.round((duration * 1000) / TIMESCALE);
  const mvhd = full('mvhd', 0, 0, u32(created), u32(created), u32(1000), u32(movieDuration), u32(0x00010000), u16(0x0100), zeros(10), MATRIX, zeros(24), u32(2));
  const tkhd = full('tkhd', 0, 3, u32(created), u32(created), u32(1), u32(0), u32(movieDuration), zeros(8), u16(0), u16(0), u16(0), u16(0), MATRIX, u32(o.width << 16), u32(o.height << 16));
  const mdhd = full('mdhd', 0, 0, u32(created), u32(created), u32(TIMESCALE), u32(duration), u16(0x55c4), u16(0));
  const hdlr = full('hdlr', 0, 0, u32(0), te.encode('vide'), zeros(12), te.encode('Lapin video\0'));
  const vmhd = full('vmhd', 0, 1, zeros(8));
  const dinf = box('dinf', full('dref', 0, 0, u32(1), full('url ', 0, 1)));
  const avc1 = box('avc1', zeros(6), u16(1), zeros(16), u16(o.width), u16(o.height), u32(0x00480000), u32(0x00480000), u32(0), u16(1), zeros(32), u16(0x18), u16(0xffff), box('avcC', o.avcC));
  const stsd = full('stsd', 0, 0, u32(1), avc1);
  const stts = full('stts', 0, 0, u32(1), u32(samples.length), u32(frame));
  const keys = samples.map((s, i) => (s.key ? i + 1 : 0)).filter(Boolean);
  const stss = full('stss', 0, 0, u32(keys.length), ...keys.map(u32));
  const stsc = full('stsc', 0, 0, u32(1), u32(1), u32(samples.length), u32(1));
  const stsz = full('stsz', 0, 0, u32(0), u32(samples.length), ...samples.map((s) => u32(s.data.length)));
  const stco = full('stco', 0, 0, u32(1), u32(dataOffset));
  const stbl = box('stbl', stsd, stts, stss, stsc, stsz, stco);
  const minf = box('minf', vmhd, dinf, stbl);
  const mdia = box('mdia', mdhd, hdlr, minf);
  return box('moov', mvhd, box('trak', tkhd, mdia));
}

/** The file: `ftyp`, `moov`, then `mdat` with the samples in order. */
export function writeMp4(o: Mp4Options, samples: readonly Mp4Sample[]): Uint8Array {
  if (samples.length === 0) throw new Error('A video needs at least one frame.');
  let total = 0;
  for (const s of samples) total += s.data.length;
  if (total > 0xfffffff0 - 4096) throw new Error('This video is too large for one MP4 file: lower the size or the number of frames.');
  const ftyp = box('ftyp', te.encode('isom'), u32(512), te.encode('isom'), te.encode('iso2'), te.encode('avc1'), te.encode('mp41'));
  // The index holds where the data starts, which depends on the index's own size: built once to measure it, then for real.
  const size = movie(o, samples, 0).length;
  const dataOffset = ftyp.length + size + 8;
  const moov = movie(o, samples, dataOffset);
  const mdat = concat([u32(8 + total), te.encode('mdat'), ...samples.map((s) => s.data)]);
  return concat([ftyp, moov, mdat]);
}

/** Collects what an encoder gives and writes the file at the end. */
export class Mp4Writer {
  private samples: Mp4Sample[] = [];
  private config: Mp4Options | null = null;
  constructor(private readonly width: number, private readonly height: number, private readonly fps: number) {}

  /** The decoder configuration record (from the encoder's output metadata, with the first chunk). */
  setConfig(avcC: Uint8Array): void { this.config = { width: this.width, height: this.height, fps: this.fps, avcC: avcC.slice() }; }

  get ready(): boolean { return this.config !== null; }
  get count(): number { return this.samples.length; }

  add(data: Uint8Array, key: boolean): void { this.samples.push({ data: data.slice(), key }); }

  finish(): Uint8Array {
    if (!this.config) throw new Error('The encoder gave no decoder configuration.');
    return writeMp4(this.config, this.samples);
  }
}
