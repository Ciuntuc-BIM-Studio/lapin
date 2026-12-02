/**
 * Panoramas and videos at work (docs/plan-render.md, S7). Both are made of pictures the 3D view renders through the same
 * machinery as a still (Viewport3D's renderStill: the path tracer in pieces, with its denoise) or draws live (the medium or
 * realistic view as the window shows it): a panorama is six faces of 90° from one point joined (panorama.ts), a video is one
 * picture a frame along a camera path or the sun's time-lapse (cameraPath.ts), encoded by the browser's own H.264 encoder
 * (WebCodecs) into an MP4 written here (mp4.ts), or written as numbered PNG pictures where the browser has no encoder.
 * Every picture is of what the 3D view shows (one resolver); the model is only read.
 */

import { useSession } from '../engine/session';
import { notify, useUi } from '../app/store';
import { useCamera, poseOf } from './camera';
import { type Key, type Shot, type SunTrack, frameCount, shotAt, sunAt, timeOfFrame, durationOf, type V3 } from './cameraPath';
import { assemble, faceBases, faceSizeFor, gpanoXmp, withJpegXmp, withPngXmp, type FacePicture } from './panorama';
import { Mp4Writer } from './mp4';
import { setRendering, useRenderApi, useRenderMode, useRenderSettings, type RenderApi, type StillJob } from './renderMode';
import { useRenderProfile } from './render3d';
import { addResult, Cancelled, stillFileName } from './renderQueue';
import { chooseFolder, projectName, put } from './renderQueueRun';
import { encodePng, type StillMeta } from './stillImage';
import type { Engine } from './movieSettings';

let stopping = false;
export const movieRunning = { value: false };

/** Stops the panorama or video being made: the picture in hand is dropped and nothing is written. */
export function stopMovie(): void {
  stopping = true;
  useRenderApi.getState().api?.cancel();
}

export interface Progress { done: number; total: number; what: string }
type Report = (p: Progress) => void;

const pause = () => new Promise<void>((r) => setTimeout(r, 0));
const check = () => { if (stopping) throw new Cancelled(); };

/** The 3D view's api, once it is in front and can render (the profile must be the medium or the realistic one). */
async function api3d(engine: Engine): Promise<RenderApi> {
  const profile = useRenderProfile.getState().profile;
  if (profile === 'drawing' || profile === 'diagram') throw new Error('Rendering needs the medium or realistic view: View → Display quality.');
  if (useUi.getState().view !== '3d') throw new Error('Open a 3D view first.');
  if (engine === 'live') {
    if (useRenderMode.getState().on) { setRendering(false); await new Promise((r) => setTimeout(r, 300)); }
  } else {
    if (!useRenderMode.getState().on) setRendering(true);
    for (let i = 0; i < 100 && !useRenderApi.getState().api; i++) await new Promise((r) => setTimeout(r, 100));
  }
  const api = useRenderApi.getState().api;
  if (!api) throw new Error('The 3D view is not ready.');
  return api;
}

const viewName = (): string => {
  const id = useUi.getState().view3dId;
  return (id && useSession.getState().nodes.get(id)?.name) || '3D';
};

/** The view's camera now. */
export function currentShot(): Shot {
  const c = useCamera.getState();
  return { position: [c.position.x, c.position.y, c.position.z], target: [c.target.x, c.target.y, c.target.z], fov: (c.fov * 180) / Math.PI };
}

/** The key for the camera as it stands, `time` seconds into a path. */
export function keyOfView(time: number): Key {
  return { time, ...currentShot() };
}

/** Puts the 3D view's camera where a key says (a way to see a key before rendering). */
export function goToShot(s: Shot): void {
  const [px, py, pz] = s.position, [tx, ty, tz] = s.target;
  useCamera.getState().api?.orbitTo(poseOf({ x: px, y: py, z: pz }, { x: tx, y: ty, z: tz }), false);
}

const rgbToRgba = (rgb: Uint8Array, w: number, h: number): Uint8Array => {
  const out = new Uint8Array(w * h * 4);
  for (let i = 0, j = 0; i < w * h; i++) { out[j++] = rgb[3 * i]; out[j++] = rgb[3 * i + 1]; out[j++] = rgb[3 * i + 2]; out[j++] = 255; }
  return out;
};

async function putFile(folder: string | null, name: string, bytes: Uint8Array, mime: string): Promise<string> {
  return await put(folder, name, bytes, mime);
}

// ─── Panorama ───

