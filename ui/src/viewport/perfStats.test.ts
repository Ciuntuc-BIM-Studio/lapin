import { describe, expect, it } from 'vitest';
import type { Diagnostics } from '../app/diagnostics';
import { buildPerfLog, FrameSampler, IDLE_GAP_MS, percentile, perfLogName, snapshotOf, statsOf, usePerfStatus, setPerfStatus } from './perfStats';

describe('percentile and statsOf', () => {
  it('interpolates between the sorted values', () => {
    expect(percentile([1, 2, 3, 4, 5], 50)).toBe(3);
    expect(percentile([10, 20], 50)).toBe(15);
    expect(percentile([1, 2, 3, 4, 5], 100)).toBe(5);
    expect(percentile([7], 95)).toBe(7);
    expect(percentile([], 50)).toBeNaN();
  });
  it('summarises a list, ignoring what is not a number', () => {
    const s = statsOf([16, NaN, 20, 12, 100])!;
    expect(s.n).toBe(4);
    expect(s.min).toBe(12);
    expect(s.max).toBe(100);
    expect(s.avg).toBe(37);
    expect(s.p50).toBe(18);
    expect(statsOf([NaN])).toBeNull();
  });
});

describe('FrameSampler', () => {
  it('keeps only the last frames of its ring', () => {
    const s = new FrameSampler(4);
    for (let i = 1; i <= 6; i++) s.push(10 * i, i, null);
    expect(s.frames).toBe(4);
    expect(s.frameStats()!.min).toBe(30);
    expect(s.cpuStats()!.max).toBe(6);
  });
  it('leaves out a rest between two frames, and the first frame has no time', () => {
    const s = new FrameSampler();
    s.push(null, 2, null);
    s.push(16, 3, null);
    s.push(IDLE_GAP_MS + 1, 4, null);
    expect(s.frameStats()!.n).toBe(1);
    expect(s.cpuStats()!.n).toBe(3);
  });
  it('says nothing of the GPU until it was read, then puts a late time on the newest frame without one', () => {
    const s = new FrameSampler();
    s.push(16, 2, null);
    s.push(16, 2, null);
    expect(s.gpuStats()).toBeNull();
    s.late(5);
    s.late(7);
    const g = s.gpuStats()!;
    expect(g.n).toBe(2);
    expect(g.min).toBe(5);
    expect(g.max).toBe(7);
  });
  it('smooths the frames a second over the overlay window', () => {
    const s = new FrameSampler();
    for (let i = 0; i < 10; i++) s.push(20, 5, null);
    const snap = snapshotOf(s, { elements: 3, merged: 2, instanced: 1 }, false);
    expect(snap.fps).toBeCloseTo(50);
    expect(snap.gpuTimer).toBe(false);
    expect(snap.elements).toBe(3);
  });
});

describe('the time outside the drawing and the page\'s heap (forum topic 391, decision 4251)', () => {
  it('counts the long frames, those spent outside the drawing, and the heap\'s falls as collections', () => {
    const s = new FrameSampler(50);
    // Ten frames of 16 ms (5 ms drawing) while the heap climbs 2 MB a frame, a pause of 300 ms outside the drawing that frees
    // 60 MB, then a long frame of 150 ms spent drawing.
    let heap = 300;
    s.push(null, 5, null, heap);
    for (let i = 0; i < 10; i++) s.push(16, 5, null, (heap += 2));
    s.push(300, 5, null, (heap -= 60));
    s.push(150, 140, null, heap);
    expect(s.longFrames()).toEqual({ long: 2, outside: 1 });
    expect(s.outsideStats()!.max).toBe(295);
    expect(s.outsideStats()!.min).toBe(10);
    const h = s.heapStats()!;
    expect(h.collections).toBe(1);
    expect(h.freedMb).toBe(60);
    expect(h.last).toBe(260);
    expect(h.mb.max).toBe(320);
  });
  it('says nothing of the heap where the browser does not', () => {
    const s = new FrameSampler(10);
    s.push(16, 5, null);
    expect(s.heapStats()).toBeNull();
    const log = buildPerfLog({ appVersion: '0', at: new Date(0), diagnostics: { where: 'browser', userAgent: '', devicePixelRatio: 1, screen: '' } as unknown as Diagnostics, view: { sampler: s, context: { canvas: '', displayQuality: 'balanced', renderProfile: 'drawing', camera: 'perspective', shadows: false, movingResolution: 'auto', movingEffects: 'auto', gpuTimer: false, pixelRatio: 1, model: { elements: 0, merged: 0, alone: 0, batches: 0, instanced: 0 } } } }) as { frames: { pageHeapMB: unknown; longFrames: { overMs: number; long: number } } };
    expect(log.frames.pageHeapMB).toBeNull();
    expect(log.frames.longFrames).toEqual({ overMs: 100, long: 0, outside: 0 });
  });
});

