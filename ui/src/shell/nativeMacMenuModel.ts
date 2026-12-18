/** The native menu is another presentation of the existing File and top menus, not another command registry. */

export interface MenuAction {
  id: string;
  label: string;
  run: () => unknown;
  shown?: () => boolean;
  enabled?: boolean;
}
export interface MenuSection {
  head?: string;
  ids: (string | { sub: string; ids?: string[]; recent?: boolean })[];
}
export interface NativeLeaf {
  kind: 'action';
  id: string;
  label: string;
  enabled: boolean;
  run: () => unknown;
}
export interface NativeSub { kind: 'submenu'; id: string; label: string; entries: NativeEntry[] }
export interface NativeSeparator { kind: 'separator' }
export interface NativeHeading { kind: 'heading'; label: string }
export type NativeEntry = NativeLeaf | NativeSub | NativeSeparator | NativeHeading;
export type NativeMenu = NativeSub[];

export const isMacDesktop = (desktop: boolean, platform: string): boolean => desktop && /^Mac/i.test(platform);

/** The same desktop marker used by engine/files.ts. Safe in browser-only and Node tests. */
export const nativeMacAvailable = (): boolean => typeof window !== 'undefined' && typeof navigator !== 'undefined' &&
  isMacDesktop(Boolean((window as unknown as { __TAURI_INTERNALS__?: unknown }).__TAURI_INTERNALS__), navigator.platform);

/** First phase: the ordinary ribbon, on the main local macOS window only. Safe mode and classic menus always win. */
export function wantsNativeMenus(o: {
  macDesktop: boolean; chosen: boolean; main: boolean; guest: boolean; safe: boolean; classic: boolean; focused: boolean;
}): boolean {
  return o.macDesktop && o.chosen && o.main && !o.guest && !o.safe && !o.classic && o.focused;
}

const rule = (): NativeSeparator => ({ kind: 'separator' });
const sub = (id: string, label: string, entries: NativeEntry[]): NativeSub => ({ kind: 'submenu', id, label, entries });
const leaf = (prefix: string, a: MenuAction, t: (s: string) => string): NativeLeaf =>
  ({ kind: 'action', id: prefix + ':' + a.id, label: t(a.label), enabled: a.enabled !== false, run: a.run });

function joinGroups(groups: NativeEntry[][]): NativeEntry[] {
  return groups.filter((g) => g.length).flatMap((g, i) => i ? [rule(), ...g] : g);
}

export function makeNativeMenu(o: {
  sections: MenuSection[];
  actions: ReadonlyMap<string, MenuAction>;
  groups: readonly { id: string; label: string; groups: MenuAction[][] }[];
  recent: readonly { path: string; label: string; run: () => unknown }[];
  t: (s: string) => string;
}): NativeMenu {
  const { t } = o;
  const fileItem = (id: string): NativeLeaf[] => {
    const a = o.actions.get(id);
    return a && (a.shown?.() ?? true) ? [leaf('file', a, t)] : [];
  };
  const file = joinGroups(o.sections.map((section) => {
    const items = section.ids.flatMap<NativeEntry>((e) => {
      if (typeof e === 'string') return fileItem(e);
      if (e.recent) {
        const recent: NativeEntry[] = o.recent.map((r) =>
          ({ kind: 'action', id: 'recent:' + r.path, label: r.label, enabled: true, run: r.run }));
        if (!recent.length) recent.push({ kind: 'heading', label: t('No recent projects') });
        return [sub('file:recent', t(e.sub), recent)];
      }
      const children = (e.ids ?? []).flatMap(fileItem);
      return children.length ? [sub('file:sub:' + e.sub, t(e.sub), children)] : [];
    });
    return section.head && items.length ? [{ kind: 'heading', label: t(section.head) }, ...items] : items;
  }));
  const menus = [sub('file', t('File'), file), ...o.groups.map((g) =>
    sub(g.id, t(g.label), joinGroups(g.groups.map((items) => items.filter((a) => a.shown?.() ?? true).map((a) => leaf(g.id, a, t))))))];
  return menus.filter((m) => m.entries.length);
}

/** Callback identity is stable across menu refreshes, even if a recent project changes position. */
export function nativeActions(entries: readonly NativeEntry[]): Map<string, NativeLeaf> {
  const out = new Map<string, NativeLeaf>();
  const visit = (e: NativeEntry): void => {
    if (e.kind === 'submenu') e.entries.forEach(visit);
    else if (e.kind === 'action') out.set(e.id, e);
  };
  entries.forEach(visit);
  return out;
}

/** JSON ignores the action closures: only a visible change needs to rebuild the native menu. */
export const nativeMenuSignature = (menu: NativeMenu): string => JSON.stringify(menu);

/** Serialize replacing the app-wide menu. Never hide the web menu before the latest installation succeeds. */
export function nativeMenuController<M, S>(port: {
  create: (spec: S) => Promise<M>;
  swap: (menu: M) => Promise<M | null>;
  defaultMenu: () => Promise<M>;
  close: (menu: M) => Promise<void>;
}) {
  let queue: Promise<unknown> = Promise.resolve();
  let generation = 0;
  let active: M | null = null;
  let original: M | null = null;

  async function close(...menus: (M | null)[]) {
    for (const menu of new Set(menus)) if (menu !== null) {
      try { await port.close(menu); } catch { /* releasing a resource must not undo a working menu */ }
    }
  }
  async function restore() {
    if (active === null) return;
    const fallback = original ?? await port.defaultMenu();
    const displaced = await port.swap(fallback);
    const old = active;
    active = original = null;
    await close(old, displaced, fallback);
  }

  function request(spec: S | null): Promise<boolean> {
    const id = ++generation;
    const task = queue.then(async () => {
      if (id !== generation) return false;
      if (spec === null) { await restore(); return false; }
      let next: M | null = null;
      try {
        next = await port.create(spec);
        if (id !== generation) { await close(next); return false; }
        const displaced = await port.swap(next);
        const old = active;
        active = next;
        next = null;
        if (old === null) original = displaced;
        else await close(old, displaced);
        return id === generation;
      } catch (error) {
        await close(next);
        try { await restore(); } catch { /* web menus are still available */ }
        throw error;
      }
    });
    queue = task.catch(() => undefined);
    return task;
  }
  return { request };
}
