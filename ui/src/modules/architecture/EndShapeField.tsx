/**
 * The shape of a wall's free end (forum topic 396, decision 1280): on a wall type (both ends of its walls) and on each end of a
 * wall (its own, or as its type). The engine builds it in the wall's layers (`WallEndShapes`): straight, wrapped (one face's
 * finish caps the end, decision 862), layers returned (a face's layers turn the end one inside the other), chamfered, bullnose,
 * pointed, cased (a casing of its own material), or a drawn profile (Manage → Profiles, use Wall end). Joined ends are the join's,
 * up to the top of lower walls joined there (decision 1830). The top and the bottom (decision 1831; GitHub #381, decision 4993) are here too:
 * wrapped or with their layers returned, as the ends.
 */

import { useSession } from '../../engine/session';
import { ofClass } from '../../engine/model';
import { LengthField } from '../../shell/cells';

export type EndKind = 'straight' | 'wrap' | 'return' | 'chamfer' | 'bullnose' | 'pointed' | 'cased' | 'custom';

export interface EndShape {
  shape: EndKind;
  face?: 'first' | 'last' | 'both';
  layers?: number;
  size?: number;
  corners?: 'both' | 'first' | 'last';
  radius?: number;
  depth?: number;
  thickness?: number;
  material?: string;
  legs?: number;
  profileId?: string;
  profile?: unknown;
}

export const END_TIP = 'The shape of the wall at a free end (no wall joined there), built in its layers: in 3D, plans, sections and quantities. A joined end is the join\'s up to the top of the walls joined there, and shaped above them when they are lower.';

/** Forum topic 426 (decision 1831), GitHub #381 (decision 4993): a wall's free top shaped as a free end. */
export const TOP_TIP = 'The wall\'s free top (a parapet, a free-standing wall, a panel) shaped as a free end: one face\'s outer layer wrapped over it, or its layers returned one inside the other, keeping the layers\' priorities. Not under a roof, a floor or a wall standing on it.';

/** GitHub #381 (decision 4993): a wall's free bottom shaped as a free end. */
export const BOTTOM_TIP = 'The wall\'s free bottom shaped as a free end: wrapped, or its layers returned. Only where nothing is under it (no floor, no wall), unless On a bearing pad is ticked.';

export const PAD_TIP = 'Shape the bottom whatever the wall stands on (a precast panel on a mortar bed or a bearing pad)';

export type TopWrap = 'none' | 'first' | 'last';

/** A stored `wrapTop` read back, else null (none set). */
export function topWrapOf(v: unknown): TopWrap | null {
  return v === 'none' || v === 'first' || v === 'last' ? v : null;
}

/** GitHub #381 (decision 4993): a top's or a bottom's shape, as the free ends' wrap and return; `free`: a bottom shaped on a support. */
export interface EdgeShape {
  shape: 'straight' | 'wrap' | 'return';
  face?: 'first' | 'last' | 'both';
  layers?: number;
  free?: boolean;
}

/** A stored `topShape` or `bottomShape` read back, else null (none set). */
export function edgeShapeOf(v: unknown): EdgeShape | null {
  if (!v || typeof v !== 'object') return null;
  const s = (v as { shape?: unknown }).shape;
  return s === 'straight' || s === 'wrap' || s === 'return' ? (v as EdgeShape) : null;
}

/** A wall's or a type's own top: its `topShape`, else its `wrapTop` as a wrap of that face, else null. */
export function topShapeOf(props: Record<string, unknown> | undefined): EdgeShape | null {
  if (!props) return null;
  const own = edgeShapeOf(props.topShape);
  if (own) return own;
  const w = topWrapOf(props.wrapTop);
  return w === 'none' ? { shape: 'straight' } : w ? { shape: 'wrap', face: w } : null;
}

/** A wall's or a type's own bottom: its `bottomShape`, else null. */
export const bottomShapeOf = (props: Record<string, unknown> | undefined): EdgeShape | null => (props ? edgeShapeOf(props.bottomShape) : null);