export interface PanoramaJob {
  engine: Engine;
  width: 4096 | 8192;
  format: 'jpeg' | 'png8';
  samples: number;
  denoise: boolean;
  /** Where the eye stands: the view's camera (default). */
  eye?: V3;
  /** The compass the middle of the picture looks at: the view's camera azimuth (default), radians from +x. */
  yaw?: number;
}

/** The faces of a panorama as pictures of the 3D view, in `faceBases` order. */
async function renderFaces(api: RenderApi, job: PanoramaJob, eye: V3, yaw: number, report: Report): Promise<FacePicture[]> {
  const bases = faceBases(yaw);
  const size = faceSizeFor(job.width);
  const faces: FacePicture[] = [];
  for (let i = 0; i < 6; i++) {
    check();
    report({ done: i, total: 6, what: bases[i].name });
    const b = bases[i];
    // Each face's own up (the top and bottom look along Z, so the camera's up cannot be Z there).
    const shot: Shot = { position: eye, target: [eye[0] + b.forward[0], eye[1] + b.forward[1], eye[2] + b.forward[2]], fov: 90, up: b.up };
    if (job.engine === 'trace') {
      const st = useRenderSettings.getState();
      const r = await api.render({ width: size, height: size, limit: 'samples', samples: job.samples, seconds: st.seconds, denoise: job.denoise, format: 'png8', view: viewName(), fresh: true, shot, raw: true, same: i > 0 });
      if (!r || !r.raw) throw new Cancelled();
      faces.push({ size: r.width, channels: 3, data: r.raw });
    } else {
      const r = api.live(shot, { square: true });
      if (!r) throw new Error('The view could not be drawn: close the Render view and try again.');
      faces.push({ size: r.width, channels: 4, data: r.rgba });
      await pause();
    }
  }
  return faces;
}

/** Renders and saves a panorama; resolves with the file's name. Errors and stops are listed in the queue too. */
export async function makePanorama(job: PanoramaJob, report: Report): Promise<string | null> {
  if (movieRunning.value) return null;
  const folder = await chooseFolder();
  if (folder === null) return null;
  stopping = false; movieRunning.value = true;
  const t0 = performance.now();
  const height = job.width / 2;
  const name = `Panorama ${useUi.getState().view3dId ? viewName() : '3D'}`;
  try {
    const api = await api3d(job.engine);
    const cam = useCamera.getState();
    const eye = job.eye ?? ([cam.position.x, cam.position.y, cam.position.z] as V3);
    const yaw = job.yaw ?? cam.azimuth;
    const faces = await renderFaces(api, job, eye, yaw, report);
    report({ done: 6, total: 6, what: 'join' });
    await pause();
    const rgb = await assemble(faces, job.width, height, yaw, pause);
    check();
    const xmp = gpanoXmp(job.width, height, 90 - (yaw * 180) / Math.PI);
    const meta: StillMeta = { project: projectName(), view: viewName(), date: new Date().toISOString(), sun: 'panorama', width: job.width, height, samples: job.engine === 'trace' ? job.samples : 0 };
    let bytes: Uint8Array;
    if (job.format === 'jpeg') bytes = withJpegXmp(await jpegOf(rgb, job.width, height), xmp);
    else bytes = withPngXmp(await encodePng({ width: job.width, height, data: rgb, bits: 8 }, meta), xmp);
    const file = await putFile(folder ?? null, stillFileName(projectName(), `${viewName()} 360`, job.width, height, job.format === 'jpeg' ? 'jpg' : 'png'), bytes, job.format === 'jpeg' ? 'image/jpeg' : 'image/png');
    addResult('panorama', name, job.width, height, { file, seconds: (performance.now() - t0) / 1000 });
    notify(`Saved ${file}.`);
    return file;
  } catch (e) {
    if (e instanceof Cancelled || (e instanceof Error && e.message === 'cancelled')) { notify('The panorama was stopped.'); return null; }
    const error = e instanceof Error ? e.message : String(e);
    addResult('panorama', name, job.width, height, { error });
    notify('The panorama could not be made.');
    return null;
  } finally { movieRunning.value = false; useRenderMode.setState({ still: null }); }
}

async function jpegOf(rgb: Uint8Array, w: number, h: number): Promise<Uint8Array> {
  const canvas = document.createElement('canvas');
  canvas.width = w; canvas.height = h;
  const ctx = canvas.getContext('2d');
  if (!ctx) throw new Error('This image is too large for a JPEG here: save it as a PNG.');
  // A band of rows at a time: a 8192 × 4096 RGBA copy at once is 134 MB.
  const band = 256;
  for (let y = 0; y < h; y += band) {
    const n = Math.min(band, h - y);
    const img = ctx.createImageData(w, n);
    for (let i = 0, j = y * w * 3; i < w * n; i++, j += 3) { img.data[4 * i] = rgb[j]; img.data[4 * i + 1] = rgb[j + 1]; img.data[4 * i + 2] = rgb[j + 2]; img.data[4 * i + 3] = 255; }
    ctx.putImageData(img, 0, y);
  }
  const blob = await new Promise<Blob | null>((r) => canvas.toBlob(r, 'image/jpeg', 0.92));
  if (!blob) throw new Error('This image is too large for a JPEG here: save it as a PNG.');
  return new Uint8Array(await blob.arrayBuffer());
}

