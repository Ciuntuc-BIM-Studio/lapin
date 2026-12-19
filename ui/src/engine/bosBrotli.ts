/**
 * Web Brotli decompression bridge for BIM Open Schema (.bos) files in the browser (docs/todo.md).
 * Uses the native Web Streams `DecompressionStream` when available so Brotli-compressed Parquet pages
 * can be decoded in browser WASM builds where .NET's BrotliStream throws PlatformNotSupportedException.
 */

export function supportsWebBrotli(): boolean {
  if (typeof DecompressionStream === 'undefined') return false;
  try {
    // Some browsers support gzip/deflate only; instantiating with 'br' probes native Brotli support.
    new DecompressionStream('br' as CompressionFormat);
    return true;
  } catch {
    return false;
  }
}

export async function decompressBrotliWeb(compressed: Uint8Array, expectedSize?: number): Promise<Uint8Array> {
  if (!supportsWebBrotli()) {
    throw new Error('This browser does not support native Brotli DecompressionStream.');
  }
  const stream = new Blob([new Uint8Array(compressed)]).stream().pipeThrough(new DecompressionStream('br' as CompressionFormat));
  const buf = await new Response(stream).arrayBuffer();
  const out = new Uint8Array(buf);
  if (expectedSize !== undefined && out.byteLength !== expectedSize) {
    throw new Error(`Brotli page size mismatch: expected ${expectedSize} bytes, got ${out.byteLength}.`);
  }
  return out;
}
