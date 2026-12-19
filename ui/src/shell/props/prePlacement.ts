/**
 * Pre-placement element properties (in-app report #331):
 * stores per-class / per-tool default attributes before the user clicks the first point
 * so PropertiesPanel and creation tools share the same pre-placement configuration.
 */

export interface PrePlacementDefaults {
  typeId?: string;
  height?: number;
  thickness?: number;
  width?: number;
  sillHeight?: number;
  baseOffset?: number;
  material?: string;
  layer?: string;
  extra?: Record<string, unknown>;
}

type Listener = () => void;

const store = new Map<string, PrePlacementDefaults>();
const listeners = new Set<Listener>();

function emit() {
  for (const fn of listeners) fn();
}

export function getPrePlacement(key: string): PrePlacementDefaults {
  return store.get(key) ?? {};
}

export function setPrePlacement(key: string, patch: Partial<PrePlacementDefaults>): PrePlacementDefaults {
  const next: PrePlacementDefaults = { ...(store.get(key) ?? {}), ...patch };
  store.set(key, next);
  emit();
  return next;
}

export function resetPrePlacement(key?: string): void {
  if (key === undefined) store.clear();
  else store.delete(key);
  emit();
}

export function subscribePrePlacement(fn: Listener): () => void {
  listeners.add(fn);
  return () => listeners.delete(fn);
}
