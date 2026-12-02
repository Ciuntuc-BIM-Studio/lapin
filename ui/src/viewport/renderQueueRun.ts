/**
 * The render queue at work (docs/plan-render.md, S5): each ticked view put in front, rendered by the 3D view
 * (Viewport3D's renderStill, the same code the Render dialog's Save image uses) and its file written into the folder the
 * user chose (the desktop) or downloaded (the browser). The rules of the queue (order, an error that does not stop the
 * others, resuming) are renderQueue.ts's.
 */

import { download, isDesktop, toBase64 } from '../engine/files';
import { engine, useSession } from '../engine/session';
import { LONG_TIMEOUT_MS } from '../engine/client';
import { useUi } from '../app/store';
import { notify } from '../app/store';
import { Cancelled, itemKey, patchItem, QUALITY_SAMPLES, rateOf, runQueue, stillFileName, syncViews, setItems, useRenderQueue, type QueueItem } from './renderQueue';
import { extensionOf, mimeOf } from './stillImage';
import { setRendering, useRenderApi, useRenderMode, useRenderSettings } from './renderMode';
import { useRenderProfile } from './render3d';

let stopping = false;

/** The project's saved 3D views, and the plain 3D view first, as the queue lists them. */
export function viewsOfProject(): { id: string | null; name: string }[] {
  const out: { id: string | null; name: string }[] = [{ id: null, name: '3D' }];
  for (const n of useSession.getState().nodes.values()) if (n.props.kind === '3d') out.push({ id: n.id, name: n.name });
  return out;
}

/** The project's name, as a picture's file name begins. */
export const projectName = (): string => useSession.getState().doc?.path?.split(/[\\/]/).pop()?.replace(/\.[^.]+$/, '') || 'New project';

/** The queue's list brought up to the project's views (the ones listed keep their settings). */
export function refreshQueue(): void {
  const { items } = useRenderQueue.getState();
  const next = syncViews(items, viewsOfProject());
  if (JSON.stringify(next) !== JSON.stringify(items)) setItems(next);
}

const wait = (ms: number) => new Promise((r) => setTimeout(r, ms));

/** Puts a 3D view in front and waits until the 3D view has taken it and can render. */
async function bringForward(item: QueueItem): Promise<void> {
  const profile = useRenderProfile.getState().profile;
  if (profile === 'drawing' || profile === 'diagram') throw new Error('Rendering needs the medium or realistic view: View → Display quality.');
  useUi.setState({ view: '3d', view3dId: item.viewId });
  if (!useRenderMode.getState().on) setRendering(true);
  const key = itemKey(item);
  for (let i = 0; i < 300; i++) {
    if (stopping) throw new Cancelled();
    if (useRenderApi.getState().api?.viewKey === key && useUi.getState().view === '3d') break;
    if (i === 299) throw new Error('The 3D view did not open.');
    await wait(100);
  }
  // The view's camera, layers and section box are applied by the view's own effects: a moment.
  await wait(700);
}

/** A file written into the chosen folder (the desktop), or downloaded. */
export async function put(folder: string | null, name: string, bytes: Uint8Array, mime: string): Promise<string> {
  if (folder) {
    const path = `${folder.replace(/[\\/]+$/, '')}${folder.includes('\\') ? '\\' : '/'}${name}`;
    await engine.call('file.write', { path, data: toBase64(bytes) }, { timeoutMs: LONG_TIMEOUT_MS });
    return name;
  }
  download(bytes, name, mime);
  return name;
}

/** The folder the pictures go into: asked of the user on the desktop (null: cancelled), none in the browser (downloads). */
export async function chooseFolder(): Promise<string | null | undefined> {
  if (!isDesktop()) return undefined;
  const dialog = await import('@tauri-apps/plugin-dialog');
  const picked = await dialog.open({ directory: true, multiple: false, title: 'Where the pictures go' });
  return typeof picked === 'string' ? picked : null;
}

export function stopQueue(): void {
  stopping = true;
  useRenderApi.getState().api?.cancel();
}

/** Runs what is pending in the queue; resolves when it is done, stopped or every picture has been tried. */
export async function runRenderQueue(): Promise<void> {
  const state = useRenderQueue.getState();
  if (state.running) return;
  const folder = await chooseFolder();
  if (folder === null) return;
  stopping = false;
  useRenderQueue.setState({ running: true });
  const project = projectName();
  try {
    const result = await runQueue(useRenderQueue.getState().items, {
      render: async (item) => {
        await bringForward(item);
        const api = useRenderApi.getState().api;
        if (!api) throw new Error('The 3D view is not ready.');
        const st = useRenderSettings.getState();
        const r = await api.render({ width: item.width, height: item.height, limit: 'samples', samples: QUALITY_SAMPLES[item.quality], seconds: st.seconds, denoise: st.denoise, format: item.format, view: item.name, fresh: true });
        if (!r) throw new Cancelled();
        return await put(folder ?? null, stillFileName(project, item.name, r.width, r.height, extensionOf(r.format)), r.bytes, mimeOf(r.format));
      },
      update: (index, patch) => patchItem(index, patch),
      measured: (item, seconds) => useRenderQueue.setState({ rate: rateOf(item, seconds) }),
    });
    notify(result.cancelled ? 'The render queue was stopped.' : result.failed ? 'The render queue is done, but some pictures failed.' : 'The render queue is done.');
  } finally {
    useRenderQueue.setState({ running: false, index: -1 });
  }
}
