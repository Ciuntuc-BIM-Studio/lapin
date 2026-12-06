/**
 * What renders Lapin on this computer (issue #183, a slow view in a Wayland session): the graphics chip and its driver
 * as WebGL names them, whether that is software rendering, the screen's pixel ratio, and on the desktop app the system,
 * the webview engine and its version and, on Linux, the session (Wayland or X11), the desktop and the WebKitGTK switches
 * set. Shown in Help → About (with Copy) and carried by in-app reports as `graphics`. Nothing of the user or the project.
 */

import { weakGpu } from '../viewport/probes';

/** The graphics as WebGL reports them. */
export interface GlInfo {
  renderer: string;
  vendor: string;
  /** "WebGL 2" or "WebGL 1". */
  version: string;
  maxTextureSize: number;
  /** A software renderer (llvmpipe, SwiftShader, softpipe…): the GPU is not used at all. */
  software: boolean;
  /** A weak chip (an integrated or software one, or a small texture limit): the view lowers its reflections (probes.ts). */
  weak: boolean;
}

/** What only the desktop shell knows (system_info in desktop/src-tauri/src/lib.rs). */
export interface SystemInfo {
  os: string;
  arch: string;
  /** Linux: the distribution (os-release's PRETTY_NAME). */
  distro?: string;
  /** WebKitGTK, WebView2 or WKWebView. */
  webview: string;
  webviewVersion?: string;
  /** Linux: wayland or x11 (XDG_SESSION_TYPE), the desktop (XDG_CURRENT_DESKTOP), the displays set. */
  sessionType?: string;
  desktop?: string;
  waylandDisplay?: boolean;
  x11Display?: boolean;
  /** Linux: the WebKitGTK and Mesa switches, as set (absent when unset). */
  webkitDisableDmabufRenderer?: string;
  webkitDisableCompositingMode?: string;
  gdkBackend?: string;
  libglAlwaysSoftware?: string;
  nvDisableExplicitSync?: string;
  /** Linux: the switches Lapin set itself at start (NVIDIA under Wayland, issue #183), as NAME=value. */
  setByLapin?: string[];
}

export interface Diagnostics {
  where: 'desktop' | 'web';
  userAgent: string;
  devicePixelRatio: number;
  /** The screen, in CSS pixels. */
  screen: string;
  gl: GlInfo | null;
  system: SystemInfo | null;
}

/** The desktop app (Tauri's window), as engine/files.ts's isDesktop, safe where there is no window (the tests). */
const isDesktop = (): boolean => typeof window !== 'undefined' && Boolean((window as unknown as { __TAURI_INTERNALS__?: unknown }).__TAURI_INTERNALS__);

const SOFTWARE = /llvmpipe|lavapipe|softpipe|swiftshader|software rasterizer|software adapter|microsoft basic render/i;

/** Whether a renderer's name is a software one (the CPU draws, no GPU). */
export const softwareRenderer = (renderer: string): boolean => SOFTWARE.test(renderer);

/** The part of a WebGL context read here (a mock in the tests). */
export interface GlLike {
  RENDERER: number; VENDOR: number; MAX_TEXTURE_SIZE: number;
  getParameter(p: number): unknown;
  getExtension(name: string): unknown;
}

/** Read a context's names (unmasked where the browser allows), version and limits. */
export function readGl(gl: GlLike, webgl2: boolean): GlInfo {
  const dbg = gl.getExtension('WEBGL_debug_renderer_info') as { UNMASKED_RENDERER_WEBGL: number; UNMASKED_VENDOR_WEBGL: number } | null;
  const str = (v: unknown) => (v === null || v === undefined ? '' : String(v));
  const renderer = str(dbg ? gl.getParameter(dbg.UNMASKED_RENDERER_WEBGL) : null) || str(gl.getParameter(gl.RENDERER));
  const vendor = str(dbg ? gl.getParameter(dbg.UNMASKED_VENDOR_WEBGL) : null) || str(gl.getParameter(gl.VENDOR));
  const maxTextureSize = Number(gl.getParameter(gl.MAX_TEXTURE_SIZE)) || 0;
  return { renderer, vendor, version: webgl2 ? 'WebGL 2' : 'WebGL 1', maxTextureSize, software: softwareRenderer(renderer), weak: weakGpu(renderer, maxTextureSize) };
}

