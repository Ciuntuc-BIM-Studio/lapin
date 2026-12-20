/**
 * A 3D mouse (3Dconnexion SpaceMouse and the like) read through WebHID (docs/plan-3d-mouse.md, stage S1).
 *
 * The device is read through its own HID report descriptor, as the public USB HID specification describes it: the
 * Generic Desktop page's multi-axis controller (usage 0x08) with the axes X, Y, Z, Rx, Ry, Rz, and the Button page. No
 * 3Dconnexion SDK and no code from other drivers. Where the browser has WebHID (Chrome and Edge) the device is asked for
 * once (a click, the browser's chooser) and opened again by itself on the next visits.
 *
 * What the six axes do (`motionOf`), in the 3D view: the cap's twist turns the view round the vertical and its tilt
 * forward and back turns it up and down, both about the point under the cursor (as the wheel zooms to it); pushing the
 * cap forward and back zooms, sideways and up and down pans. Each axis can be turned round in Preferences, since devices
 * and drivers do not agree on the signs.
 */

import { create } from 'zustand';

/** The axes in the order the device names them: X, Y, Z (moving the cap), Rx, Ry, Rz (tilting and twisting it). */
export type Axes = [number, number, number, number, number, number];
export const AXIS_NAMES = ['X', 'Y', 'Z', 'Rx', 'Ry', 'Rz'] as const;

/** WebHID's usages carry their page in the upper 16 bits. */
const GENERIC_DESKTOP = 0x01;
const BUTTON_PAGE = 0x09;
const MULTI_AXIS = 0x08;
const usageOf = (page: number, id: number) => ((page << 16) | id) >>> 0;
/** X (0x30) to Rz (0x35) on the Generic Desktop page. */
const AXIS_USAGES = [0x30, 0x31, 0x32, 0x33, 0x34, 0x35].map((u) => usageOf(GENERIC_DESKTOP, u));

/** The vendors that make these devices (facts, not code): Logitech's old 3Dconnexion id and 3Dconnexion's own. */
export const VENDORS = [0x046d, 0x256f] as const;

// The parts of WebHID used here (not in TypeScript's DOM library yet).
export interface HidItem {
  isRange?: boolean; usages?: number[]; usageMinimum?: number; usageMaximum?: number;
  reportSize?: number; reportCount?: number; logicalMinimum?: number; logicalMaximum?: number; isConstant?: boolean;
}
export interface HidReport { reportId?: number; items?: HidItem[] }
export interface HidCollection { usagePage?: number; usage?: number; inputReports?: HidReport[]; children?: HidCollection[] }

/** One value in an input report: where its bits are and what it means. */
export interface Field { usage: number; bit: number; size: number; min: number; max: number }
/** The input reports' fields by report id. */
export type Layout = Map<number, Field[]>;

/** The input reports' fields, read from the descriptor's collections (as WebHID gives them). */
export function layoutOf(collections: readonly HidCollection[]): Layout {
  const out: Layout = new Map();
  const walk = (c: HidCollection) => {
    for (const r of c.inputReports ?? []) {
      const fields = out.get(r.reportId ?? 0) ?? [];
      let bit = fields.reduce((end, f) => Math.max(end, f.bit + f.size), 0);
      for (const it of r.items ?? []) {
        const size = it.reportSize ?? 0, count = it.reportCount ?? 0;
        for (let i = 0; i < count; i++) {
          let usage = -1;
          if (!it.isConstant) {
            if (it.isRange && it.usageMinimum !== undefined) usage = it.usageMinimum + i;
            else if (it.usages?.length) usage = it.usages[Math.min(i, it.usages.length - 1)];
          }
          if (usage >= 0) fields.push({ usage: usage >>> 0, bit, size, min: it.logicalMinimum ?? 0, max: it.logicalMaximum ?? 0 });
          bit += size;
        }
      }
      out.set(r.reportId ?? 0, fields);
    }
    for (const ch of c.children ?? []) walk(ch);
  };
  for (const c of collections) walk(c);
  return out;
}

/**
 * The layout these devices send when a browser gives no descriptor: report 1 the three moves (or all six axes on the
 * newer ones, 12 bytes), report 2 the three turns, report 3 the buttons; 16-bit values from −350 to 350.
 */
export function fallbackLayout(): Layout {
  const axes = (from: number, n: number): Field[] =>
    Array.from({ length: n }, (_, i) => ({ usage: AXIS_USAGES[from + i], bit: i * 16, size: 16, min: -350, max: 350 }));
  return new Map([
    [1, axes(0, 6)],
    [2, axes(3, 3)],
    [3, Array.from({ length: 48 }, (_, i) => ({ usage: usageOf(BUTTON_PAGE, i + 1), bit: i, size: 1, min: 0, max: 1 }))],
  ]);
}

