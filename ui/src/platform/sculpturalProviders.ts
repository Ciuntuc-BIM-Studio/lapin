/**
 * Extension SDK hooks for sculptural modelling (docs/plan-parts-sculptural.md S8):
 * allows optional extensions (e.g. local ONNX Depth Anything V2 or image-to-3D generators)
 * to plug into the Parts editor without bundling AI weights in the MIT core.
 */

export interface DepthEstimateResult {
  /** Base64-encoded 16-bit (or 8-bit) grayscale PNG heightmap (white = high). */
  pngBase64: string;
  width: number;
  height: number;
}

export interface DepthProvider {
  id: string;
  name: string;
  estimateDepth: (imageBytes: Uint8Array, options?: { invert?: boolean }) => Promise<DepthEstimateResult>;
}

export interface ImageTo3DProvider {
  id: string;
  name: string;
  generateMesh: (imageBytes: Uint8Array) => Promise<{ stlBase64: string }>;
}

/** A provider with the token of the registration that put it there: a later registration under the same id replaces it. */
interface Held<P> { provider: P; token: symbol }
const _depth = new Map<string, Held<DepthProvider>>();
const _img3d = new Map<string, Held<ImageTo3DProvider>>();

/**
 * Register `provider` under its id; the callback returned removes this registration only, never a later one that took
 * the same id (two extensions using one id, or one provider registered twice).
 */
function register<P extends { id: string }>(into: Map<string, Held<P>>, provider: P): () => void {
  const id = provider.id;
  const token = Symbol(id);
  into.set(id, { provider, token });
  return () => { if (into.get(id)?.token === token) into.delete(id); };
}

/** Register a photo-to-depth-map provider for Parts Editor Relief; returns an unregister callback. */
export function addDepthProvider(provider: DepthProvider): () => void {
  return register(_depth, provider);
}

export function depthProviders(): DepthProvider[] {
  return [..._depth.values()].map((h) => h.provider);
}

/** Register an image-to-3D-mesh provider; returns an unregister callback. */
export function addImageTo3DProvider(provider: ImageTo3DProvider): () => void {
  return register(_img3d, provider);
}

export function imageTo3DProviders(): ImageTo3DProvider[] {
  return [..._img3d.values()].map((h) => h.provider);
}
