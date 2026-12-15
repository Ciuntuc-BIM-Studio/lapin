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
  /**
   * The names are the webview's stand-ins, not the chip's (`maskedGlNames`): WebKit (WebKitGTK on Linux, WKWebView, Safari)
   * answers "Apple GPU" / "Apple Inc." on every computer (in-app report #325: an AMD Radeon RX 9060 XT), and a context
   * without the debug extension says only "WebKit WebGL". Then the system's list of display cards is the true name.
   */
  masked?: boolean;
}

/** A display card as the Linux kernel lists it (desktop/src-tauri's display_cards_in): PCI ids, driver, names from pci.ids. */
export interface DisplayCard {
  vendorId: string;
  deviceId: string;
  driver?: string;
  /** The firmware started the screen on it (sysfs boot_vga). */
  bootVga?: boolean;
  vendor?: string;
  name?: string;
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
  /** Linux: the display cards the kernel knows (/sys/class/drm), whatever WebGL says (in-app report #325). */
  displayCards?: DisplayCard[];
}

/**
 * What the engine holds in memory (the engine's session.memory, decision 2345): its collector's heap, what it committed, the
 * process's working set, and its builds' share. Bytes.
 */
export interface EngineMemory {
  heapBytes: number;
  committedBytes: number;
  workingSetBytes: number;
  collector: string;
  cores: number;
  builds: number;
  buildBytes: number;
  reads: number;
  sharedReads: number;
  sharedGroups: number;
}

/** The 3D view's drawing now (MergedLayer.stats, decision 2344): elements merged, drawn alone and why, batches, a frame's time. */
export interface View3dStats {
  merged: number;
  alone: number;
  why: Record<string, number>;
  batches: number;
  /** Of the merged, those drawn as instances of a shape many share (decision 2407), and the instance batches among the batches. */
  instanced?: number;
  instBatches?: number;
  /** Of the merged, the copies of a shared mesh (furniture, doors, windows: decisions 2407, 2432), and those merged per chunk (too few share their mesh). */
  copies?: number;
  copiesFew?: number;
  /** The main thread's time for the last frames drawn (ms, their mean). */
  frameMs: number;
}

export interface Diagnostics {
  where: 'desktop' | 'web';
  userAgent: string;
  devicePixelRatio: number;
  /** The screen, in CSS pixels. */
  screen: string;
  gl: GlInfo | null;
  system: SystemInfo | null;
  /** The engine's memory, when it answers (forum topic 391): a report about a slow or heavy project carries it. */
  engine?: EngineMemory | null;
  /** The 3D view's drawing, while one is open. */
  view3d?: View3dStats | null;
}

/** Who asks the engine for its memory (support.ts sets it: this file stays free of the engine's client). */
let engineMemory: (() => Promise<EngineMemory | null>) | null = null;
export function setEngineMemorySource(f: (() => Promise<EngineMemory | null>) | null): void { engineMemory = f; }

/** The open 3D view's drawing (Viewport3D sets it while open). */
let viewStats: (() => View3dStats | null) | null = null;
export function setViewport3dStats(f: (() => View3dStats | null) | null): void { viewStats = f; }

/** The desktop app (Tauri's window), as engine/files.ts's isDesktop, safe where there is no window (the tests). */
const isDesktop = (): boolean => typeof window !== 'undefined' && Boolean((window as unknown as { __TAURI_INTERNALS__?: unknown }).__TAURI_INTERNALS__);

const SOFTWARE = /llvmpipe|lavapipe|softpipe|swiftshader|software rasterizer|software adapter|microsoft basic render/i;

/** Whether a renderer's name is a software one (the CPU draws, no GPU). */
export const softwareRenderer = (renderer: string): boolean => SOFTWARE.test(renderer);

/**
 * Whether WebGL's names are a webview's stand-ins rather than the chip's: WebKit's fixed "Apple GPU" (vendor "Apple Inc.",
 * given by WebKitGTK and WKWebView whatever the hardware) or its masked "WebKit WebGL". Other browsers name the chip (ANGLE's
 * "ANGLE (AMD, …)", Mesa's "AMD Radeon RX … (radeonsi, …)").
 */
export const maskedGlNames = (renderer: string, vendor: string): boolean =>
  /^\s*(apple gpu|webkit webgl)\s*$/i.test(renderer) || (renderer.trim() === '' && /^\s*(apple inc\.?|webkit)\s*$/i.test(vendor));

