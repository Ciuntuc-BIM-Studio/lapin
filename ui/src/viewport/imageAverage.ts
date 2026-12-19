/**
 * An image's average colour (GitHub issue #236): a material with a photo and no colour of its own fills its faces with it on
 * drawings and sheets (the engine's Materials.ColorOf), so a 3D view in colour prints the photo's colour, not Lapin's grey.
 * Worked out here, where the browser decodes images (the engine decodes none), and kept with the image (`average`): given by
 * image.add and material.textures when an image comes in; for an image that came without one (a project saved before, an IFC's
 * textures), set once by image.average as the project opens or the image arrives.
 */

import type { NodeDto } from '../engine/protocol';

/** The longest side an image is brought down to before its pixels are summed: plenty for an average, quick for a big photo. */
const SAMPLE = 128;

/**
 * The average of RGBA pixels (as ImageData holds them) as `#rrggbb`, each pixel weighed by its opacity so the see-through part of
 * a PNG counts for nothing; null when every pixel is see-through (or there are none).
 */
export function averageColour(rgba: ArrayLike<number>): string | null {
  let r = 0, g = 0, b = 0, w = 0;
  for (let i = 0; i + 3 < rgba.length; i += 4) {
    const a = rgba[i + 3] / 255;
    if (a <= 0) continue;
    r += rgba[i] * a; g += rgba[i + 1] * a; b += rgba[i + 2] * a; w += a;
  }
  if (w <= 0) return null;
  const hex = (v: number) => Math.round(Math.min(255, Math.max(0, v / w))).toString(16).padStart(2, '0');
  return `#${hex(r)}${hex(g)}${hex(b)}`;
}

/** The average colour of a decoded picture, drawn at most SAMPLE px on its longer side; null when the browser cannot draw it. */
export function averageOfBitmap(bitmap: ImageBitmap | HTMLImageElement): string | null {
  const w0 = 'naturalWidth' in bitmap ? bitmap.naturalWidth : bitmap.width, h0 = 'naturalHeight' in bitmap ? bitmap.naturalHeight : bitmap.height;
  if (!w0 || !h0 || typeof document === 'undefined') return null;
  const scale = Math.min(1, SAMPLE / Math.max(w0, h0));
  const canvas = document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(w0 * scale));
  canvas.height = Math.max(1, Math.round(h0 * scale));
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) return null;
  ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  return averageColour(ctx.getImageData(0, 0, canvas.width, canvas.height).data);
}

/** The average colour of an image file kept as base64 (PNG or JPEG); null when it cannot be decoded here. */
export async function imageAverage(mime: string, data: string): Promise<string | null> {
  if (typeof createImageBitmap !== 'function') return null;
  try {
    const bin = atob(data);
    const bytes = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
    const bitmap = await createImageBitmap(new Blob([bytes], { type: mime }));
    try { return averageOfBitmap(bitmap); } finally { bitmap.close?.(); }
  } catch { return null; }
}

/**
 * The images a material wears as its own texture (`textureImage`) that have no average yet, each once, `skip` left out (those
 * already tried): what image.average fills. Relief maps (normal, bump…) are not colours and are left alone.
 */
export function imagesWithoutAverage(nodes: Map<string, NodeDto>, skip: ReadonlySet<string> = new Set()): { id: string; mime: string; data: string }[] {
  const out = new Map<string, { id: string; mime: string; data: string }>();
  for (const n of nodes.values()) {
    if (n.type !== 'IfcMaterial') continue;
    const id = n.props.textureImage;
    if (typeof id !== 'string' || skip.has(id) || out.has(id)) continue;
    const img = nodes.get(id);
    const mime = img?.props.mime, data = img?.props.data;
    if (!img || typeof mime !== 'string' || typeof data !== 'string' || typeof img.props.average === 'string') continue;
    out.set(id, { id, mime, data });
  }
  return [...out.values()];
}

/**
 * Fill the averages the project's textures lack (called once by the app): whenever the model changes, the images still without
 * one are decoded and given theirs in one step, each tried once a session, so an undone step is not done again behind the user.
 */
export function watchImageAverages(
  subscribe: (fn: (nodes: Map<string, NodeDto>) => void) => void,
  send: (averages: Record<string, string>) => Promise<unknown>,
  average: (mime: string, data: string) => Promise<string | null> = imageAverage,
): void {
  const tried = new Set<string>();
  let busy = false, again: Map<string, NodeDto> | null = null;
  const run = async (nodes: Map<string, NodeDto>) => {
    if (busy) { again = nodes; return; }
    const todo = imagesWithoutAverage(nodes, tried);
    if (!todo.length) return;
    busy = true;
    try {
      const averages: Record<string, string> = {};
      for (const t of todo) {
        tried.add(t.id);
        const c = await average(t.mime, t.data);
        if (c) averages[t.id] = c;
      }
      if (Object.keys(averages).length) await send(averages).catch(() => undefined);
    } finally {
      busy = false;
      const next = again;
      again = null;
      if (next) void run(next);
    }
  };
  subscribe((nodes) => void run(nodes));
}
