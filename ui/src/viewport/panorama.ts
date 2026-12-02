/**
 * 360° panoramas (docs/plan-render.md, S7): six square pictures of 90° (the faces of a cube round the eye) joined into one
 * equirectangular picture (longitude across, latitude down, the middle of the picture on the heading the faces were aimed
 * at), and the GPano metadata (Google's photo-sphere XMP) that makes viewers show it as a sphere. The mapping is pure and
 * tested; the pictures of the faces are the 3D view's (Viewport3D: the path tracer through the S5 pieces, or the live view).
 * World axes as the model has them: x east, y north, z up; the heading (yaw) is the azimuth of the middle, 0 along +x.
 */

import { iTXt } from './stillImage';

export type V3 = [number, number, number];

/** A face of the cube: where it looks and which way is up and to the right in its picture (right = forward × up). */
export interface FaceBasis { name: 'front' | 'right' | 'back' | 'left' | 'top' | 'bottom'; forward: V3; up: V3; right: V3 }

const cross = (a: V3, b: V3): V3 => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const dot = (a: V3, b: V3): number => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

/** The six faces for a heading: the front on it, then the right, back and left (clockwise seen from above), the top and the bottom (their up is the front's). */
export function faceBases(yaw = 0): FaceBasis[] {
  const flat = (a: number): V3 => [Math.cos(yaw + a), Math.sin(yaw + a), 0];
  const z: V3 = [0, 0, 1];
  const mk = (name: FaceBasis['name'], forward: V3, up: V3): FaceBasis => ({ name, forward, up, right: cross(forward, up) });
  const front = flat(0);
  return [
    mk('front', front, z),
    mk('right', flat(-Math.PI / 2), z),
    mk('back', flat(Math.PI), z),
    mk('left', flat(Math.PI / 2), z),
    mk('top', z, front),
    mk('bottom', [0, 0, -1], front),
  ];
}

/** The direction a pixel of the equirectangular picture looks at; u, v in 0–1 (left to right, top to bottom). */
export function directionOf(u: number, v: number, yaw = 0): V3 {
  const lon = (u - 0.5) * 2 * Math.PI, lat = (0.5 - v) * Math.PI;
  const az = yaw - lon, c = Math.cos(lat);
  return [c * Math.cos(az), c * Math.sin(az), Math.sin(lat)];
}

/** The face a direction falls on and where, in that face's pixels (the centre of the first pixel is 0, so a pixel's value is read at an integer). */
export function facePixel(d: V3, size: number, bases: readonly FaceBasis[]): { face: number; x: number; y: number } {
  let face = 0, best = -Infinity;
  for (let i = 0; i < bases.length; i++) { const k = dot(d, bases[i].forward); if (k > best) { best = k; face = i; } }
  const b = bases[face];
  const x = dot(d, b.right) / best, y = dot(d, b.up) / best;
  return { face, x: ((x + 1) / 2) * size - 0.5, y: ((1 - y) / 2) * size - 0.5 };
}

/** One face's picture: square, top row first, 3 (RGB) or 4 (RGBA) bytes a pixel. */
export interface FacePicture { size: number; channels: 3 | 4; data: Uint8Array }

/** Face size for an equirectangular picture of this width: the same pixels to the degree on the middle of a face. */
export const faceSizeFor = (width: number): number => Math.max(16, Math.round(width / 4));

/**
 * The equirectangular picture (RGB, top row first) from the six faces in `faceBases` order. Each pixel is read from its
 * face with a bilinear filter. `pause` is awaited every few rows, so a large picture does not freeze the page.
 */
export async function assemble(faces: readonly FacePicture[], width: number, height: number, yaw = 0, pause?: () => Promise<void>): Promise<Uint8Array> {
  const bases = faceBases(yaw);
  const out = new Uint8Array(width * height * 3);
  const cosAz = new Float64Array(width), sinAz = new Float64Array(width);
  for (let i = 0; i < width; i++) { const az = yaw - ((i + 0.5) / width - 0.5) * 2 * Math.PI; cosAz[i] = Math.cos(az); sinAz[i] = Math.sin(az); }
  for (let j = 0; j < height; j++) {
    const lat = (0.5 - (j + 0.5) / height) * Math.PI, c = Math.cos(lat), s = Math.sin(lat);
    for (let i = 0; i < width; i++) {
      const d: V3 = [c * cosAz[i], c * sinAz[i], s];
      let face = 0, best = -Infinity;
      for (let k = 0; k < 6; k++) { const q = dot(d, bases[k].forward); if (q > best) { best = q; face = k; } }
      const b = bases[face], f = faces[face], n = f.size;
      const px = Math.min(n - 1, Math.max(0, ((dot(d, b.right) / best + 1) / 2) * n - 0.5));
      const py = Math.min(n - 1, Math.max(0, ((1 - dot(d, b.up) / best) / 2) * n - 0.5));
      const x0 = Math.floor(px), y0 = Math.floor(py), x1 = Math.min(n - 1, x0 + 1), y1 = Math.min(n - 1, y0 + 1);
      const fx = px - x0, fy = py - y0, ch = f.channels;
      const o = (j * width + i) * 3;
      for (let k = 0; k < 3; k++) {
        const a = f.data[(y0 * n + x0) * ch + k], bb = f.data[(y0 * n + x1) * ch + k], cc = f.data[(y1 * n + x0) * ch + k], dd = f.data[(y1 * n + x1) * ch + k];
        out[o + k] = Math.round((a * (1 - fx) + bb * fx) * (1 - fy) + (cc * (1 - fx) + dd * fx) * fy);
      }
    }
    if (pause && j % 64 === 63) await pause();
  }
  return out;
}

