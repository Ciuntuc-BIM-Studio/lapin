/**
 * A linked element's GlobalId as the engine gives it (LinkedModels.IdOf, docs/plan-federation-chunks.md, S2b): the MD5 of
 * `seed + "/" + sourceId` read as a .NET Guid, written in IFC's 22 characters. The 3D view works it out for what a click on a
 * link's merged batch meets, so the element is selected by its key (`linkId#GlobalId`) without asking the engine.
 */

const IFC_ALPHABET = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$';

const S = [7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20,
  4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21];
const K = Array.from({ length: 64 }, (_, i) => Math.floor(Math.abs(Math.sin(i + 1)) * 2 ** 32) >>> 0);

/** MD5 of bytes (RFC 1321): 16 bytes. */
export function md5(input: Uint8Array): Uint8Array {
  const n = ((input.length + 8) >>> 6) + 1;
  const words = new Uint32Array(n * 16);
  for (let i = 0; i < input.length; i++) words[i >> 2] |= input[i] << ((i % 4) * 8);
  words[input.length >> 2] |= 0x80 << ((input.length % 4) * 8);
  const bits = input.length * 8;
  words[n * 16 - 2] = bits >>> 0;
  words[n * 16 - 1] = Math.floor(bits / 2 ** 32) >>> 0;
  let a0 = 0x67452301, b0 = 0xefcdab89, c0 = 0x98badcfe, d0 = 0x10325476;
  for (let blk = 0; blk < n * 16; blk += 16) {
    let a = a0, b = b0, c = c0, d = d0;
    for (let i = 0; i < 64; i++) {
      let f: number, g: number;
      if (i < 16) { f = (b & c) | (~b & d); g = i; }
      else if (i < 32) { f = (d & b) | (~d & c); g = (5 * i + 1) % 16; }
      else if (i < 48) { f = b ^ c ^ d; g = (3 * i + 5) % 16; }
      else { f = c ^ (b | ~d); g = (7 * i) % 16; }
      const t = (a + f + K[i] + words[blk + g]) >>> 0;
      a = d; d = c; c = b;
      b = (b + ((t << S[i]) | (t >>> (32 - S[i])))) >>> 0;
    }
    a0 = (a0 + a) >>> 0; b0 = (b0 + b) >>> 0; c0 = (c0 + c) >>> 0; d0 = (d0 + d) >>> 0;
  }
  const out = new Uint8Array(16);
  [a0, b0, c0, d0].forEach((w, k) => { for (let j = 0; j < 4; j++) out[k * 4 + j] = (w >>> (j * 8)) & 0xff; });
  return out;
}

/** A Guid's bytes (as `new Guid(bytes)` reads them) in the big-endian order IFC's GlobalId writes. */
function bigEndian(b: Uint8Array): Uint8Array {
  return Uint8Array.from([b[3], b[2], b[1], b[0], b[5], b[4], b[7], b[6], ...b.slice(8)]);
}

/** 128 bits in IFC's 22 characters: 2 bits, then 21 groups of 6. */
export function globalIdOf(bytes: Uint8Array): string {
  let o = IFC_ALPHABET[bytes[0] >> 6];
  let bit = 2;
  for (let k = 1; k < 22; k++) {
    let v = 0;
    for (let j = 0; j < 6; j++, bit++) v = (v << 1) | ((bytes[bit >> 3] >> (7 - (bit & 7))) & 1);
    o += IFC_ALPHABET[v];
  }
  return o;
}

const utf8 = new TextEncoder();

/** The GlobalId a link with `seed` gives the source's element `sourceId` (the engine's LinkedModels.IdOf). */
export const linkedGlobalId = (seed: string, sourceId: string): string => globalIdOf(bigEndian(md5(utf8.encode(`${seed}/${sourceId}`))));

/** A linked element's key, as the project names it: `linkId#GlobalId`. */
export const linkedKey = (linkId: string, globalId: string): string => `${linkId}#${globalId}`;
