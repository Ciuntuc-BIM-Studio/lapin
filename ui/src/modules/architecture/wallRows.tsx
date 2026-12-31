/**
 * A wall's Properties built from descriptor files (forum topic 571; docs/plan-properties-descriptors.md): the rows that draw
 * its properties, by the names of props/properties.json, placed by props/wall.json. Each row is the field the Wall section had
 * (WallLayers.tsx, WallTop.tsx, WallLeanFields.tsx, WallTaperFields.tsx, WallReferenceField.tsx), with the same engine command
 * and so the same undo step, its test id and its tip; a row draws nothing where the property does not apply (an arc's end
 * shapes). What differs from its type has a dot and a reset to the type's value; what differs from its default, a reset to it.
 */

import { Fragment, useEffect, useState, type ComponentType } from 'react';
import { ArrowRightLeft, Brush, FlipHorizontal2, Mountain } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import { materialColor, materialName, ofClass, typeLayers, typeOf, usageOf, usedLayers, wallLength } from '../../engine/model';
import { MakeTypeButton, NO_TYPE_TIP, OWN_MATERIAL_TIP, OWN_THICKNESS_TIP, OwnMaterialSelect, pickType, pickedType } from './noTypeProps';
import { NO_TYPE } from '../../app/noType';
import type { NodeDto } from '../../engine/protocol';
import { lengthText } from '../../engine/unitsStore';
import { useEngineQuery } from '../../engine/useEngineQuery';
import type { PropertyLayoutDef, PropRowProps } from '../../platform/module';
import { sameKind } from '../../shell/params';
import { LengthField, NumberField } from '../../shell/cells';
import { openTypeDialog } from '../../shell/typeToEdit';
import { PropRow } from '../../shell/props/PropRow';
import { mergeRegistries, registryOf } from '../../shell/props/descriptors';
import roofProperties from './props/roofProperties.json';
import roofLayout from './props/roof.json';
import doorLayout from './props/door.json';
import windowLayout from './props/window.json';
import slabLayout from './props/slab.json';
import { END_ANGLE_MAX, END_ANGLE_TIP, endAngleOf } from './wallEndAngle';
import { ABOVE, StoreyOptions, UNCONNECTED, WALL_TOP_TIP, type WallTopNow } from './WallTop';
import { openWallProfile } from './wallProfileBoard';
import { argsOf, choiceOf, REFERENCE_TIP } from './WallReferenceField';
import { BOTTOM_TIP, END_TIP, EdgeShapeField, EndShapeField, TOP_TIP, bottomShapeOf, topShapeOf, typeEndOf, wallEndOf } from './EndShapeField';
import { batter, CutSelect, FromSelect, LEAN_CUT_TIP, LEAN_FROM_TIP, LEAN_TIP, leanValues } from './WallLeanFields';
import { FACE_ALONG_TIP, FaceSelect, LayerSelect, PLUMB_TIP, TAPER_LAYER_TIP, TAPER_TIP, taperValues, WEDGE_TIP } from './WallTaperFields';
import { WallDataButton } from './JoineryData';
import { FLOOR_TIP, REVERSE_TIP, THICKNESS_TIP, setLength } from './WallLayers';
import { LayerTextureFields, LAYER_TEXTURE_TIP } from './LayerTextureFields';
import { hasPartTextureMap, layerKey } from './layerTexture';
import { ARC_ANGLE_TIP, ARC_RADIUS_TIP, ARC_RISE_TIP, AXIS_LENGTH_TIP, keepsReference, lengthRows, REFERENCE_LENGTH_TIP, referenceLengthField, shownArcAngle, shownArcRadius, shownArcRise, type ReferenceLength } from './wallReferenceLength';
import { keptReference } from '../../viewport/wallReference';
import architectureProperties from './props/properties.json';
import wallLayout from './props/wall.json';

/** What most of a wall's rows read: its type, its layers as its usage lays them, whether it is straight. */
function useWall(node: NodeDto) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  // Of no type (forum chat, Akani 18.12.2026): its own layers, as its usage lays them.
  const layers = type ? typeLayers(model, type.id) : usedLayers(model, node.id);
  const usage = usageOf(model, node.id);
  const straight = !node.props.arc && Array.isArray(node.props.start) && Array.isArray(node.props.end);
  return { nodes, model, type, layers, usage, straight, own: !type && layers.length > 0, total: layers.reduce((s, l) => s + l.thickness, 0) };
}

