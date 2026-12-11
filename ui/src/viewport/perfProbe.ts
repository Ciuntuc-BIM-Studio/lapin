/**
 * The GPU's time for a frame, where the browser offers EXT_disjoint_timer_query_webgl2 (Chrome and WebView2 do on most chips;
 * Safari, WebKitGTK and Firefox hide it). Thin on purpose: made only while the performance status is on (perfStats.ts).
 */

interface TimerExt { TIME_ELAPSED_EXT: number; GPU_DISJOINT_EXT: number }

export class GpuTimer {
  private readonly ext: TimerExt;
  private readonly pending: WebGLQuery[] = [];
  private open: WebGLQuery | null = null;

  private constructor(private readonly gl: WebGL2RenderingContext, ext: TimerExt) { this.ext = ext; }

  /** The timer of a context, or null when it is not WebGL 2 or the extension is hidden. */
  static of(gl: WebGLRenderingContext | WebGL2RenderingContext): GpuTimer | null {
    try {
      if (typeof WebGL2RenderingContext === 'undefined' || !(gl instanceof WebGL2RenderingContext)) return null;
      const ext = gl.getExtension('EXT_disjoint_timer_query_webgl2') as TimerExt | null;
      return ext ? new GpuTimer(gl, ext) : null;
    } catch { return null; }
  }

  /** Start timing what is drawn until end(). */
  begin(): void {
    try {
      if (this.open || this.pending.length > 6) return;
      const q = this.gl.createQuery();
      if (!q) return;
      this.gl.beginQuery(this.ext.TIME_ELAPSED_EXT, q);
      this.open = q;
    } catch { this.open = null; }
  }

  end(): void {
    try {
      if (!this.open) return;
      this.gl.endQuery(this.ext.TIME_ELAPSED_EXT);
      this.pending.push(this.open);
      this.open = null;
    } catch { this.open = null; }
  }

  /** The times (ms) of the queries that are done, oldest first. */
  poll(): number[] {
    const out: number[] = [];
    try {
      const gl = this.gl;
      const disjoint = Boolean(gl.getParameter(this.ext.GPU_DISJOINT_EXT));
      while (this.pending.length) {
        const q = this.pending[0];
        if (!gl.getQueryParameter(q, gl.QUERY_RESULT_AVAILABLE)) break;
        this.pending.shift();
        if (!disjoint) out.push(Number(gl.getQueryParameter(q, gl.QUERY_RESULT)) / 1e6);
        gl.deleteQuery(q);
      }
    } catch { /* the context was lost: nothing more to read */ }
    return out;
  }

  dispose(): void {
    try {
      if (this.open) this.gl.endQuery(this.ext.TIME_ELAPSED_EXT);
      for (const q of this.pending) this.gl.deleteQuery(q);
    } catch { /* gone with the context */ }
    this.pending.length = 0;
    this.open = null;
  }
}