/** The short maker's name for the PCI vendor ids met on display cards (pci.ids' names are long: "Advanced Micro Devices, Inc. [AMD/ATI]"). */
const PCI_VENDORS: Record<string, string> = {
  '1002': 'AMD', '1022': 'AMD', '10de': 'NVIDIA', '8086': 'Intel', '1a03': 'ASPEED', '15ad': 'VMware', '1af4': 'Virtio', '1234': 'QEMU',
  '1414': 'Microsoft', '80ee': 'VirtualBox', '1b36': 'Red Hat', '5143': 'Qualcomm', '106b': 'Apple',
};

/** A display card as one line: maker and model, PCI ids, driver, whether it started the screen. */
export function displayCardText(c: DisplayCard): string {
  const maker = PCI_VENDORS[c.vendorId.toLowerCase()] ?? c.vendor ?? `vendor ${c.vendorId}`;
  const model = c.name ?? 'unknown model';
  const notes = [`${c.vendorId}:${c.deviceId}`, c.driver ? `driver ${c.driver}` : null, c.bootVga ? 'started the screen' : null].filter(Boolean).join(', ');
  return `${maker} ${model} (${notes})`;
}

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
  const info: GlInfo = { renderer, vendor, version: webgl2 ? 'WebGL 2' : 'WebGL 1', maxTextureSize, software: softwareRenderer(renderer), weak: weakGpu(renderer, maxTextureSize) };
  if (maskedGlNames(renderer, vendor)) info.masked = true;
  return info;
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
    engine: engineMemory ? await engineMemory().catch(() => null) : null,
    view3d: (() => { try { return viewStats?.() ?? null; } catch { return null; } })(),
  };
}

const GB = (b: number) => `${(b / 2 ** 30).toFixed(2)} GB`;
const M = (n: number) => (n >= 1e6 ? `${(n / 1e6).toFixed(1)} M` : n.toLocaleString('en-US'));

/** The diagnostics as lines of text, for About and for pasting into a report or an issue (English, as the code reads). */
export function diagnosticsText(d: Diagnostics): string {
  const lines: string[] = [];
  const add = (label: string, value: string | number | boolean | undefined | null) => {
    if (value === undefined || value === null || value === '') return;
    lines.push(`${label}: ${typeof value === 'boolean' ? (value ? 'yes' : 'no') : value}`);
  };
  if (d.gl) {
    // A webview's stand-in names are said to be so (report #325: "Apple GPU" on an AMD card under Linux), never passed off as the chip.
    const masked = d.gl.masked ? ' (the webview\'s stand-in name, not the chip: WebKit hides the real one from WebGL)' : '';
    add('Renderer', d.gl.renderer ? `${d.gl.renderer}${masked}` : '');
    add('Vendor', d.gl.vendor ? `${d.gl.vendor}${masked}` : '');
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
    if (s.setByLapin?.length) add('Set by Lapin (nouveau, NVIDIA)', s.setByLapin.join(', '));
    for (const c of s.displayCards ?? []) add('Display card (system)', displayCardText(c));
  }
  const e = d.engine;
  if (e) {
    add('Engine memory', `heap ${GB(e.heapBytes)}, committed ${GB(e.committedBytes)}, working set ${GB(e.workingSetBytes)} (${e.collector}, ${e.cores} cores)`);
    add('Engine builds', `${M(e.builds)} (${GB(e.buildBytes)}), reads ${M(e.reads)} own, ${M(e.sharedReads)} shared in ${e.sharedGroups} groups`);
  }
  const v = d.view3d;
  if (v) {
    const why = Object.entries(v.why).filter(([, n]) => n > 0).sort((a, b) => b[1] - a[1]).map(([k, n]) => `${k} ${M(n)}`).join(', ');
    const few = v.copiesFew ? `, ${M(v.copiesFew)} copies too few to instance` : '';
    const inst = v.instanced || v.copiesFew ? ` (${M(v.instanced ?? 0)} as instances, ${M(v.instBatches ?? 0)} instance batches${few})` : '';
    add('3D view', `${M(v.merged)} merged${inst}, ${M(v.alone)} alone${why ? ` (${why})` : ''}, ${M(v.batches)} batches, frame ${v.frameMs.toFixed(1)} ms`);
  }
  add('Runs in', d.where);
  add('User agent', d.userAgent);
  return lines.join('\n');
}
