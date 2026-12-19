/**
 * A wall's taper (docs/plan-wall-lean-taper.md, stage L2; in-app report #191): its thickness at the top, the face that stays
 * plumb and the layer that takes the change. On a wall (its own; empty: its type's; several selected walls at once, through
 * element.update) and on a wall type (its walls' default). The engine builds it (`WallTaper`): the other layers keep their
 * thickness and follow their face, the joins follow the faces' planes.
 * Its thickness along its length (forum topic 336, decision 1480): its thickness at its end, on the wall only (`WallWedge`); the
 * same face and layer fields say which face stays as drawn (or both by half) and which layer takes the change.
 */

import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { LengthField } from '../../shell/cells';
import { sameKind } from '../../shell/params';
import { lengthText } from '../../engine/unitsStore';

export const TAPER_TIP = 'The wall\'s thickness at its top: it tapers from its base to it, one face plumb and the other leaning (a retaining or foundation wall). Empty: its type\'s, else the same as at the base. Not yet for curved walls, walls rising to a roof or with a top profile, wrapped ends or layer extents; a tapered wall does not lean as well.';
export const PLUMB_TIP = 'The face that stays vertical when the wall tapers: the first layer\'s (its right as drawn, usually the exterior) or the last layer\'s. The other face leans.';
export const TAPER_LAYER_TIP = 'The layer that takes the whole change of thickness: the core unless you choose another. Every other layer keeps its thickness and follows its face.';

export const WEDGE_TIP = 'The wall\'s thickness at its end: it tapers from its start to it, its faces vertical (an old masonry wall whose faces are not parallel, a trapezoid wall). Empty: the same as at its start. Not yet for curved walls, or with a lean or a thickness at top.';
export const FACE_ALONG_TIP = 'The face that stays straight as drawn when the wall\'s thickness varies along it: the first layer\'s (its right as drawn), the last layer\'s, or both faces by half (the axis stays on the core\'s middle). Empty: the side its kept reference line is on (the exterior when it keeps none).';

export type PlumbFace = 'first' | 'last' | 'centre';

/** The three fields as a type's dialog keeps them. */
export interface TaperValues { thicknessTop: number | null; plumbFace: PlumbFace | null; taperLayer: number | null }

export const NO_TAPER: TaperValues = { thicknessTop: null, plumbFace: null, taperLayer: null };

const faceOf = (v: unknown): PlumbFace | null => (v === 'first' || v === 'last' || v === 'centre' ? v : null);

export const taperValues = (props: Record<string, unknown>): TaperValues => ({
  thicknessTop: typeof props.thicknessTop === 'number' ? props.thicknessTop : null,
  plumbFace: faceOf(props.plumbFace),
  taperLayer: typeof props.taperLayer === 'number' ? props.taperLayer : null,
});

/** `kept`: the wall keeps a reference line, which the face along it follows when none is chosen (else its exterior, layer 1's face). */
export function FaceSelect({ value, onChange, inherit, disabled, varies, along, kept }: { value: PlumbFace | null; onChange: (v: PlumbFace | null) => void; inherit?: boolean; disabled?: boolean; varies?: boolean; along?: boolean; kept?: boolean }) {
  return (
    <select className="cell" data-testid="wall-plumb-face" title={along ? FACE_ALONG_TIP : PLUMB_TIP} value={varies ? '~' : value ?? (inherit ? '' : 'first')} disabled={disabled}
      onChange={(e) => onChange(e.target.value === '' ? null : (e.target.value as PlumbFace))}>
      {varies && <option value="~" disabled>varies</option>}
      {inherit && <option value="">{along ? (kept ? 'As its reference line' : 'Default') : 'As its type'}</option>}
      <option value="first">Layer 1's face (R)</option>
      <option value="last">Last layer's face (L)</option>
      {(along || value === 'centre') && <option value="centre">Both faces by half</option>}
    </select>
  );
}

/** The layer that tapers: the core (empty), or one of the layers by its place from the first. */
export function LayerSelect({ value, onChange, layers, inherit, disabled, varies }: { value: number | null; onChange: (v: number | null) => void; layers: string[]; inherit?: boolean; disabled?: boolean; varies?: boolean }) {
  return (
    <select className="cell" data-testid="wall-taper-layer" title={TAPER_LAYER_TIP} value={varies ? '~' : value == null ? '' : String(value)} disabled={disabled}
      onChange={(e) => onChange(e.target.value === '' ? null : Number(e.target.value))}>
      {varies && <option value="~" disabled>varies</option>}
      <option value="">{inherit ? 'As its type' : 'Core'}</option>
      {layers.map((name, i) => <option key={i} value={String(i)}>{`${i + 1}. ${name}`}</option>)}
      {value != null && value >= layers.length && <option value={String(value)}>{`${value + 1}`}</option>}
    </select>
  );
}