/** The bits of a field, as a number (little-endian, signed when the field can be below zero). */
function readField(data: DataView, f: Field): number | null {
  if (f.bit + f.size > data.byteLength * 8 || f.size < 1 || f.size > 32) return null;
  let v = 0;
  for (let i = 0; i < f.size; i++) {
    const b = f.bit + i;
    if ((data.getUint8(b >> 3) >> (b & 7)) & 1) v += 2 ** i;
  }
  if (f.min < 0 && v >= 2 ** (f.size - 1)) v -= 2 ** f.size;
  return v;
}

/** The most buttons followed (an Enterprise model has over 30; its descriptor may count more). */
export const MAX_BUTTONS = 128;

/**
 * What a report says: the axes it holds (−1 to 1, the others undefined) and, when it holds buttons, which of its
 * buttons (by number, 0 the first) it reports and which of those are down. A device may report its buttons in several reports.
 */
export interface Reading { axes: (number | undefined)[]; buttons?: { reported: number[]; down: number[] } }

/** An input report read with its fields (`data` without the report id, as WebHID gives it). */
export function readReport(layout: Layout, reportId: number, data: DataView): Reading | null {
  const fields = layout.get(reportId);
  if (!fields?.length) return null;
  const axes: (number | undefined)[] = [undefined, undefined, undefined, undefined, undefined, undefined];
  let buttons: { reported: number[]; down: number[] } | undefined;
  for (const f of fields) {
    const raw = readField(data, f);
    if (raw === null) continue;
    const axis = AXIS_USAGES.indexOf(f.usage);
    if (axis >= 0) {
      const range = Math.max(Math.abs(f.min), Math.abs(f.max)) || 350;
      axes[axis] = Math.max(-1, Math.min(1, raw / range));
    } else if (f.usage >>> 16 === BUTTON_PAGE) {
      const n = (f.usage & 0xffff) - 1;
      if (n < 0 || n >= MAX_BUTTONS) continue;
      buttons ??= { reported: [], down: [] };
      buttons.reported.push(n);
      if (raw) buttons.down.push(n);
    }
  }
  return axes.some((a) => a !== undefined) || buttons ? { axes, buttons } : null;
}

/** The buttons held after a reading: those it reports as they are now, the others as they were. Sorted. */
export function heldAfter(held: readonly number[], r: Reading['buttons']): number[] {
  if (!r) return [...held];
  return [...new Set([...held.filter((b) => !r.reported.includes(b)), ...r.down])].sort((a, b) => a - b);
}

/** The settings, kept in the browser (Preferences → Mouse → 3D mouse). */
export interface SpaceNavSettings {
  /** 1 the default; 0.25 to 4. */
  speed: number;
  /** Each axis turned round (X, Y, Z, Rx, Ry, Rz). */
  invert: boolean[];
  /** Only the strongest of the six axes counts, for one kind of move at a time. */
  dominant: boolean;
  /** What each button does, by its number (0 the first): a view action (`space.…`, spaceNavButtons.ts) or a command id; '' nothing. */
  buttons: Record<number, string>;
}
export const DEFAULT_BUTTONS: Record<number, string> = { 0: 'space.fit', 1: 'space.planIso' };
export const DEFAULT_SETTINGS: SpaceNavSettings = { speed: 1, invert: [false, false, false, false, false, false], dominant: false, buttons: DEFAULT_BUTTONS };
export const SPEEDS = [0.25, 0.5, 1, 2, 4] as const;

/** Below this share of the full deflection an axis counts as still; above it the rest is spread over 0..1. */
export const DEAD_ZONE = 0.06;

export const deadZone = (v: number, dz = DEAD_ZONE): number => {
  const a = Math.abs(v);
  return a <= dz ? 0 : (Math.sign(v) * (a - dz)) / (1 - dz);
};

/** Full deflection: radians a second of orbit, e-folds a second of zoom, view-distances a second of pan. */
export const ORBIT_RATE = 1.6;
export const ZOOM_RATE = 1.4;
export const PAN_RATE = 0.9;

/** One frame's move: turns (radians), the zoom factor (over 1 in) and the pan across the view (in view distances). */
export interface Motion { dAzimuth: number; dPolar: number; zoom: number; panX: number; panY: number }

/**
 * The move for `dt` seconds with the cap held as `axes` (−1..1): Rz (twist) turns round the vertical, Rx (tilt forward
 * and back) up and down, Y (push and pull) zooms, X and Z pan. Ry (tilting sideways) is not used, as in most programs'
 * orbit mode. Zero when the cap is still.
 */