/** The GPano XMP packet of a full sphere: its size, and the compass heading (degrees from north, clockwise) of the picture's middle. */
export function gpanoXmp(width: number, height: number, headingDegrees = 0, software = 'Lapin'): string {
  const heading = ((headingDegrees % 360) + 360) % 360;
  const attrs: [string, string | number][] = [
    ['UsePanoramaViewer', 'True'],
    ['ProjectionType', 'equirectangular'],
    ['CroppedAreaImageWidthPixels', width], ['CroppedAreaImageHeightPixels', height],
    ['FullPanoWidthPixels', width], ['FullPanoHeightPixels', height],
    ['CroppedAreaLeftPixels', 0], ['CroppedAreaTopPixels', 0],
    ['PoseHeadingDegrees', heading.toFixed(2)],
    ['InitialViewHeadingDegrees', heading.toFixed(2)], ['InitialViewPitchDegrees', 0], ['InitialViewRollDegrees', 0],
    ['StitchingSoftware', software],
  ];
  const body = attrs.map(([k, v]) => `GPano:${k}="${v}"`).join(' ');
  return `<?xpacket begin="﻿" id="W5M0MpCehiHzreSzNTczkc9d"?><x:xmpmeta xmlns:x="adobe:ns:meta/"><rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"><rdf:Description rdf:about="" xmlns:GPano="http://ns.google.com/photos/1.0/panorama/" ${body}/></rdf:RDF></x:xmpmeta><?xpacket end="w"?>`;
}

const te = new TextEncoder();
const XMP_JPEG_HEADER = 'http://ns.adobe.com/xap/1.0/\0';

/** A JPEG with an XMP segment (APP1) after its JFIF/Exif headers; one that is no JPEG comes back as it is. */
export function withJpegXmp(jpeg: Uint8Array, xmp: string): Uint8Array {
  if (jpeg.length < 4 || jpeg[0] !== 0xff || jpeg[1] !== 0xd8) return jpeg;
  let at = 2;
  while (at + 4 <= jpeg.length && jpeg[at] === 0xff && (jpeg[at + 1] === 0xe0 || jpeg[at + 1] === 0xe1)) at += 2 + ((jpeg[at + 2] << 8) | jpeg[at + 3]);
  const body = te.encode(XMP_JPEG_HEADER + xmp);
  if (body.length > 65533) throw new Error('The XMP packet is too large for a JPEG segment.');
  const seg = new Uint8Array(4 + body.length);
  seg[0] = 0xff; seg[1] = 0xe1; seg[2] = (body.length + 2) >> 8; seg[3] = (body.length + 2) & 255;
  seg.set(body, 4);
  const out = new Uint8Array(jpeg.length + seg.length);
  out.set(jpeg.subarray(0, at), 0);
  out.set(seg, at);
  out.set(jpeg.subarray(at), at + seg.length);
  return out;
}

/** The XMP packet of a JPEG, or null. */
export function readJpegXmp(jpeg: Uint8Array): string | null {
  const td = new TextDecoder();
  for (let o = 2; o + 4 <= jpeg.length && jpeg[o] === 0xff;) {
    const len = (jpeg[o + 2] << 8) | jpeg[o + 3];
    if (jpeg[o + 1] === 0xe1) {
      const text = td.decode(jpeg.subarray(o + 4, o + 2 + len));
      if (text.startsWith(XMP_JPEG_HEADER)) return text.slice(XMP_JPEG_HEADER.length);
    }
    if (jpeg[o + 1] === 0xda) break;
    o += 2 + len;
  }
  return null;
}

/** A PNG with the XMP packet as its iTXt "XML:com.adobe.xmp" chunk, before IEND. */
export function withPngXmp(png: Uint8Array, xmp: string): Uint8Array {
  const chunk = iTXt('XML:com.adobe.xmp', xmp);
  const end = png.length - 12; // IEND: length(4) type(4) crc(4)
  if (end < 8) return png;
  const out = new Uint8Array(png.length + chunk.length);
  out.set(png.subarray(0, end), 0);
  out.set(chunk, end);
  out.set(png.subarray(end), end + chunk.length);
  return out;
}