describe('the performance status switch', () => {
  it('is off until turned on', () => {
    expect(usePerfStatus.getState().on).toBe(false);
    setPerfStatus(true);
    expect(usePerfStatus.getState().on).toBe(true);
    setPerfStatus(false);
    expect(usePerfStatus.getState().on).toBe(false);
  });
});

describe('buildPerfLog', () => {
  const diagnostics: Diagnostics = {
    where: 'desktop', userAgent: 'UA', devicePixelRatio: 1.25, screen: '2560×1440',
    gl: { renderer: 'NVIDIA GeForce RTX 4070 SUPER', vendor: 'NVIDIA', version: 'WebGL 2', maxTextureSize: 16384, software: false, weak: false },
    system: { os: 'windows', arch: 'x86_64', webview: 'WebView2', webviewVersion: '130' },
  };
  const sampler = new FrameSampler();
  for (let i = 0; i < 20; i++) sampler.push(i === 0 ? null : 16 + (i % 4), 6 + (i % 3), null);
  sampler.counts = { calls: 900, triangles: 2_000_000, lines: 10, points: 0, geometries: 800, textures: 12 };
  const context = { canvas: '1920x1080', displayQuality: 'balanced', renderProfile: 'medium', camera: 'perspective' as const, shadows: true, movingResolution: 'auto', movingEffects: 'auto', gpuTimer: false, pixelRatio: 1, model: { elements: 40000, merged: 39000, alone: 1000, batches: 600, instanced: 12000 } };
  const at = new Date(2026, 11, 11, 9, 5);

  it('holds the hardware, the view, the model\'s counts and the frame statistics', () => {
    const log = buildPerfLog({ appVersion: '0.1.3000', at, diagnostics, view: { sampler, context }, hardwareConcurrency: 32 }) as {
      schema: string; app: string; graphics: { renderer: string }; hardware: { logicalCores: number | null };
      view: { camera: string }; model: { elements: number };
      frames: { sampled: number; continuous: number; frameMs: { p95: number }; gpuMs: null; gpuTimer: string };
      renderer: { calls: number };
    };
    expect(log.schema).toBe('lapin-perf-log/1');
    expect(log.app).toBe('0.1.3000');
    expect(log.graphics.renderer).toContain('4070');
    expect(log.hardware.logicalCores).toBe(32);
    expect(log.view.camera).toBe('perspective');
    expect(log.model.elements).toBe(40000);
    expect(log.frames.sampled).toBe(20);
    expect(log.frames.continuous).toBe(19);
    expect(log.frames.frameMs.p95).toBeGreaterThan(0);
    expect(log.frames.gpuMs).toBeNull();
    expect(log.frames.gpuTimer).toContain('not offered');
    expect(log.renderer.calls).toBe(900);
  });
  it('is still a log with no 3D view open', () => {
    const log = buildPerfLog({ appVersion: '1', at, diagnostics, view: null }) as { frames: null; graphics: { renderer: string } };
    expect(log.frames).toBeNull();
    expect(log.graphics.renderer).toBeTruthy();
  });
  it('carries nothing of the user or the project: no file names, paths or ids', () => {
    const text = JSON.stringify(buildPerfLog({ appVersion: '0.1.3000', at, diagnostics, view: { sampler, context } }));
    expect(text).not.toMatch(/globalid|\.lapin|\.ifc|\/Users\/|C:\\\\/i);
    expect(Object.keys(JSON.parse(text)).sort()).toEqual(['app', 'at', 'engine', 'frames', 'graphics', 'hardware', 'model', 'renderer', 'runsIn', 'schema', 'system', 'userAgent', 'view']);
  });
  it('names its file by the date, not by the project', () => {
    expect(perfLogName(at)).toBe('lapin-performance-20261211-0905.json');
  });
});