export function motionOf(axes: readonly number[], dt: number, s: SpaceNavSettings = DEFAULT_SETTINGS): Motion {
  let a = axes.slice(0, 6).map((v, i) => deadZone(v || 0) * (s.invert[i] ? -1 : 1));
  if (s.dominant) {
    let best = 0;
    a.forEach((v, i) => { if (Math.abs(v) > Math.abs(a[best])) best = i; });
    a = a.map((v, i) => (i === best ? v : 0));
  }
  const k = Math.max(0, dt) * s.speed;
  const [x, y, z, rx, , rz] = a;
  return {
    dAzimuth: rz * ORBIT_RATE * k,
    dPolar: rx * ORBIT_RATE * k,
    zoom: Math.exp(-y * ZOOM_RATE * k),
    panX: -x * PAN_RATE * k,
    panY: z * PAN_RATE * k,
  };
}

export const still = (m: Motion): boolean => !m.dAzimuth && !m.dPolar && m.zoom === 1 && !m.panX && !m.panY;

/** Buttons held now that were not before (by number). */
export const pressed = (before: readonly number[], now: readonly number[]): number[] => now.filter((b) => !before.includes(b));

// ---------------------------------------------------------------------------------------------------------------------
// The device (WebHID).

export type SpaceNavStatus = 'unsupported' | 'none' | 'connected' | 'error';

interface SpaceNavState {
  status: SpaceNavStatus;
  /** The device's name as it gives it. */
  device: string | null;
  error: string | null;
  axes: Axes;
  /** The buttons held now, by number (0 the first), sorted. */
  buttons: number[];
  /** performance.now() of the last report that moved an axis off zero (the 3D view ignores the driver's wheel meanwhile). */
  lastMotion: number;
  /** The last button pressed (its number), for Preferences to show which one it is; null before any. */
  lastButton: number | null;
  /** Every button pressed since the device was opened, so Preferences lists the ones this device has. Sorted. */
  seenButtons: number[];
  settings: SpaceNavSettings;
}

const STORE_KEY = 'lapin.spaceNav.v1';

function loadSettings(): SpaceNavSettings {
  try {
    const raw = typeof localStorage !== 'undefined' ? localStorage.getItem(STORE_KEY) : null;
    const o = raw ? (JSON.parse(raw) as Partial<SpaceNavSettings>) : {};
    const invert = Array.isArray(o.invert) ? DEFAULT_SETTINGS.invert.map((d, i) => o.invert?.[i] === true || (o.invert?.[i] === undefined && d)) : [...DEFAULT_SETTINGS.invert];
    const speed = typeof o.speed === 'number' && o.speed >= 0.25 && o.speed <= 4 ? o.speed : DEFAULT_SETTINGS.speed;
    const buttons: Record<number, string> = { ...DEFAULT_BUTTONS };
    if (o.buttons && typeof o.buttons === 'object') {
      for (const [k, v] of Object.entries(o.buttons)) if (/^\d+$/.test(k) && Number(k) < MAX_BUTTONS && typeof v === 'string') buttons[Number(k)] = v;
    }
    return { speed, invert, dominant: o.dominant === true, buttons };
  } catch { return { ...DEFAULT_SETTINGS, invert: [...DEFAULT_SETTINGS.invert], buttons: { ...DEFAULT_BUTTONS } }; }
}

interface HidDeviceLike {
  productName?: string; vendorId: number; opened: boolean; collections?: HidCollection[];
  open(): Promise<void>; close(): Promise<void>;
  addEventListener(type: 'inputreport', f: (e: { reportId: number; data: DataView }) => void): void;
  removeEventListener(type: 'inputreport', f: (e: { reportId: number; data: DataView }) => void): void;
}
interface HidLike {
  getDevices(): Promise<HidDeviceLike[]>;
  requestDevice(o: { filters: { vendorId?: number; usagePage?: number; usage?: number }[] }): Promise<HidDeviceLike[]>;
  addEventListener(type: 'connect' | 'disconnect', f: (e: { device: HidDeviceLike }) => void): void;
}
const hid = (): HidLike | null => (typeof navigator !== 'undefined' && (navigator as unknown as { hid?: HidLike }).hid) || null;

export const useSpaceNav = create<SpaceNavState>(() => ({
  status: hid() ? 'none' : 'unsupported', device: null, error: null,
  axes: [0, 0, 0, 0, 0, 0], buttons: [], lastMotion: 0, lastButton: null, seenButtons: [], settings: loadSettings(),
}));

