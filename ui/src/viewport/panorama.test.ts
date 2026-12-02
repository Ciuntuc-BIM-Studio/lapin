import { describe, expect, it } from 'vitest';
import { assemble, directionOf, faceBases, facePixel, faceSizeFor, gpanoXmp, readJpegXmp, withJpegXmp, withPngXmp, type FacePicture } from './panorama';
import { encodePng, readPngText } from './stillImage';

const near = (a: number[], b: number[], eps = 1e-9) => a.forEach((v, i) => expect(v).toBeCloseTo(b[i], 6 - Math.log10(1 / eps) + 6));

describe('equirectangular mapping', () => {
  it('puts the middle of the picture on the heading, the sides behind, the poles up and down', () => {
    near(directionOf(0.5, 0.5, 0), [1, 0, 0]);
    near(directionOf(0.5, 0.5, Math.PI / 2), [0, 1, 0]);
    // A quarter to the right of the middle is clockwise seen from above: from +x to -y.
    near(directionOf(0.75, 0.5, 0), [0, -1, 0]);
    near(directionOf(0.25, 0.5, 0), [0, 1, 0]);
    near(directionOf(0, 0.5, 0), [-1, 0, 0]);
    near(directionOf(0.3, 0, 0), [0, 0, 1]);
    near(directionOf(0.3, 1, 0), [0, 0, -1]);
  });

  it('lands known directions on the right face and pixel', () => {
    const bases = faceBases(0);
    const S = 512;
    const centre = (S - 1) / 2;
    const f = facePixel([1, 0, 0], S, bases);
    expect(bases[f.face].name).toBe('front'); expect(f.x).toBeCloseTo(centre); expect(f.y).toBeCloseTo(centre);
    expect(bases[facePixel([0, -1, 0], S, bases).face].name).toBe('right');
    expect(bases[facePixel([-1, 0, 0], S, bases).face].name).toBe('back');
    expect(bases[facePixel([0, 1, 0], S, bases).face].name).toBe('left');
    expect(bases[facePixel([0, 0, 1], S, bases).face].name).toBe('top');
    expect(bases[facePixel([0, 0, -1], S, bases).face].name).toBe('bottom');
    // Up and to the right of the front's middle: 45° up is the top edge of the face, 45° to the right (-y) its right edge.
    const e = facePixel([1, 0, 1], S, bases); // exactly on the front/top seam
    expect(e.y).toBeCloseTo(-0.5);
    const r = facePixel([1, -0.5, 0], S, bases);
    expect(bases[r.face].name).toBe('front');
    expect(r.x).toBeCloseTo(((0.5 + 1) / 2) * S - 0.5); expect(r.y).toBeCloseTo(centre);
    // With a heading of 90° the front looks along +y.
    expect(faceBases(Math.PI / 2)[facePixel([0, 1, 0], S, faceBases(Math.PI / 2)).face].name).toBe('front');
  });

  it('gives back the direction a face pixel was found for', () => {
    const bases = faceBases(0.7), S = 256;
    for (const [u, v] of [[0.1, 0.2], [0.9, 0.7], [0.5, 0.05], [0.33, 0.95], [0.6, 0.5]]) {
      const d = directionOf(u, v, 0.7), p = facePixel(d, S, bases), b = bases[p.face];
      const x = ((p.x + 0.5) / S) * 2 - 1, y = 1 - ((p.y + 0.5) / S) * 2;
      const r = [0, 1, 2].map((k) => b.forward[k] + x * b.right[k] + y * b.up[k]);
      const len = Math.hypot(...r);
      near(r.map((c) => c / len), d);
    }
  });

  it('assembles faces of flat colours into the picture the mapping says', async () => {
    const colours: [number, number, number][] = [[255, 0, 0], [0, 255, 0], [0, 0, 255], [255, 255, 0], [255, 0, 255], [0, 255, 255]];
    const size = faceSizeFor(64);
    const faces: FacePicture[] = colours.map((c) => {
      const data = new Uint8Array(size * size * 4);
      for (let i = 0; i < size * size; i++) data.set([...c, 255], i * 4);
      return { size, channels: 4, data };
    });
    const w = 64, h = 32;
    const pic = await assemble(faces, w, h, 0);
    const at = (u: number, v: number) => Array.from(pic.subarray((Math.floor(v * h) * w + Math.floor(u * w)) * 3, (Math.floor(v * h) * w + Math.floor(u * w)) * 3 + 3));
    expect(at(0.5, 0.5)).toEqual([255, 0, 0]); // front
    expect(at(0.75, 0.5)).toEqual([0, 255, 0]); // right
    expect(at(0.02, 0.5)).toEqual([0, 0, 255]); // back
    expect(at(0.25, 0.5)).toEqual([255, 255, 0]); // left
    expect(at(0.5, 0.02)).toEqual([255, 0, 255]); // top
    expect(at(0.5, 0.98)).toEqual([0, 255, 255]); // bottom
  });
});

describe('GPano metadata', () => {
  const xmp = gpanoXmp(8192, 4096, -90);
  it('describes a full sphere', () => {
    expect(xmp).toContain('GPano:ProjectionType="equirectangular"');
    expect(xmp).toContain('GPano:FullPanoWidthPixels="8192"');
    expect(xmp).toContain('GPano:FullPanoHeightPixels="4096"');
    expect(xmp).toContain('GPano:CroppedAreaImageWidthPixels="8192"');
    expect(xmp).toContain('GPano:UsePanoramaViewer="True"');
    expect(xmp).toContain('GPano:PoseHeadingDegrees="270.00"');
    expect(xmp).toContain('xmlns:GPano="http://ns.google.com/photos/1.0/panorama/"');
  });
  it('is carried by a JPEG after its headers and by a PNG', async () => {
    const jpeg = new Uint8Array([0xff, 0xd8, 0xff, 0xe0, 0, 4, 0, 0, 0xff, 0xdb, 0, 2, 0xff, 0xd9]);
    const out = withJpegXmp(jpeg, xmp);
    expect(Array.from(out.subarray(0, 8))).toEqual([0xff, 0xd8, 0xff, 0xe0, 0, 4, 0, 0]);
    expect(out[8]).toBe(0xff); expect(out[9]).toBe(0xe1);
    expect(readJpegXmp(out)).toBe(xmp);
    const png = await encodePng({ width: 2, height: 2, data: new Uint8Array(12), bits: 8 });
    const tagged = withPngXmp(png, xmp);
    expect(readPngText(tagged).find(([k]) => k === 'XML:com.adobe.xmp')?.[1]).toBe(xmp);
    expect(Array.from(tagged.subarray(tagged.length - 8, tagged.length - 4))).toEqual(Array.from(png.subarray(png.length - 8, png.length - 4)));
  });
});
