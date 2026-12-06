import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { failSplash, resetSplash, hideSplash, SLOW_TEXT, stageOf, STAGE_TEXT, watchStartup, type StartState, type StartStore } from './splash';

// A page of just the splash's parts (the tests run without a DOM).
class Node {
  textContent = ''; onclick: (() => void) | null = null; dataset: Record<string, string> = {}; style: Record<string, string> = {};
  private cls = new Set<string>(); removed = false;
  classList = { add: (c: string) => { this.cls.add(c); }, contains: (c: string) => this.cls.has(c) };
  constructor(private parts: Record<string, Node> = {}) {}
  querySelector(sel: string): Node | null { return this.parts[sel.slice(1)] ?? null; }
  remove() { this.removed = true; }
  click() { this.onclick?.(); }
}
let splash: Node | null = null;
const page = () => {
  splash = new Node({ 'splash-version': new Node(), 'splash-status': Object.assign(new Node(), { textContent: 'Starting Lapin…' }), 'splash-close': new Node() });
  vi.stubGlobal('document', { getElementById: (id: string) => (id === 'splash' && splash && !splash.removed ? splash : null) });
};
const fake = (s: StartState): StartStore & { set(n: Partial<StartState>): void } => {
  const ls = new Set<(s: StartState) => void>();
  return { getState: () => s, subscribe: (l) => { ls.add(l); return () => ls.delete(l); }, set(n) { s = { ...s, ...n }; ls.forEach((l) => l(s)); } };
};
const status = () => splash?.querySelector('.splash-status')?.textContent;

describe('the startup splash', () => {
  beforeEach(() => { vi.useFakeTimers(); resetSplash(); page(); });
  afterEach(() => { vi.unstubAllGlobals(); vi.useRealTimers(); });

  it('reads the step from the session: engine, then project, then done; a problem is a failure', () => {
    expect(stageOf({ connected: false, info: null, engineProblem: null })).toBe('engine');
    expect(stageOf({ connected: true, info: null, engineProblem: null })).toBe('project');
    expect(stageOf({ connected: true, info: {}, engineProblem: null })).toBe('done');
    expect(stageOf({ connected: false, info: null, engineProblem: 'x' })).toBe('failed');
  });

  it('steps along and goes when the engine has answered', () => {
    const store = fake({ connected: false, info: null, engineProblem: null });
    watchStartup(store);
    expect(status()).toBe(STAGE_TEXT.engine);
    store.set({ connected: true });
    expect(status()).toBe(STAGE_TEXT.project);
    store.set({ info: {} });
    vi.advanceTimersByTime(300);
    expect(splash?.removed).toBe(true);
  });

  it('shows an engine failure, and Close lets the user in', () => {
    const store = fake({ connected: false, info: null, engineProblem: null });
    watchStartup(store);
    store.set({ engineProblem: 'The engine stopped before it started. Log: /x/lapin-host.log' });
    expect(status()).toContain('lapin-host.log');
    expect(splash?.classList.contains('failed')).toBe(true);
    splash?.querySelector('.splash-close')?.click();
    vi.advanceTimersByTime(300);
    expect(splash?.removed).toBe(true);
  });

  it('says so when the start takes too long, instead of hanging', () => {
    const store = fake({ connected: false, info: null, engineProblem: null });
    watchStartup(store, 1000);
    vi.advanceTimersByTime(1001);
    expect(status()).toBe(SLOW_TEXT);
  });

  it('does nothing without the page\'s splash (a view window, a test)', () => {
    splash = null;
    expect(() => { hideSplash(); failSplash('x'); watchStartup(fake({ connected: false, info: null, engineProblem: null })); }).not.toThrow();
  });
});
