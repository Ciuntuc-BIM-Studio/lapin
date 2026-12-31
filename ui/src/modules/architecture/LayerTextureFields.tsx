/**
 * A wall layer's texture in 3D (GitHub #265, #266, #245; decision 3935): its projection, where it starts (along the wall from its
 * start, up from the layer's base, as a hatch origin is) and its turn, added to the material's; for every selected wall in one undo
 * step. Empty: the material's. The 3D view and the 3D exports lay it alike (the engine's TextureProjection). While the layer follows
 * the hatch (forum topic 660, decision 5080) its origin is the wall's hatch origin: typed here, it moves the hatch origin too.
 */

import { RotateCcw } from 'lucide-react';
import { execute } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { LengthCell, NumberField } from '../../shell/cells';
import { PROJECTION_LABELS, PROJECTION_TIP, PROJECTIONS } from '../core/textureProjection';
import { partTextureMap, setLayerTextureArgs, withOrigin } from './layerTexture';
import { hatchOriginOf, textureFollowsHatch } from '../core/hatchOrigin';

export const LAYER_TEXTURE_TIP = 'This layer\'s texture on this wall: its projection, where it starts (along the wall from its start, up from the layer\'s base) and its turn, added to the material\'s. Tiles and cladding start whole at the origin';

export function LayerTextureFields({ node, ids, layerKey }: { node: NodeDto; ids: string[]; layerKey: string }) {
  const own = partTextureMap(node, layerKey);
  const send = (fields: Record<string, unknown>) => void execute('element.setTextureMap', setLayerTextureArgs(ids, layerKey, fields));
  const follows = textureFollowsHatch(node, layerKey);
  // A linked layer's origin is the wall's hatch origin (none stored of its own).
  const origin = follows ? hatchOriginOf(node) ?? undefined : own.origin;
  return (
    <dl className="fields" data-testid="layer-texture" title={LAYER_TEXTURE_TIP}>
      <dt title={PROJECTION_TIP}>Texture projection</dt>
      <dd><select data-field="layer-texture-projection" value={own.projection ?? ''} disabled={!node.editable} onChange={(e) => send({ projection: e.target.value || null })}>
        <option value="">Material's</option>
        {PROJECTIONS.map((p) => <option key={p} value={p}>{PROJECTION_LABELS[p]}</option>)}
      </select></dd>
      <dt title="While ticked, this layer's texture starts at the wall's hatch origin, so it lines up with the elevation's hatch; its origin below is the hatch origin">Follows the hatch origin</dt>
      <dd><input type="checkbox" data-field="layer-texture-follows" checked={follows} disabled={!node.editable} onChange={(e) => send({ followHatch: e.target.checked ? null : false })} /></dd>
      <dt>Texture origin, along (u)</dt>
      <dd><span data-field="layer-texture-u"><LengthCell metres={origin?.[0]} placeholder="automatic" onCommit={(v) => send({ origin: withOrigin(origin, 0, v) })} /></span></dd>
      <dt>Texture origin, up (v)</dt>
      <dd><span data-field="layer-texture-v"><LengthCell metres={origin?.[1]} placeholder="automatic" onCommit={(v) => send({ origin: withOrigin(origin, 1, v) })} /></span></dd>
      <dt>Texture rotation</dt>
      <dd>
        <NumberField value={own.rotation ?? null} suffix="°" min={-360} max={360} blank placeholder="0" readOnly={!node.editable} testId="layer-texture-rotation" onCommit={(n) => send({ rotation: n })} />
        {Object.keys(own).length > 0 && (
          <button type="button" className="icon mini" data-action="layer-texture-reset" title="Back to the material's" aria-label="Back to the material's" onClick={() => send({ clear: true })}><RotateCcw size={11} /></button>
        )}
      </dd>
    </dl>
  );
}
