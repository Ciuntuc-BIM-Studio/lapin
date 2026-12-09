/**
 * Vision hints (vision.ts) wired to this window: the engine's `scan.candidatePoints`, a canvas for the PNG, the assistant's Ollama
 * connection and its vision model. The desktop's only, as the assistant is: in the web build (the engine in a page) there are no
 * vision hints. Without a vision model chosen nothing is asked and nothing is sent.
 */

import { engine } from '../../engine/session';
import { isDesktop } from '../../engine/files';
import { notify } from '../../app/store';
import { fetchTransport, shellTransport, transportFor, useAssistantSettings, visionCapable } from '../../assistant/ollama';
import { useDetect } from './detect';
import { keepHints, lookAt, MAX_LOOK, ollamaVisionChat, type VisionDeps } from './vision';

/** A look's failure for one candidate as the panel says it (a phrase of the interface): a label outside the list said plainly. */
const panelError = (e: string) => (e.startsWith('„') ? 'The vision model\'s answer was not one of the labels.' : e);

/** Vision hints exist in this build: the desktop's, as the assistant. */
export const visionBuild = (): boolean => import.meta.env.VITE_ENGINE !== 'worker';

/** RGBA pixels as a PNG through a canvas, base64 without its `data:` prefix. */
function canvasPng(rgba: Uint8ClampedArray, w: number, h: number): string {
  const canvas = document.createElement('canvas');
  canvas.width = w; canvas.height = h;
  const ctx = canvas.getContext('2d');
  if (!ctx) throw new Error('No canvas to draw the picture on.');
  ctx.putImageData(new ImageData(new Uint8ClampedArray(rgba), w, h), 0, 0);
  return canvas.toDataURL('image/png').replace(/^data:image\/png;base64,/, '');
}

/** What a look needs here; null in the web build. The model is the one chosen in the assistant's settings (none: off). */
export function liveVisionDeps(): VisionDeps | null {
  if (!visionBuild()) return null;
  const { url, visionModel } = useAssistantSettings.getState();
  const t = transportFor(location.origin, isDesktop()) === 'shell' ? shellTransport() : fetchTransport();
  return {
    ask: <T,>(name: string, args: Record<string, unknown>) => engine.call<T>('doc.query', { name, args }),
    png: canvasPng,
    chat: ollamaVisionChat(t, url),
    model: visionModel ?? null,
    capable: (m) => visionCapable(t, url, m),
  };
}

/** The panel's Look: the candidates given (at most MAX_LOOK) looked at, their hints kept beside them; nothing else changes. */
export async function lookFromPanel(ids: readonly string[]): Promise<void> {
  const deps = liveVisionDeps();
  if (!deps) return;
  const s = useDetect.getState();
  const list = s.candidates.filter((c) => ids.includes(c.id)).slice(0, MAX_LOOK);
  if (!list.length || s.looking.length) return;
  if (!deps.model) { notify('No vision model is chosen: choose one in the assistant\'s settings (Vision model). Vision hints are off without one.'); return; }
  useDetect.setState({ looking: list.map((c) => c.id) });
  try {
    if ((await deps.capable(deps.model)) !== true) { notify('The vision model chosen does not say it can see pictures: choose another in the assistant\'s settings.'); return; }
    const r = await lookAt(deps, list);
    keepHints(r.hints);
    const errors = Object.values(r.errors);
    if (errors.length) notify(panelError(errors[0]!));
  } catch (e) {
    notify(e instanceof Error ? e.message : String(e));
  } finally {
    useDetect.setState({ looking: [] });
  }
}