const EDGE_KINDS: { id: EdgeShape['shape']; label: string; tip: string }[] = [
  { id: 'straight', label: 'Straight', tip: 'Each layer runs to the edge, as IFC lays it.' },
  { id: 'wrap', label: 'Wrapped', tip: 'The outer layer of one face caps the edge; the other layers stop its thickness short.' },
  { id: 'return', label: 'Layers returned', tip: 'The layers of one face turn the edge one inside the other, the outermost over all.' },
];

/**
 * A wall's top or bottom shape (GitHub #381): straight, wrapped or layers returned, the face (or both), the number of layers, and
 * for a bottom whether it is shaped on a support. `inherit` adds "As its type" (the value null), for a wall's own.
 */
export function EdgeShapeField({ value, onChange, inherit, disabled, bottom, testId }: {
  value: EdgeShape | null; onChange: (v: EdgeShape | null) => void; inherit?: boolean; disabled?: boolean; bottom?: boolean; testId: string;
}) {
  const v = value;
  const set = (patch: Partial<EdgeShape>) => { if (v) onChange({ ...v, ...patch }); };
  const tip = EDGE_KINDS.find((k) => k.id === v?.shape)?.tip ?? (bottom ? BOTTOM_TIP : TOP_TIP);
  return (
    <span className="row" style={{ gap: 4, flexWrap: 'wrap' }}>
      <select data-testid={testId} title={tip} value={v?.shape ?? (inherit ? '' : 'straight')} disabled={disabled}
        onChange={(e) => onChange(e.target.value === '' ? null : e.target.value === 'straight' ? { shape: 'straight' } : { shape: e.target.value as EdgeShape['shape'], face: v?.face ?? 'first', ...(v?.free && { free: true }) })}>
        {inherit && <option value="">As its type</option>}
        {EDGE_KINDS.map((k) => <option key={k.id} value={k.id} title={k.tip}>{k.label}</option>)}
      </select>
      {v && v.shape !== 'straight' && (
        <select data-testid={`${testId}-face`} title="Which face's layers turn the edge" value={v.face ?? 'first'} disabled={disabled} onChange={(e) => set({ face: e.target.value as 'first' | 'last' | 'both' })}>
          <option value="first">Layer 1's face (R)</option>
          <option value="last">Last layer's face (L)</option>
          <option value="both" title={BOTH_TIP}>Both faces</option>
        </select>
      )}
      {v?.shape === 'return' && (
        <input type="number" min={1} step={1} style={{ width: 52 }} data-testid={`${testId}-layers`} title="How many layers of the face turn (empty: every one up to the core; a number may take the core in). A turned layer ranked as a core stops at the first layer ranked as high or higher" placeholder="all"
          value={v.layers ?? ''} disabled={disabled} onChange={(e) => set({ layers: e.target.value === '' ? undefined : Math.max(1, Math.round(Number(e.target.value))) })} />
      )}
      {bottom && v && v.shape !== 'straight' && (
        <label className="row" style={{ gap: 2 }} title={PAD_TIP}>
          <input type="checkbox" data-testid={`${testId}-free`} checked={v.free === true} disabled={disabled} onChange={(e) => onChange({ ...v, free: e.target.checked || undefined })} />
          On a bearing pad
        </label>
      )}
    </span>
  );
}

/** GitHub #333 (decision 4740): both faces' layers turn the end. */
export const BOTH_TIP = 'Each face\'s layers turn the end, one inside the other, and meet the other face\'s on the middle line, so a render and an insulation on both faces close round the core. Layers marked Wraps in the wall type turn, else every layer up to the core (Layers returned) or the outer one (Wrapped)';