/** Whether every selected wall has this value as this one does (else the row says "varies"). */
function useShared(node: NodeDto) {
  const nodes = useSession((s) => s.nodes);
  const ids = sameKind(node);
  const all = ids.map((id) => nodes.get(id)?.props ?? {});
  return { ids, shared: (key: string) => all.every((p) => JSON.stringify(p[key] ?? null) === JSON.stringify(node.props[key] ?? null)) };
}

/** The wall's top as the engine works it out (architecture.wallTop), asked again as the model changes. */
function useWallTop(node: NodeDto): WallTopNow | null {
  const nodes = useSession((s) => s.nodes);
  const [now, setNow] = useState<WallTopNow | null>(null);
  useEffect(() => {
    let live = true;
    void query<WallTopNow>('architecture.wallTop', { id: node.id }).then((r) => { if (live) setNow(r); });
    return () => { live = false; };
  }, [node.id, nodes]);
  return now;
}

const topOf = (node: NodeDto): string => (typeof node.props.top === 'string' && node.props.top ? node.props.top : UNCONNECTED);

/** Its length along the reference line it keeps (GitHub #207), asked of the engine only when it keeps one. */
function useAlong(node: NodeDto) {
  const nodes = useSession((s) => s.nodes);
  const kept = keepsReference(node);
  return useEngineQuery<ReferenceLength>(kept ? 'architecture.wallReferenceLength' : null, { id: node.id }, [node.id, kept], [nodes]);
}

// ─── General ────────────────────────────────────────────────────────────────