// ─── Video ───

export interface VideoJob {
  engine: Engine;
  /** What moves: a path of keys, or the sun (the camera stays where `shot` has it). */
  track: { kind: 'path'; keys: Key[] } | { kind: 'sun'; sun: SunTrack; seconds: number; shot: Shot };
  width: number;
  /** The shape of the picture: the view's height over width. */
  aspect: number;
  fps: number;
  samples: number;
  denoise: boolean;
  format: 'mp4' | 'png';
}

/** The H.264 profile and level a size needs (High; level 4.2 to 1080p, 5.1 above). */
export const avcCodecFor = (width: number, height: number): string => (width * height <= 1920 * 1088 ? 'avc1.64002a' : 'avc1.640033');

/** A size H.264 accepts: even. */
export const evenSize = (width: number, aspect: number): { width: number; height: number } => ({ width: Math.max(16, Math.floor(width / 2) * 2), height: Math.max(16, Math.floor((width * aspect) / 2) * 2) });

interface Encoder {
  add(rgba: Uint8Array, index: number): Promise<void>;
  finish(): Promise<Uint8Array>;
}

/** An H.264 encoder through WebCodecs writing an MP4, or null where the browser has none for this size. */
async function mp4Encoder(width: number, height: number, fps: number): Promise<Encoder | null> {
  const w = globalThis as unknown as { VideoEncoder?: typeof VideoEncoder; VideoFrame?: typeof VideoFrame };
  if (!w.VideoEncoder || !w.VideoFrame) return null;
  const config: VideoEncoderConfig = { codec: avcCodecFor(width, height), width, height, framerate: fps, bitrate: Math.round(Math.min(60e6, Math.max(4e6, width * height * fps * 0.12))), avc: { format: 'avc' }, latencyMode: 'quality' };
  let supported = false;
  try { supported = Boolean((await w.VideoEncoder.isConfigSupported(config)).supported); } catch { supported = false; }
  if (!supported) return null;
  const muxer = new Mp4Writer(width, height, fps);
  let failure: Error | null = null;
  const encoder = new w.VideoEncoder({
    output: (chunk, meta) => {
      const d = meta?.decoderConfig?.description;
      if (d && !muxer.ready) muxer.setConfig(d instanceof ArrayBuffer ? new Uint8Array(d) : new Uint8Array((d as ArrayBufferView).buffer, (d as ArrayBufferView).byteOffset, (d as ArrayBufferView).byteLength));
      const data = new Uint8Array(chunk.byteLength);
      chunk.copyTo(data);
      muxer.add(data, chunk.type === 'key');
    },
    error: (e) => { failure = e; },
  });
  encoder.configure(config);
  return {
    async add(rgba, index) {
      if (failure) throw failure;
      // The encoder is not left to pile frames up (each is a whole picture).
      while (encoder.encodeQueueSize > 3) await new Promise((r) => setTimeout(r, 10));
      const frame = new w.VideoFrame!(rgba, { format: 'RGBA', codedWidth: width, codedHeight: height, timestamp: Math.round((index * 1e6) / fps), duration: Math.round(1e6 / fps) });
      encoder.encode(frame, { keyFrame: index % (fps * 2) === 0 });
      frame.close();
    },
    async finish() {
      await encoder.flush();
      encoder.close();
      if (failure) throw failure;
      return muxer.finish();
    },
  };
}

/** The sun's direction for a day and an hour (the engine's), or null. */
async function sunDirection(date: string, hour: number): Promise<[number, number, number] | null> {
  const { sunQuery } = await import('../modules/core/sun');
  const s = await sunQuery(date, hour);
  if (!s) return null;
  return s.altitude > 0 ? s.dir : null;
}

/** A video's shot and sun at a frame. */
export async function frameOf(job: VideoJob, i: number, n: number): Promise<{ shot: Shot; sun?: [number, number, number] | null }> {
  if (job.track.kind === 'path') {
    const keys = job.track.keys;
    const start = Math.min(...keys.map((k) => k.time));
    return { shot: shotAt(keys, start + timeOfFrame(i, n, durationOf(keys))) };
  }
  const stop = sunAt(job.track.sun, n <= 1 ? 0 : i / (n - 1));
  return { shot: job.track.shot, sun: await sunDirection(stop.date, stop.hour) };
}