export const KINDS: { id: EndKind; label: string; tip: string }[] = [
  { id: 'straight', label: 'Straight', tip: 'Each layer shows its own end, as IFC lays it.' },
  { id: 'wrap', label: 'Wrapped', tip: 'The outer layer of one face caps the end; the other layers stop its thickness short.' },
  { id: 'return', label: 'Layers returned', tip: 'The layers of one face turn the end one inside the other, the outermost over all.' },
  { id: 'chamfer', label: 'Chamfered', tip: 'A corner, or both, cut at 45°; each layer is cut by the chamfer.' },
  { id: 'bullnose', label: 'Bullnose', tip: 'A corner, or both, rounded; empty radius: the whole end rounded. Square ends only.' },
  { id: 'pointed', label: 'Pointed', tip: 'The end comes to a point on its middle line; empty depth: 45°.' },
  { id: 'cased', label: 'Cased', tip: 'A casing across the end in a material of its own, with legs over both faces when given; the layers stop its thickness short.' },
  { id: 'custom', label: 'Custom profile', tip: 'A profile drawn for wall ends (Manage → Profiles, use Wall end): the end in plan, its top edge on the end, its left side layer 1\'s face.' },
];

/** A stored value read back: a shape, else null (none set). */
export function endShapeOf(v: unknown): EndShape | null {
  if (!v || typeof v !== 'object') return null;
  const s = (v as { shape?: unknown }).shape;
  return KINDS.some((k) => k.id === s) ? (v as EndShape) : null;
}

/** A wall's own shape at one end: its `endShapes`, else its own `wrapEnds` as a wrapped end, else null (as its type). */
export function wallEndOf(props: Record<string, unknown>, end: 'start' | 'end'): EndShape | null {
  const own = endShapeOf((props.endShapes as Record<string, unknown> | undefined)?.[end]);
  if (own) return own;
  const w = props.wrapEnds;
  if (w === 'none') return { shape: 'straight' };
  if (w === 'first' || w === 'last') return { shape: 'wrap', face: w };
  return null;
}

/** A wall type's shape: its `endShape`, else its `wrapEnds` as a wrapped end, else null (straight). */
export function typeEndOf(props: Record<string, unknown> | undefined): EndShape | null {
  if (!props) return null;
  const own = endShapeOf(props.endShape);
  if (own) return own;
  const w = props.wrapEnds;
  return w === 'first' || w === 'last' ? { shape: 'wrap', face: w } : null;
}

const DEFAULTS: Partial<Record<EndKind, Partial<EndShape>>> = {
  wrap: { face: 'first' }, return: { face: 'first' }, chamfer: { size: 0.05, corners: 'both' }, bullnose: { corners: 'both' }, cased: { thickness: 0.02 },
};

/** The project's profiles drawn for wall ends. */
const useEndProfiles = () => {
  const nodes = useSession((s) => s.nodes);
  return [...nodes.values()].filter((p) => p.type === 'LapinProfile' && p.props.use === 'wallEnd');
};