/** The wall type dialog's fields: its walls' thickness at the top, the face that stays plumb, the layer that tapers. */
export function TypeTaperFields({ value, onChange, layers }: { value: TaperValues; onChange: (v: TaperValues) => void; layers: string[] }) {
  return (
    <>
      <label className="field-line"><span className="eyebrow" title={TAPER_TIP}>Thickness at top</span>
        <LengthField metres={value.thicknessTop} min={0.01} max={10} blank testId="type-thickness-top" title={TAPER_TIP}
          onCommit={(m) => onChange({ ...value, thicknessTop: m })} />
      </label>
      {value.thicknessTop != null && (
        <>
          <label className="field-line"><span className="eyebrow" title={PLUMB_TIP}>Face that stays plumb</span><FaceSelect value={value.plumbFace} onChange={(plumbFace) => onChange({ ...value, plumbFace })} /></label>
          <label className="field-line"><span className="eyebrow" title={TAPER_LAYER_TIP}>Layer that tapers</span><LayerSelect value={value.taperLayer} layers={layers} onChange={(taperLayer) => onChange({ ...value, taperLayer })} /></label>
        </>
      )}
    </>
  );
}

/** A wall's own taper in its inspector: several selected walls take the same value (one step); empty gives each its type's. */
export function WallTaperFields({ node, type, layers }: { node: NodeDto; type: NodeDto | null | undefined; layers: string[] }) {
  const nodes = useSession((s) => s.nodes);
  const ids = sameKind(node);
  const all = ids.map((id) => nodes.get(id)?.props ?? {});
  const shared = (key: string) => all.every((p) => JSON.stringify(p[key] ?? null) === JSON.stringify(node.props[key] ?? null));
  const set = (attrs: Record<string, unknown>) => void execute('element.update', { ids, attrs });
  const own = taperValues(node.props);
  const typed = taperValues(type?.props ?? {});
  const effective = own.thicknessTop ?? typed.thicknessTop;
  const thicknessEnd = typeof node.props.thicknessEnd === 'number' ? node.props.thicknessEnd : null;
  const along = thicknessEnd != null && effective == null;
  const disabled = !node.editable;
  return (
    <>
      <dt title={TAPER_TIP}>Thickness at top</dt>
      <dd>
        <LengthField metres={shared('thicknessTop') ? own.thicknessTop : null} min={0.01} max={10} blank testId="wall-thickness-top" readOnly={disabled} title={TAPER_TIP}
          placeholder={!shared('thicknessTop') ? 'varies' : typed.thicknessTop != null ? lengthText(typed.thicknessTop) : undefined}
          onCommit={(m) => set({ thicknessTop: m })} />
      </dd>
      <dt title={WEDGE_TIP}>Thickness at end</dt>
      <dd>
        <LengthField metres={shared('thicknessEnd') ? thicknessEnd : null} min={0.01} max={10} blank testId="wall-thickness-end" readOnly={disabled} title={WEDGE_TIP}
          placeholder={!shared('thicknessEnd') ? 'varies' : undefined}
          onCommit={(m) => set({ thicknessEnd: m })} />
      </dd>
      {(effective != null || thicknessEnd != null || !shared('thicknessTop') || !shared('thicknessEnd')) && (
        <>
          <dt title={along ? FACE_ALONG_TIP : PLUMB_TIP}>{along ? 'Face that stays as drawn' : 'Face that stays plumb'}</dt>
          <dd><FaceSelect inherit along={along} kept={node.props.referenceLine != null && typeof node.props.referenceLine === 'object'} value={own.plumbFace} varies={!shared('plumbFace')} disabled={disabled} onChange={(v) => set({ plumbFace: v })} /></dd>
          <dt title={TAPER_LAYER_TIP}>Layer that tapers</dt>
          <dd><LayerSelect inherit value={own.taperLayer} layers={layers} varies={!shared('taperLayer')} disabled={disabled} onChange={(v) => set({ taperLayer: v })} /></dd>
        </>
      )}
    </>
  );
}
