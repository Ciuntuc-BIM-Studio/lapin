/**
 * SVG pictures (a vector logo, forum topic 562, decision PLACEHOLDER-SVG). The engine makes the SVG safe (no script, no event
 * attribute, nothing reaching outside the file: `drafting.svgSource`) and keeps it on the image; the interface rasterises the
 * safe text with the browser's own SVG renderer (an <img> drawn on a canvas: no library, and an SVG shown as an image never runs
 * scripts or loads anything) into a PNG at print resolution, which the screen and sheets show. The PDF and the DXF draw the SVG
 * itself as vectors when they can.
 */

/** Dots per inch the picture is made at, on paper at its placed size. */
export const SVG_DPI = 600;
/** The picture's longer side at least and at most (pixels), and its pixels at most in all. */
export const SVG_MIN_PX = 512;
export const SVG_MAX_PX = 4096;
export const SVG_MAX_PIXELS = 12_000_000;

/**
 * The picture's pixels for an SVG of its own size `w` × `h` (any unit: only its proportions count) laid `paperMm` wide on paper:
 * 600 dpi, its longer side kept between 512 and 4096 px and its pixels under twelve million.
 */
export function svgRasterSize(w: number, h: number, paperMm: number): { width: number; height: number } {
  const aspect = w > 0 && h > 0 ? h / w : 0.5;
  let width = Math.ceil((Math.max(paperMm, 1) / 25.4) * SVG_DPI);
  const longer = () => Math.max(width, width * aspect);
  if (longer() < SVG_MIN_PX) width = Math.ceil(SVG_MIN_PX / Math.max(1, aspect));
  if (longer() > SVG_MAX_PX) width = Math.floor(SVG_MAX_PX / Math.max(1, aspect));
  if (width * width * aspect > SVG_MAX_PIXELS) width = Math.floor(Math.sqrt(SVG_MAX_PIXELS / aspect));
  return { width: Math.max(1, width), height: Math.max(1, Math.round(width * aspect)) };
}

/**
 * The SVG sized to draw `width` × `height` pixels: its root's width and height replaced, and a viewBox given from its own size
 * (`w` × `h`, CSS pixels) when it has none, so it scales rather than crops.
 */
export function sizedSvg(svg: string, width: number, height: number, w: number, h: number): string {
  const m = /<svg\b[^>]*>/i.exec(svg);
  if (!m) return svg;
  let tag = m[0].replace(/\s(width|height)\s*=\s*("[^"]*"|'[^']*')/gi, '');
  if (!/\sviewBox\s*=/i.test(tag)) tag = tag.replace(/^<svg\b/i, `<svg viewBox="0 0 ${w} ${h}"`);
  tag = tag.replace(/^<svg\b/i, `<svg width="${width}" height="${height}"`);
  return svg.slice(0, m.index) + tag + svg.slice(m.index + m[0].length);
}

/** The SVG (already made safe by the engine) drawn by the browser into a PNG of `width` × `height` pixels, transparent where it draws nothing. */
export async function rasteriseSvg(svg: string, width: number, height: number, w: number, h: number): Promise<Uint8Array> {
  const url = URL.createObjectURL(new Blob([sizedSvg(svg, width, height, w, h)], { type: 'image/svg+xml' }));
  try {
    const img = new Image();
    img.decoding = 'async';
    await new Promise<void>((resolve, reject) => {
      img.onload = () => resolve();
      img.onerror = () => reject(new Error('The SVG could not be drawn as a picture.'));
      img.src = url;
    });
    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    const g = canvas.getContext('2d');
    if (!g) throw new Error('The SVG could not be drawn as a picture.');
    g.drawImage(img, 0, 0, width, height);
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/png'));
    if (!blob) throw new Error('The SVG could not be drawn as a picture.');
    return new Uint8Array(await blob.arrayBuffer());
  } finally {
    URL.revokeObjectURL(url);
  }
}

/** Whether a file is an SVG by its name. */
export const isSvgName = (name: string): boolean => /\.svg$/i.test(name);