/** The select and the values of the shape chosen: `inherit` adds "As its type" (the value null), for a wall's end. */
export function EndShapeField({ value, onChange, inherit, disabled, testId = 'end-shape' }: {
  value: EndShape | null; onChange: (v: EndShape | null) => void; inherit?: boolean; disabled?: boolean; testId?: string;
}) {
  const profiles = useEndProfiles();
  const materials = ofClass(useSession.getState(), 'IfcMaterial');
  const v = value;
  const set = (patch: Partial<EndShape>) => { if (v) onChange({ ...v, ...patch }); };
  const pick = (kind: string) => {
    if (kind === '') { onChange(null); return; }
    const k = kind as EndKind;
    if (k === 'custom') {
      if (profiles[0]) onChange({ shape: 'custom', profileId: profiles[0].id });
      return;
    }
    onChange({ shape: k, ...(DEFAULTS[k] ?? {}) });
  };
  const kindTip = KINDS.find((k) => k.id === (v?.shape ?? ''))?.tip ?? END_TIP;
  const face = (
    <select data-testid={`${testId}-face`} title="Which face's layers turn the end" value={v?.face ?? 'first'} disabled={disabled} onChange={(e) => set({ face: e.target.value as 'first' | 'last' | 'both' })}>
      <option value="first">Layer 1's face (R)</option>
      <option value="last">Last layer's face (L)</option>
      {/* GitHub #333 (decision 4740): each face's layers turn, nested, and meet the other face's: closed loops round the core. */}
      <option value="both" title={BOTH_TIP}>Both faces</option>
    </select>
  );
  const corners = (
    <select data-testid={`${testId}-corners`} title="Which corners" value={v?.corners ?? 'both'} disabled={disabled} onChange={(e) => set({ corners: e.target.value as 'both' | 'first' | 'last' })}>
      <option value="both">Both corners</option>
      <option value="first">Layer 1's corner (R)</option>
      <option value="last">Last layer's corner (L)</option>
    </select>
  );
  return (
    <span className="row" style={{ gap: 4, flexWrap: 'wrap' }}>
      <select data-testid={testId} title={kindTip} value={v?.shape ?? (inherit ? '' : 'straight')} disabled={disabled} onChange={(e) => pick(e.target.value)}>
        {inherit && <option value="">As its type</option>}
        {KINDS.map((k) => <option key={k.id} value={k.id} title={k.tip} disabled={k.id === 'custom' && profiles.length === 0 && v?.shape !== 'custom'}>{k.label}</option>)}
      </select>
      {v && (v.shape === 'wrap' || v.shape === 'return') && face}
      {v?.shape === 'return' && (
        <input type="number" min={1} step={1} style={{ width: 52 }} data-testid={`${testId}-layers`} title="How many layers of the face turn (empty: every one up to the core; a number may take the core in). A turned layer ranked as a core stops at the first layer ranked as high or higher" placeholder="all"
          value={v.layers ?? ''} disabled={disabled} onChange={(e) => set({ layers: e.target.value === '' ? undefined : Math.max(1, Math.round(Number(e.target.value))) })} />
      )}
      {v?.shape === 'chamfer' && <>
        <LengthField metres={v.size ?? 0.05} min={1e-3} testId={`${testId}-size`} title="The chamfer's size, along the face and across the end" readOnly={disabled} onCommit={(m) => { if (m != null) set({ size: m }); }} />
        {corners}
      </>}
      {v?.shape === 'bullnose' && <>
        <LengthField metres={v.radius ?? null} min={1e-3} blank placeholder="half" testId={`${testId}-radius`} title="The radius (empty: half the wall's thickness, the whole end rounded)" readOnly={disabled}
          onCommit={(m) => onChange({ ...v, radius: m ?? undefined })} />
        {corners}
      </>}
      {v?.shape === 'pointed' && (
        <LengthField metres={v.depth ?? null} min={1e-3} blank placeholder="45°" testId={`${testId}-depth`} title="How far back from the end the point starts on each face (empty: half the thickness, 45°)" readOnly={disabled}
          onCommit={(m) => onChange({ ...v, depth: m ?? undefined })} />
      )}
      {v?.shape === 'cased' && <>
        <LengthField metres={v.thickness ?? 0.02} min={1e-3} testId={`${testId}-thickness`} title="The casing's thickness" readOnly={disabled} onCommit={(m) => { if (m != null) set({ thickness: m }); }} />
        <select data-testid={`${testId}-material`} title="The casing's material (empty: the outer layer's of layer 1's face)" value={v.material ?? ''} disabled={disabled}
          onChange={(e) => onChange({ ...v, material: e.target.value || undefined })}>
          <option value="">Layer 1's finish</option>
          {materials.map((m) => <option key={m.id} value={m.id} data-no-i18n>{m.name}</option>)}
        </select>
        <LengthField metres={v.legs ?? null} min={0} blank placeholder="no legs" testId={`${testId}-legs`} title="The casing's legs over both faces, from the end (empty: none)" readOnly={disabled}
          onCommit={(m) => onChange({ ...v, legs: m || undefined })} />
      </>}
      {v?.shape === 'custom' && (
        <select data-testid={`${testId}-profile`} title="The profile drawn for wall ends (Manage → Profiles, use Wall end)" value={v.profileId ?? ''} disabled={disabled}
          onChange={(e) => onChange({ shape: 'custom', profileId: e.target.value })}>
          {!v.profileId && <option value="">(its own copy)</option>}
          {profiles.map((p) => <option key={p.id} value={p.id} data-no-i18n>{p.name}</option>)}
        </select>
      )}
    </span>
  );
}
