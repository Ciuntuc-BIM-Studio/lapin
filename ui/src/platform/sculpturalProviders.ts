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

const _depth = new Map<string, DepthProvider>();
const _img3d = new Map<string, ImageTo3DProvider>();

/** Register a photo-to-depth-map provider for Parts Editor Relief; returns an unregister callback. */
export function addDepthProvider(provider: DepthProvider): () => void {
  _depth.set(provider.id, provider);
  return () => { _depth.delete(provider.id); };
}

export function depthProviders(): DepthProvider[] {
  return [..._depth.values()];
}

/** Register an image-to-3D-mesh provider; returns an unregister callback. */
export function addImageTo3DProvider(provider: ImageTo3DProvider): () => void {
  _img3d.set(provider.id, provider);
  return () => { _img3d.delete(provider.id); };
}

export function imageTo3DProviders(): ImageTo3DProvider[] {
  return [..._img3d.values()];
}