export const framesOf = (job: VideoJob): number => frameCount(job.track.kind === 'path' ? durationOf(job.track.keys) : job.track.seconds, job.fps);

/** Renders a video frame by frame and saves it; resolves with the file's name (the first picture's for a PNG sequence). */
export async function makeVideo(job: VideoJob, report: Report): Promise<string | null> {
  if (movieRunning.value) return null;
  const folder = await chooseFolder();
  if (folder === null) return null;
  stopping = false; movieRunning.value = true;
  const t0 = performance.now();
  const { width, height } = evenSize(job.width, job.aspect);
  const n = framesOf(job);
  const name = `Video ${viewName()}`;
  const base = stillFileName(projectName(), viewName(), width, height, 'mp4');
  try {
    const api = await api3d(job.engine);
    const encoder = job.format === 'mp4' ? await mp4Encoder(width, height, job.fps) : null;
    if (job.format === 'mp4' && !encoder) notify('This computer cannot encode H.264 here: the frames are saved as numbered PNG pictures.');
    const files: string[] = [];
    for (let i = 0; i < n; i++) {
      check();
      report({ done: i, total: n, what: 'frame' });
      const f = await frameOf(job, i, n);
      let rgba: Uint8Array;
      if (job.engine === 'trace') {
        const st = useRenderSettings.getState();
        const r = await api.render({ width, height, limit: 'samples', samples: job.samples, seconds: st.seconds, denoise: job.denoise, format: 'png8', view: viewName(), fresh: true, shot: f.shot, ...(f.sun !== undefined ? { sun: f.sun } : {}), raw: true, same: i > 0 } satisfies StillJob);
        if (!r || !r.raw) throw new Cancelled();
        rgba = rgbToRgba(r.raw, r.width, r.height);
      } else {
        const r = api.live(f.shot, f.sun !== undefined ? { sun: f.sun } : undefined);
        if (!r) throw new Error('The view could not be drawn: close the Render view and try again.');
        rgba = await fitRgba(r, width, height);
      }
      if (encoder) await encoder.add(rgba, i);
      else files.push(await putFile(folder ?? null, base.replace(/\.mp4$/, ` ${String(i + 1).padStart(4, '0')}.png`), await encodePng({ width, height, data: rgbaToRgb(rgba), bits: 8 }), 'image/png'));
    }
    report({ done: n, total: n, what: 'write' });
    let file: string;
    if (encoder) file = await putFile(folder ?? null, base, await encoder.finish(), 'video/mp4');
    else file = files[0] ?? base;
    addResult('video', name, width, height, { file: encoder ? file : `${files.length} PNG`, seconds: (performance.now() - t0) / 1000 });
    notify(`Saved ${file}.`);
    return file;
  } catch (e) {
    if (e instanceof Cancelled || (e instanceof Error && e.message === 'cancelled')) { notify('The video was stopped.'); return null; }
    const error = e instanceof Error ? e.message : String(e);
    addResult('video', name, width, height, { error });
    notify('The video could not be made.');
    return null;
  } finally {
    movieRunning.value = false;
    useRenderMode.setState({ still: null });
    // The sun is the view's again.
    void import('../modules/core/sun').then((m) => m.applySun());
  }
}

const rgbaToRgb = (rgba: Uint8Array): Uint8Array => {
  const out = new Uint8Array((rgba.length / 4) * 3);
  for (let i = 0, j = 0; i < rgba.length; i += 4) { out[j++] = rgba[i]; out[j++] = rgba[i + 1]; out[j++] = rgba[i + 2]; }
  return out;
};

/** A live picture at the size the video has: scaled (the window's shape is the video's) through a canvas. */
async function fitRgba(r: { width: number; height: number; rgba: Uint8Array }, width: number, height: number): Promise<Uint8Array> {
  if (r.width === width && r.height === height) return r.rgba;
  const from = document.createElement('canvas');
  from.width = r.width; from.height = r.height;
  from.getContext('2d')!.putImageData(new ImageData(new Uint8ClampedArray(r.rgba.buffer as ArrayBuffer, r.rgba.byteOffset, r.rgba.byteLength), r.width, r.height), 0, 0);
  const to = document.createElement('canvas');
  to.width = width; to.height = height;
  const ctx = to.getContext('2d', { willReadFrequently: true })!;
  ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(from, 0, 0, width, height);
  return new Uint8Array(ctx.getImageData(0, 0, width, height).data.buffer);
}