function TypeRow({ node, name, d }: PropRowProps) {
  const { model, type } = useWall(node);
  const types = ofClass(model, 'IfcWallType');
  return (
    <PropRow d={d} name={name} edit={{ onClick: () => openTypeDialog('wallTypes', type?.id), title: 'Wall types…', action: 'wall-types' }}>
      <span className="row" style={{ gap: 4 }}>
        <select className="cell" data-field="wall-type" value={pickedType(type)} disabled={!node.editable} title={type ? undefined : NO_TYPE_TIP} onChange={(e) => pickType(node, e.target.value, 'architecture.setWallType')}>
          {types.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
          <option value={NO_TYPE}>No type</option>
        </select>
        {!type && <MakeTypeButton node={node} />}
      </span>
    </PropRow>
  );
}

/** Of no type: its core's material, its own (forum chat, Akani 18.12.2026); nothing for a typed wall. */
function OwnMaterialRow({ node, name, d }: PropRowProps) {
  const { own, layers } = useWall(node);
  if (!own) return null;
  return (
    <PropRow d={d} name={name} title={OWN_MATERIAL_TIP}>
      <OwnMaterialSelect node={node} layers={layers} className="cell" />
    </PropRow>
  );
}

/** The type's layers as a strip (right face → left face) and, under it, the list as the Wall section had it. */
function BuildUpRow({ node, name, d }: PropRowProps) {
  const { model, layers, usage, total } = useWall(node);
  // The layer whose texture in 3D is open (GitHub #266, decision 3935), by its key; before the early return, as hooks must be.
  const [textureOf, setTextureOf] = useState<string | null>(null);
  if (layers.length === 0) return null;
  // Layers are listed from the face right of the drawn direction; a flipped wall lays them from the left one.
  const shown = usage?.negative ? [...layers].reverse() : layers;
  return (
    <>
      <PropRow d={d} name={name}>
        <div className="layer-bar props-buildup-bar" title="Right face → left face">
          {/* A layer of no thickness (a membrane, paint) as a thin dark line where it lies. */}
          {shown.map((l, i) => <span key={i} style={l.thickness > 0 ? { flex: l.thickness, background: materialColor(model, l.material) } : { flex: '0 0 2px', background: 'var(--ink)' }} title={materialName(model, l.material)} />)}
        </div>
      </PropRow>
      <div className="layers props-buildup">
        <table>
          <tbody>
            {shown.map((l, i) => {
              const key = layerKey(i, shown.length, !!usage?.negative);
              return (
                <Fragment key={i}>
                  <tr>
                    <td><span className="swatch" style={{ background: materialColor(model, l.material) }} />{l.name ?? materialName(model, l.material)}{l.core && <span className="chip">core</span>}</td>
                    <td className="num">{lengthText(l.thickness)}</td>
                    <td>{node.editable && (
                      <button type="button" className={`icon mini${hasPartTextureMap(node, key) ? ' on' : ''}`} data-action="layer-texture" data-layer={key} title={LAYER_TEXTURE_TIP}
                        aria-label="Texture mapping" aria-pressed={textureOf === key} onClick={() => setTextureOf(textureOf === key ? null : key)}><Brush size={11} /></button>
                    )}</td>
                  </tr>
                  {textureOf === key && <tr><td colSpan={3}><LayerTextureFields node={node} ids={sameKind(node)} layerKey={key} /></td></tr>}
                </Fragment>
              );
            })}
            <tr className="total"><td>Total</td><td className="num">{lengthText(total)}</td><td /></tr>
          </tbody>
        </table>
      </div>
    </>
  );
}

// ─── Geometry ───────────────────────────────────────────────────────────────

/** Its thickness (report #107): its type's build-up; a new one gives it the type with that thickness, made when the project has none. */
function ThicknessRow({ node, name, d, letter }: PropRowProps) {
  const { layers, total, own } = useWall(node);
  const tip = own ? OWN_THICKNESS_TIP : THICKNESS_TIP;
  return (
    <PropRow d={d} name={name} letter={letter} title={tip}>
      {node.editable
        ? <LengthField metres={layers.length ? total : typeof node.props.thickness === 'number' ? node.props.thickness : null} min={1e-3} testId="wall-thickness" title={tip}
            onCommit={(t) => { if (t != null) void execute('architecture.setWallThickness', { ids: sameKind(node), thickness: t }); }} />
        : <span className="num">{lengthText(total)}</span>}
    </PropRow>
  );
}

/** Its height: its own while it is unconnected (the class field), else worked out from the storeys its top goes to. */
function HeightRow({ node, name, d, letter }: PropRowProps) {
  const now = useWallTop(node);
  const nodes = useSession((s) => s.nodes);
  const { ids, shared } = useShared(node);
  const top = topOf(node);
  if (top === UNCONNECTED) {
    const v = typeof node.props.height === 'number' ? node.props.height : null;
    return (
      <PropRow d={d} name={name} letter={letter}>
        <LengthField metres={shared('height') ? v : null} min={0.01} placeholder={shared('height') ? undefined : 'varies'} testId="wall-height" readOnly={!node.editable}
          onCommit={(m) => { if (m != null) void execute('element.update', { ids, attrs: { height: m } }); }} />
      </PropRow>
    );
  }
  const goesTo = now?.storey ? nodes.get(now.storey)?.name : undefined;
  return (
    <PropRow d={d} name={name} letter={letter} title="From its base to its top, worked out from the storeys">
      <span className="num" data-testid="wall-top-height">{now ? lengthText(now.height) : '—'}</span> <span className="muted small">{goesTo ? <>goes up to {goesTo}</> : top === ABOVE ? 'to its storey\'s top' : ''}</span>
    </PropRow>
  );
}

/** Its length (report #107; GitHub #233): along the reference line it keeps when it keeps one, else its axis's. */
function LengthRow({ node, name, d, letter }: PropRowProps) {
  const { straight } = useWall(node);
  const along = useAlong(node);
  const rows = lengthRows(node, along);
  if (rows.length === 'axis') {
    return (
      <PropRow d={d} name={name} letter={letter} title="Its end moves along it">
        {straight && node.editable
          ? <LengthField metres={wallLength(node)} min={1e-3} testId="wall-length" onCommit={(l) => { if (l != null) void setLength(node, l); }} />
          : <span className="num" data-testid="wall-length">{lengthText(wallLength(node))}</span>}
      </PropRow>
    );
  }
  if (!along) return null;
  return (
    <PropRow d={d} name={name} letter={letter} title={REFERENCE_LENGTH_TIP}>
      {referenceLengthField(node, along) === 'edit'
        ? <LengthField metres={along.length} min={1e-3} testId="wall-length" title={REFERENCE_LENGTH_TIP}
            onCommit={(l) => { if (l != null) void execute('architecture.setWallReferenceLength', { id: node.id, length: l }); }} />
        : <span className="num" data-testid="wall-length" title={REFERENCE_LENGTH_TIP}>{lengthText(along.length)}</span>}
    </PropRow>
  );
}

/** The axis's length, apart and read only once Length is the reference line's (GitHub #233). */
function AxisLengthRow({ node, name, d }: PropRowProps) {
  const along = useAlong(node);
  if (!lengthRows(node, along).axisRow) return null;
  return <PropRow d={d} name={name} title={AXIS_LENGTH_TIP}><span className="num" data-testid="wall-axis-length" title={AXIS_LENGTH_TIP}>{lengthText(wallLength(node))}</span></PropRow>;
}

/** The line it keeps besides its axis (forum topic 159, decision 685). */
function ReferenceLineRow({ node, name, d }: PropRowProps) {
  const { model, layers } = useWall(node);
  const r = keptReference(node.props);
  const choice = choiceOf(node.props);
  const offset = r?.kind === 'offset' ? r.offset ?? 0 : 0;
  const set = (args: Record<string, unknown>) => void execute('architecture.setWallReference', { ids: sameKind(node), ...args });
  const nameOf = (i: number) => layers[i].name ?? materialName(model, layers[i].material);
  // The faces between layers, counted from the exterior (the type's first layer): 0 its outer face, n its inner one.
  const faces = layers.length > 1 ? layers.slice(0, -1).map((_, i) => ({ i: i + 1, label: `${nameOf(i)} | ${nameOf(i + 1)}` })) : [];
  return (
    <PropRow d={d} name={name} title={REFERENCE_TIP} differs={choice !== 'coreCentre'} onReset={() => set(argsOf('coreCentre', 0))}>
      <select className="cell" value={choice} disabled={!node.editable} data-testid="wall-reference" title={REFERENCE_TIP} onChange={(e) => set(argsOf(e.target.value, offset))}>
        <option value="coreCentre">Core centre (the axis)</option>
        <option value="coreExterior">Core, exterior face</option>
        <option value="coreInterior">Core, interior face</option>
        <option value="exteriorFace">Exterior face</option>
        <option value="interiorFace">Interior face</option>
        {faces.map((f) => <option key={f.i} value={`layer:${f.i}`}>{`Layer face: ${f.label}`}</option>)}
        <option value="offset">Offset from the core centre</option>
      </select>
    </PropRow>
  );
}

function ReferenceOffsetRow({ node, name, d }: PropRowProps) {
  const r = keptReference(node.props);
  if (choiceOf(node.props) !== 'offset') return null;
  const offset = r?.kind === 'offset' ? r.offset ?? 0 : 0;
  return (
    <PropRow d={d} name={name} title="Positive to the left of the wall's direction, negative to the right (its exterior)">
      <LengthField metres={offset} testId="wall-reference-offset" readOnly={!node.editable}
        onCommit={(m) => { if (m != null) void execute('architecture.setWallReference', { ids: sameKind(node), kind: 'offset', offset: m }); }} />
    </PropRow>
  );
}

/** Its arc rise (GitHub #233), off the reference line it keeps (its ends kept), else off its axis; several walls at once. */
function ArcRiseRow({ node, name, d }: PropRowProps) {
  const rise = shownArcRise(node);
  const set = (v: number) => void execute('architecture.setWallArcRise', { ids: sameKind(node), rise: v });
  return (
    <PropRow d={d} name={name} title={ARC_RISE_TIP} differs={node.editable && rise !== 0} onReset={() => set(0)}>
      <LengthField metres={rise} readOnly={!node.editable} testId="wall-arc-rise" title={ARC_RISE_TIP} onCommit={(v) => set(v ?? 0)} />
    </PropRow>
  );
}

/** Its arc radius (GitHub #387), at the reference line it keeps (else its axis): typed, the centre and the angle stay. A curved wall's only. */
function ArcRadiusRow({ node, name, d }: PropRowProps) {
  const radius = shownArcRadius(node);
  if (radius == null) return null;
  return (
    <PropRow d={d} name={name} title={ARC_RADIUS_TIP}>
      <LengthField metres={radius} min={1e-3} readOnly={!node.editable} testId="wall-arc-radius" title={ARC_RADIUS_TIP}
        onCommit={(v) => { if (v != null) void execute('architecture.setWallArcRadius', { ids: sameKind(node), radius: v }); }} />
    </PropRow>
  );
}

/** Its arc angle (GitHub #387), degrees: typed, the centre and the radius stay, its end (else its start) moves along the circle. */
function ArcAngleRow({ node, name, d }: PropRowProps) {
  const angle = shownArcAngle(node);
  if (angle == null) return null;
  return (
    <PropRow d={d} name={name} title={ARC_ANGLE_TIP}>
      <NumberField value={Math.round(angle * 1e6) / 1e6} suffix="°" min={0.01} max={359.99} testId="wall-arc-angle" readOnly={!node.editable} title={ARC_ANGLE_TIP}
        onCommit={(v) => { if (v != null) void execute('architecture.setWallArcAngle', { ids: sameKind(node), angle: v }); }} />
    </PropRow>
  );
}

/** Its lean (in-app report #191): its own, else its type's (greyed); several walls at once. A straight wall's only. */
function LeanRow({ node, name, d }: PropRowProps) {
  const { type, straight } = useWall(node);
  const { ids, shared } = useShared(node);
  if (!straight) return null;
  const own = leanValues(node.props);
  const typed = leanValues(type?.props ?? {});
  const effective = own.lean ?? typed.lean;
  const set = (attrs: Record<string, unknown>) => void execute('element.update', { ids, attrs });
  return (
    <PropRow d={d} name={name} title={LEAN_TIP} differs={shared('lean') && own.lean != null} onReset={() => set({ lean: null })}>
      <NumberField value={shared('lean') ? own.lean : null} suffix="°" min={-60} max={60} blank testId="wall-lean" readOnly={!node.editable} title={LEAN_TIP}
        placeholder={!shared('lean') ? 'varies' : typed.lean != null ? `${typed.lean}` : '0'} onCommit={(n) => set({ lean: n })} />
      {effective != null && shared('lean') && <span className="muted">{batter(effective)}</span>}
    </PropRow>
  );
}

/** Lean from and the openings in a leaning wall: shown once it leans (or the selection differs). */
function leaning(node: NodeDto, type: NodeDto | null | undefined, shared: (k: string) => boolean): boolean {
  return (leanValues(node.props).lean ?? leanValues(type?.props ?? {}).lean) != null || !shared('lean');
}

function LeanFromRow({ node, name, d }: PropRowProps) {
  const { type, straight } = useWall(node);
  const { ids, shared } = useShared(node);
  if (!straight || !leaning(node, type, shared)) return null;
  const own = leanValues(node.props);
  return (
    <PropRow d={d} name={name} title={LEAN_FROM_TIP} differs={shared('leanFrom') && own.leanFrom != null} onReset={() => void execute('element.update', { ids, attrs: { leanFrom: null } })}>
      <FromSelect inherit value={own.leanFrom} varies={!shared('leanFrom')} disabled={!node.editable} onChange={(v) => void execute('element.update', { ids, attrs: { leanFrom: v } })} />
    </PropRow>
  );
}

function LeanOpeningsRow({ node, name, d }: PropRowProps) {
  const { type, straight } = useWall(node);
  const { ids, shared } = useShared(node);
  if (!straight || !leaning(node, type, shared)) return null;
  const own = leanValues(node.props);
  return (
    <PropRow d={d} name={name} title={LEAN_CUT_TIP} differs={shared('openingCut') && own.openingCut != null} onReset={() => void execute('element.update', { ids, attrs: { openingCut: null } })}>
      <CutSelect inherit value={own.openingCut} varies={!shared('openingCut')} disabled={!node.editable} onChange={(v) => void execute('element.update', { ids, attrs: { openingCut: v } })} />
    </PropRow>
  );
}

/** Its top drawn in elevation (decision 372): a row that opens the profile's board. */
function ProfileRow({ node, name, d }: PropRowProps) {
  if (!node.editable || node.props.arc) return null;
  return (
    <PropRow d={d} name={name} title="Its top drawn in elevation: a gable, a slope, steps (decision 372)">
      <button type="button" className="btn small" data-action="wall-profile" onClick={() => void openWallProfile(node.id)}><Mountain size={13} />Profile…</button>
    </PropRow>
  );
}

function LayersRunRow({ node, name, d }: PropRowProps) {
  const { usage } = useWall(node);
  return <PropRow d={d} name={name}><span>{usage ? (usage.negative ? 'flipped' : 'as drawn') : '—'}</span></PropRow>;
}

// ─── Location ───────────────────────────────────────────────────────────────

/** Where it goes up to (the forum's topic #45): the storey above, a storey, or a height of its own. */
function TopRow({ node, name, d }: PropRowProps) {
  const now = useWallTop(node);
  const top = topOf(node);
  const set = (args: Record<string, unknown>) => void execute('architecture.setWallTop', { ids: sameKind(node), ...args });
  return (
    <>
      <PropRow d={d} name={name} title={WALL_TOP_TIP}>
        <select className="cell" data-testid="wall-top" value={top} disabled={!node.editable} title={WALL_TOP_TIP} onChange={(e) => set({ top: e.target.value === UNCONNECTED ? null : e.target.value })}>
          <option value={ABOVE}>Storey above</option>
          <StoreyOptions />
          <option value={UNCONNECTED}>Unconnected height</option>
        </select>
      </PropRow>
      {now?.problem && <p className="error-text small props-row-note">{now.problem}</p>}
    </>
  );
}

function TopOffsetRow({ node, name, d, letter }: PropRowProps) {
  if (topOf(node) === UNCONNECTED) return null;
  const offset = typeof node.props.topOffset === 'number' ? node.props.topOffset : 0;
  const set = (m: number) => void execute('architecture.setWallTop', { ids: sameKind(node), topOffset: m });
  return (
    <PropRow d={d} name={name} letter={letter} title="Added to the level the top goes to (negative: below it, under a floor's structure)" differs={offset !== 0} onReset={() => set(0)}>
      <LengthField metres={offset} testId="wall-top-offset" onCommit={(m) => set(m ?? 0)} />
    </PropRow>
  );
}

/** Forum topic 192: the finished floor over the wall's base, which a sill measured from it starts at; empty: its type's. */
function FinishedFloorRow({ node, name, d }: PropRowProps) {
  const { type } = useWall(node);
  const own = typeof node.props.finishedFloor === 'number' ? node.props.finishedFloor : null;
  const set = (m: number | null) => void execute('architecture.updateWall', { id: node.id, finishedFloor: m });
  return (
    <PropRow d={d} name={name} title={FLOOR_TIP} differs={own != null} onReset={() => set(null)}>
      <LengthField metres={own} min={0} max={1} blank testId="wall-finished-floor" readOnly={!node.editable}
        placeholder={typeof type?.props.finishedFloor === 'number' ? lengthText(type.props.finishedFloor) : undefined} title={FLOOR_TIP} onCommit={set} />
    </PropRow>
  );
}

// ─── Ends ───────────────────────────────────────────────────────────────────

/** Forum topic 396 (decision 1280): the shape of a free end; empty: its type's. A straight wall's only. */
function endShapeRow(end: 'start' | 'end'): ComponentType<PropRowProps> {
  return function EndShapeRow({ node, name, d }: PropRowProps) {
    const { type, straight } = useWall(node);
    if (!straight) return null;
    const own = wallEndOf(node.props, end);
    const set = (v: unknown) => void execute('architecture.setWallEndShape', { ids: sameKind(node), end, shape: v });
    const differs = own != null && JSON.stringify(own) !== JSON.stringify(typeEndOf(type?.props) ?? { shape: 'straight' });
    return (
      <PropRow d={d} name={name} title={END_TIP} differs={differs} onReset={() => set(null)}>
        <EndShapeField inherit testId={`wall-end-${end}`} value={own} disabled={!node.editable} onChange={set} />
      </PropRow>
    );
  };
}

/** In-app report #307 (decision 3340): the end bevelled in plan, degrees from square; its grip in plan drags it. */
function endAngleRow(end: 'start' | 'end'): ComponentType<PropRowProps> {
  return function EndAngleRow({ node, name, d }: PropRowProps) {
    const { straight } = useWall(node);
    if (!straight) return null;
    const angle = endAngleOf(node.props, end);
    const set = (n: number) => void execute('architecture.setWallEndAngle', { ids: sameKind(node), end, angle: n });
    return (
      <PropRow d={d} name={name} title={END_ANGLE_TIP} differs={!!angle} onReset={() => set(0)}>
        <NumberField value={angle || null} suffix="°" min={-END_ANGLE_MAX} max={END_ANGLE_MAX} blank placeholder="0" readOnly={!node.editable}
          testId={`wall-end-angle-${end}`} title={END_ANGLE_TIP} onCommit={(n) => set(n ?? 0)} />
      </PropRow>
    );
  };
}

/**
 * Forum topic 426 (decision 1831), GitHub #381 (decision 4993): its free top or bottom wrapped or with its layers returned; empty:
 * its type's. A straight wall's only.
 */
function edgeRow(bottom: boolean): ComponentType<PropRowProps> {
  return function EdgeRow({ node, name, d }: PropRowProps) {
    const { straight } = useWall(node);
    if (!straight) return null;
    const own = bottom ? bottomShapeOf(node.props) : topShapeOf(node.props);
    const set = (v: unknown) => void execute('architecture.updateWall', { id: node.id, [bottom ? 'bottomShape' : 'topShape']: v });
    return (
      <PropRow d={d} name={name} title={bottom ? BOTTOM_TIP : TOP_TIP} differs={own != null} onReset={() => set(null)}>
        <EdgeShapeField inherit bottom={bottom} testId={bottom ? 'wall-wrap-bottom' : 'wall-wrap-top'} value={own} disabled={!node.editable} onChange={set} />
      </PropRow>
    );
  };
}

// ─── Construction: the taper (plan-wall-lean-taper L2) and the thickness along it (forum topic 336) ────

function useTaper(node: NodeDto) {
  const { model, type, layers, straight } = useWall(node);
  const { ids, shared } = useShared(node);
  const own = taperValues(node.props);
  const typed = taperValues(type?.props ?? {});
  const effective = own.thicknessTop ?? typed.thicknessTop;
  const thicknessEnd = typeof node.props.thicknessEnd === 'number' ? node.props.thicknessEnd : null;
  const along = thicknessEnd != null && effective == null;
  const tapered = effective != null || thicknessEnd != null || !shared('thicknessTop') || !shared('thicknessEnd');
  const set = (attrs: Record<string, unknown>) => void execute('element.update', { ids, attrs });
  return { model, layers, straight, shared, own, typed, thicknessEnd, along, tapered, set };
}

function ThicknessTopRow({ node, name, d }: PropRowProps) {
  const t = useTaper(node);
  if (!t.straight) return null;
  return (
    <PropRow d={d} name={name} title={TAPER_TIP} differs={t.shared('thicknessTop') && t.own.thicknessTop != null} onReset={() => t.set({ thicknessTop: null })}>
      <LengthField metres={t.shared('thicknessTop') ? t.own.thicknessTop : null} min={0.01} max={10} blank testId="wall-thickness-top" readOnly={!node.editable} title={TAPER_TIP}
        placeholder={!t.shared('thicknessTop') ? 'varies' : t.typed.thicknessTop != null ? lengthText(t.typed.thicknessTop) : undefined}
        onCommit={(m) => t.set({ thicknessTop: m })} />
    </PropRow>
  );
}

function ThicknessEndRow({ node, name, d }: PropRowProps) {
  const t = useTaper(node);
  if (!t.straight) return null;
  return (
    <PropRow d={d} name={name} title={WEDGE_TIP} differs={t.shared('thicknessEnd') && t.thicknessEnd != null} onReset={() => t.set({ thicknessEnd: null })}>
      <LengthField metres={t.shared('thicknessEnd') ? t.thicknessEnd : null} min={0.01} max={10} blank testId="wall-thickness-end" readOnly={!node.editable} title={WEDGE_TIP}
        placeholder={!t.shared('thicknessEnd') ? 'varies' : undefined} onCommit={(m) => t.set({ thicknessEnd: m })} />
    </PropRow>
  );
}

function TaperFaceRow({ node, name, d }: PropRowProps) {
  const t = useTaper(node);
  if (!t.straight || !t.tapered) return null;
  return (
    <PropRow d={d} name={name} label={t.along ? 'Face that stays as drawn' : undefined} title={t.along ? FACE_ALONG_TIP : PLUMB_TIP}
      differs={t.shared('plumbFace') && t.own.plumbFace != null} onReset={() => t.set({ plumbFace: null })}>
      <FaceSelect inherit along={t.along} kept={node.props.referenceLine != null && typeof node.props.referenceLine === 'object'} value={t.own.plumbFace} varies={!t.shared('plumbFace')}
        disabled={!node.editable} onChange={(v) => t.set({ plumbFace: v })} />
    </PropRow>
  );
}

function TaperLayerRow({ node, name, d }: PropRowProps) {
  const t = useTaper(node);
  if (!t.straight || !t.tapered) return null;
  return (
    <PropRow d={d} name={name} title={TAPER_LAYER_TIP} differs={t.shared('taperLayer') && t.own.taperLayer != null} onReset={() => t.set({ taperLayer: null })}>
      <LayerSelect inherit value={t.own.taperLayer} layers={t.layers.map((l) => l.name ?? materialName(t.model, l.material))} varies={!t.shared('taperLayer')}
        disabled={!node.editable} onChange={(v) => t.set({ taperLayer: v })} />
    </PropRow>
  );
}

// ─── Data ───────────────────────────────────────────────────────────────────

/** Forum topic 411 (decision 1670): U-value, Rw, fire rating, vapour control; the selected walls' own over their type's. */
function AssemblyDataRow({ node, name, d }: PropRowProps) {
  const { type } = useWall(node);
  if (!node.editable) return null;
  return <PropRow d={d} name={name}><WallDataButton ids={sameKind(node)} typeNode={type ?? null} own={node} /></PropRow>;
}

/** Flip and Reverse: tools, not properties (the proposal's rule 9), at the top of its Model tab. */
function WallTools({ node }: { node: NodeDto }) {
  if (!node.editable) return null;
  return (
    <>
      <button type="button" className="btn small" title="Swap the wall's faces (its ends stay)" onClick={() => void execute('architecture.flipWall', { ids: sameKind(node) })}>
        <FlipHorizontal2 size={13} />Flip
      </button>
      {/* Forum topic 366 (decision 1075): exterior and interior swapped, the wall staying where it is (AutoCAD Architecture's Wall Reverse). */}
      <button type="button" className="btn small" data-action="wall-reverse" title={REVERSE_TIP} onClick={() => void execute('architecture.reverseWall', { ids: sameKind(node) })}>
        <ArrowRightLeft size={13} />Reverse direction
      </button>
    </>
  );
}

/** The architecture module's properties (props/properties.json). */
export const ARCHITECTURE_PROPERTIES = mergeRegistries(registryOf(architectureProperties), registryOf(roofProperties));

/** The wall's panel: its layout, its rows, its tools; its Wall section (WallLayers) is what the rows stand in for. */
export const WALL_PROPERTIES: PropertyLayoutDef = {
  classes: ['IfcWall'],
  layout: wallLayout,
  // Its Wall section, and the core's Layer section (its row is Basic › General's).
  replaces: ['wall', 'layer'],
  tools: WallTools,
  rows: {
    type: TypeRow, buildUp: BuildUpRow, ownMaterial: OwnMaterialRow,
    thickness: ThicknessRow, height: HeightRow, length: LengthRow, axisLength: AxisLengthRow, referenceLine: ReferenceLineRow, referenceOffset: ReferenceOffsetRow,
    arcRise: ArcRiseRow, arcRadius: ArcRadiusRow, arcAngle: ArcAngleRow, lean: LeanRow, leanFrom: LeanFromRow, leanOpenings: LeanOpeningsRow, profile: ProfileRow, layersRun: LayersRunRow,
    top: TopRow, topOffset: TopOffsetRow, finishedFloor: FinishedFloorRow,
    startShape: endShapeRow('start'), startAngle: endAngleRow('start'), endShape: endShapeRow('end'), endAngle: endAngleRow('end'), wrapTop: edgeRow(false), wrapBottom: edgeRow(true),
    thicknessTop: ThicknessTopRow, thicknessEnd: ThicknessEndRow, taperFace: TaperFaceRow, taperLayer: TaperLayerRow,
    assemblyData: AssemblyDataRow,
  },
};

/** For a test: the names the wall's rows draw. */
export const WALL_ROW_NAMES: readonly string[] = Object.keys(WALL_PROPERTIES.rows);


/**
 * The door, window, roof and floor panels (forum topic 571, step 4): the same Basic (General, Geometry, Location) as the wall's,
 * the class's own under Advanced. Their rows are the shell's (layer, storey, offset, pinned, linked to) and the class's engine
 * fields (the generic row); the module's sections stand in the sub-categories that name them (`@joinery`, `@roof`, `@slab`…).
 * The core's Layer section is the General row. What no layout places shows where it did, so no field or section is lost.
 */
const ownLayer = { rows: {}, replaces: ['layer'] };
export const CLASS_PROPERTIES: PropertyLayoutDef[] = [
  { classes: ['IfcDoor'], layout: doorLayout, ...ownLayer },
  { classes: ['IfcWindow'], layout: windowLayout, ...ownLayer },
  { classes: ['IfcRoof'], layout: roofLayout, ...ownLayer },
  { classes: ['IfcSlab'], layout: slabLayout, ...ownLayer },
];