export function setSpaceNavSettings(p: Partial<SpaceNavSettings>): void {
  const settings = { ...useSpaceNav.getState().settings, ...p };
  useSpaceNav.setState({ settings });
  try { localStorage.setItem(STORE_KEY, JSON.stringify(settings)); } catch { /* private mode: kept for this visit */ }
}

/** Whether a device's descriptor has the multi-axis controller (a mouse of the same vendor does not). */
const isMultiAxis = (d: HidDeviceLike) => {
  const any = (cs: readonly HidCollection[] | undefined): boolean =>
    (cs ?? []).some((c) => (c.usagePage === GENERIC_DESKTOP && c.usage === MULTI_AXIS) || any(c.children));
  return any(d.collections);
};

let current: HidDeviceLike | null = null;
/** The report listener on `current`, taken off whenever the device is let go (one listener, however often it comes back). */
let listening: { d: HidDeviceLike; f: (e: { reportId: number; data: DataView }) => void } | null = null;

function release(): void {
  if (listening) listening.d.removeEventListener('inputreport', listening.f);
  listening = null;
  current = null;
}

async function attach(d: HidDeviceLike): Promise<void> {
  if (current === d && d.opened && listening?.d === d) return;
  if (!d.opened) await d.open();
  release();
  current = d;
  const fromDescriptor = layoutOf(d.collections ?? []);
  const hasAxes = [...fromDescriptor.values()].some((fs) => fs.some((f) => AXIS_USAGES.includes(f.usage)));
  const layout = hasAxes ? fromDescriptor : fallbackLayout();
  const onReport = (e: { reportId: number; data: DataView }) => {
    if (current !== d) return;
    const r = readReport(layout, e.reportId, e.data);
    if (!r) return;
    const st = useSpaceNav.getState();
    const axes = st.axes.map((v, i) => r.axes[i] ?? v) as Axes;
    const moving = axes.some((v) => Math.abs(v) > DEAD_ZONE);
    const buttons = r.buttons ? heldAfter(st.buttons, r.buttons) : st.buttons;
    const down = pressed(st.buttons, buttons);
    useSpaceNav.setState({
      axes, buttons, lastMotion: moving ? performance.now() : st.lastMotion,
      lastButton: down.length ? down[down.length - 1] : st.lastButton,
      seenButtons: down.length ? [...new Set([...st.seenButtons, ...down])].sort((a, b) => a - b) : st.seenButtons,
    });
  };
  d.addEventListener('inputreport', onReport);
  listening = { d, f: onReport };
  useSpaceNav.setState({ status: 'connected', device: d.productName || '3D mouse', error: null });
}

/** Asks for the device (the browser's chooser; must follow a click) and opens it. */
export async function connectSpaceNav(): Promise<void> {
  const h = hid();
  if (!h) { useSpaceNav.setState({ status: 'unsupported' }); return; }
  try {
    const filters = VENDORS.map((vendorId) => ({ vendorId, usagePage: GENERIC_DESKTOP, usage: MULTI_AXIS }));
    const [d] = await h.requestDevice({ filters });
    if (d) await attach(d);
  } catch (e) {
    useSpaceNav.setState({ status: 'error', error: e instanceof Error ? e.message : String(e) });
  }
}

/** Opens a device the browser was already allowed (no chooser), and follows it being unplugged and plugged in again. */
let following = false;

export async function resumeSpaceNav(): Promise<void> {
  const h = hid();
  if (!h) return;
  // The browser's connect and disconnect followed once for the app, however many views ask.
  if (!following) {
    following = true;
    h.addEventListener('disconnect', ({ device }) => {
      if (device !== current) return;
      release();
      useSpaceNav.setState({ status: 'none', device: null, axes: [0, 0, 0, 0, 0, 0], buttons: [] });
    });
    h.addEventListener('connect', ({ device }) => { if (!current && isMultiAxis(device)) void attach(device).catch(() => {}); });
  }
  if (current) return;
  try {
    const d = (await h.getDevices()).find(isMultiAxis);
    if (d) await attach(d);
  } catch (e) {
    useSpaceNav.setState({ status: 'error', error: e instanceof Error ? e.message : String(e) });
  }
}

export async function disconnectSpaceNav(): Promise<void> {
  const d = current;
  release();
  useSpaceNav.setState({ status: hid() ? 'none' : 'unsupported', device: null, axes: [0, 0, 0, 0, 0, 0], buttons: [] });
  try { await d?.close(); } catch { /* already gone */ }
}

/** The driver's emulated wheel (3DxWare turns push and pull into wheel steps) is ignored this long after the device moved. */
export const WHEEL_QUIET_MS = 400;
export const spaceNavBusy = (now = performance.now()): boolean => now - useSpaceNav.getState().lastMotion < WHEEL_QUIET_MS;
