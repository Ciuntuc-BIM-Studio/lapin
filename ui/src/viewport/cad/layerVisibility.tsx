/**
 * LAYERVIS, the layer visibility tool (in-app idea #326, after Vectorworks' Visibility tool): click a drafted object and its whole
 * layer is set Invisible, Locked or Visible; hovering lights every object of that layer in the view first, so what a click
 * touches is seen before it. The tool stays on for the next layer. Locked is the layers' own Lock flag (a greyed display
 * and a protection against edits are not built: they need the engine's drawing to know the layer).
 */

import { create } from 'zustand';
import { execute, useSession } from '../../engine/session';
import { cadHost, cadLog, registerCommand, submit, useCad, type Step } from './session';
import type { Shape } from './shapes';

export type LayerVisMode = 'visible' | 'greyed' | 'locked' | 'invisible';

/** The mode the tool runs in, remembered between runs. */
export const useLayerVis = create<{ mode: LayerVisMode }>(() => ({ mode: 'invisible' }));

const MODE_WORD: Record<LayerVisMode, string> = { visible: 'Visible', greyed: 'Greyed', locked: 'Locked', invisible: 'Invisible' };

/** The layer a drafted node is on (layer 0 when it says none). */
export const layerOf = (props: Record<string, unknown> | undefined): string => (typeof props?.layer === 'string' && props.layer ? props.layer : '0');

/** The drafted shapes of one view on one layer, by id. */
export function draftsOnLayer(nodes: ReadonlyMap<string, { props: Record<string, unknown> }>, viewId: string, layer: string): string[] {
  const out: string[] = [];
  for (const [id, n] of nodes) if (n.props.predefinedType === 'DRAFT' && n.props.viewId === viewId && layerOf(n.props) === layer) out.push(id);
  return out;
}

/** What setting a layer to a mode changes (drafting.setLayer's fields). */
export const layerPatch = (mode: LayerVisMode): { visible: boolean; locked?: boolean; greyed?: boolean } =>
  mode === 'invisible' ? { visible: false }
  : mode === 'greyed' ? { visible: true, locked: true, greyed: true }
  : mode === 'locked' ? { visible: true, locked: true, greyed: false }
  : { visible: true, locked: false, greyed: false };

function layerVisibility(): Step {
  const nodes = () => useSession.getState().nodes as unknown as ReadonlyMap<string, { props: Record<string, unknown> }>;
  const under = (at: { x: number; y: number }) => {
    const h = cadHost();
    const hit = h?.pickDraft(at);
    const n = hit ? nodes().get(hit.id) : null;
    return h && hit && n ? { h, layer: layerOf(n.props) } : null;
  };
  const set = (m: LayerVisMode) => () => { useLayerVis.setState({ mode: m }); return step(); };
  const step = (): Step => {
    const mode = useLayerVis.getState().mode;
    return {
      prompt: `Click an object to make its layer ${MODE_WORD[mode]} [Invisible/Greyed/Locked/Visible: ${MODE_WORD[mode]}] (Enter to finish)`, want: 'pick',
      hint: 'Layer visibility: hover an object to light its layer · click sets the layer · I, G, L, V change what a click does · Esc or Enter ends',
      keywords: { I: set('invisible'), INVISIBLE: set('invisible'), G: set('greyed'), GREYED: set('greyed'), L: set('locked'), LOCKED: set('locked'), V: set('visible'), VISIBLE: set('visible') },
      raw: true,
      // Every object of the layer under the cursor, lit with the layer's name.
      highlight: (at) => {
        const u = under(at);
        if (!u) return null;
        const shapes: Shape[] = [];
        for (const id of draftsOnLayer(nodes(), u.h.viewId, u.layer)) { const s = u.h.shapeOf(id); if (s) shapes.push(s); }
        return { shapes, label: `${u.layer} · ${shapes.length}` };
      },
      pick: async (hit) => {
        const n = nodes().get(hit.id);
        if (!n) return step();
        const layer = layerOf(n.props);
        const done = await execute('drafting.setLayer', { name: layer, ...layerPatch(mode) });
        if (done !== null) cadLog(`Layer ${layer}: ${MODE_WORD[mode].toLowerCase()}.`);
        return step();
      },
      pickElement: () => { cadLog('Layer visibility takes drafted lines and shapes: click one.'); return step(); },
      enter: () => null,
    };
  };
  return step();
}

/** The command bar's three modes. */
export function LayerVisibilityOptions() {
  const mode = useLayerVis((s) => s.mode);
  const running = useCad((s) => s.step);
  const choose = (m: LayerVisMode, key: string) => { if (running) void submit(key); else useLayerVis.setState({ mode: m }); };
  return (
    <span className="align-bar" data-testid="layervis-bar">
      <button type="button" className={`cad-toggle${mode === 'invisible' ? ' on' : ''}`} data-action="layervis-invisible" aria-pressed={mode === 'invisible'}
        title="A click hides the object's whole layer (show it again in the status bar's Layers pop-up)" onClick={() => choose('invisible', 'I')}>Invisible</button>
      <button type="button" className={`cad-toggle${mode === 'greyed' ? ' on' : ''}`} data-action="layervis-greyed" aria-pressed={mode === 'greyed'}
        title="A click greys and locks the object's whole layer (halftone display)" onClick={() => choose('greyed', 'G')}>Greyed</button>
      <button type="button" className={`cad-toggle${mode === 'locked' ? ' on' : ''}`} data-action="layervis-locked" aria-pressed={mode === 'locked'}
        title="A click locks the object's whole layer: it stays shown" onClick={() => choose('locked', 'L')}>Locked</button>
      <button type="button" className={`cad-toggle${mode === 'visible' ? ' on' : ''}`} data-action="layervis-visible" aria-pressed={mode === 'visible'}
        title="A click shows and unlocks the object's whole layer" onClick={() => choose('visible', 'V')}>Visible</button>
    </span>
  );
}

registerCommand({ names: ['LAYERVIS', 'LV', 'LAYERVISIBILITY'], label: 'Layer visibility', start: layerVisibility, options: LayerVisibilityOptions });