/** The 3D view's context while it is open (Viewport3D): read instead of making a second one. */
let viewportGl: WebGLRenderingContext | WebGL2RenderingContext | null = null;
export function setViewportGl(gl: WebGLRenderingContext | WebGL2RenderingContext | null): void { viewportGl = gl; }

const isWebgl2 = (gl: unknown): boolean => typeof WebGL2RenderingContext !== 'undefined' && gl instanceof WebGL2RenderingContext;

/** The graphics: the 3D view's context if open, else a throwaway canvas's (released at once); null without WebGL. */
export function glInfo(): GlInfo | null {
  try {
    if (viewportGl && !viewportGl.isContextLost()) return readGl(viewportGl, isWebgl2(viewportGl));
  } catch { /* fall back to a canvas of its own */ }
  if (typeof document === 'undefined') return null;
  const canvas = document.createElement('canvas');
  let gl: WebGLRenderingContext | WebGL2RenderingContext | null = null;
  try {
    gl = canvas.getContext('webgl2') ?? canvas.getContext('webgl');
    if (!gl) return null;
    return readGl(gl, isWebgl2(gl));
  } catch {
    return null;
  } finally {
    try { (gl?.getExtension('WEBGL_lose_context') as { loseContext(): void } | null)?.loseContext(); } catch { /* released with the canvas */ }
    canvas.width = canvas.height = 0;
  }
}

/** The desktop shell's part, asked once; null on the web or if the shell cannot say. */
let system: Promise<SystemInfo | null> | null = null;
export function systemInfo(): Promise<SystemInfo | null> {
  if (!isDesktop()) return Promise.resolve(null);
  system ??= import('@tauri-apps/api/core')
    .then(({ invoke }) => invoke<SystemInfo>('system_info'))
    .catch(() => null);
  return system;
}

/** Everything, from this window. */
export async function collectDiagnostics(): Promise<Diagnostics> {
  const w = typeof window !== 'undefined' ? window : undefined;
  return {
    where: isDesktop() ? 'desktop' : 'web',
    userAgent: typeof navigator !== 'undefined' ? navigator.userAgent : '',
    devicePixelRatio: w?.devicePixelRatio ?? 1,
    screen: w ? `${w.screen.width}×${w.screen.height}` : '',
    gl: glInfo(),
    system: await systemInfo(),
  };
}

/** The diagnostics as lines of text, for About and for pasting into a report or an issue (English, as the code reads). */
export function diagnosticsText(d: Diagnostics): string {
  const lines: string[] = [];
  const add = (label: string, value: string | number | boolean | undefined | null) => {
    if (value === undefined || value === null || value === '') return;
    lines.push(`${label}: ${typeof value === 'boolean' ? (value ? 'yes' : 'no') : value}`);
  };
  if (d.gl) {
    add('Renderer', d.gl.renderer);
    add('Vendor', d.gl.vendor);
    add('WebGL', `${d.gl.version}, max texture ${d.gl.maxTextureSize}`);
    add('Software rendering', d.gl.software);
    add('Weak GPU', d.gl.weak);
  } else {
    lines.push('WebGL: not available');
  }
  add('Pixel ratio', d.devicePixelRatio);
  add('Screen', d.screen);
  const s = d.system;
  if (s) {
    add('System', `${s.os} ${s.arch}`);
    add('Distribution', s.distro);
    add('Webview', s.webviewVersion ? `${s.webview} ${s.webviewVersion}` : s.webview);
    add('Session', s.sessionType);
    add('Desktop', s.desktop);
    add('WAYLAND_DISPLAY set', s.waylandDisplay);
    add('DISPLAY set', s.x11Display);
    add('WEBKIT_DISABLE_DMABUF_RENDERER', s.webkitDisableDmabufRenderer);
    add('WEBKIT_DISABLE_COMPOSITING_MODE', s.webkitDisableCompositingMode);
    add('GDK_BACKEND', s.gdkBackend);
    add('LIBGL_ALWAYS_SOFTWARE', s.libglAlwaysSoftware);
    add('__NV_DISABLE_EXPLICIT_SYNC', s.nvDisableExplicitSync);
    if (s.setByLapin?.length) add('Set by Lapin (NVIDIA under Wayland)', s.setByLapin.join(', '));
  }
  add('Runs in', d.where);
  add('User agent', d.userAgent);
  return lines.join('\n');
}
