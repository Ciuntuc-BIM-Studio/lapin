/**
 * A wall in the inspector: its type (and the button to edit types), its
 * layers as its own usage lays them, its length and thickness (each wall's
 * own, report #107), and Flip.
 */

import { Fragment, useState } from 'react';
import { ArrowRightLeft, Brush, FlipHorizontal2, Mountain, Settings2 } from 'lucide-react';
import { execute, useSession } from '../../engine/session';
import { materialColor, materialName, ofClass, typeLayers, typeOf, usageOf, usedLayers, wallLength } from '../../engine/model';
import { MakeTypeButton, NO_TYPE_TIP, OWN_MATERIAL_TIP, OWN_THICKNESS_TIP, OwnMaterialSelect, pickType, pickedType } from './noTypeProps';
import { NO_TYPE } from '../../app/noType';
import type { NodeDto } from '../../engine/protocol';
import { lengthText } from '../../engine/unitsStore';
import { sameKind } from '../../shell/params';
import { LengthField, NumberField } from '../../shell/cells';
import { END_ANGLE_MAX, END_ANGLE_TIP, endAngleOf } from './wallEndAngle';
import { WallTopFields } from './WallTop';
import { openWallProfile } from './wallProfileBoard';
import { WallReferenceField } from './WallReferenceField';
import { openTypeDialog } from '../../shell/typeToEdit';
import { BOTTOM_TIP, END_TIP, EdgeShapeField, EndShapeField, TOP_TIP, bottomShapeOf, topShapeOf, wallEndOf } from './EndShapeField';
import { WallLeanFields } from './WallLeanFields';
import { WallTaperFields } from './WallTaperFields';
import { WallDataButton } from './JoineryData';
import { useEngineQuery } from '../../engine/useEngineQuery';
import { LayerTextureFields, LAYER_TEXTURE_TIP } from './LayerTextureFields';
import { hasPartTextureMap, layerKey } from './layerTexture';
import { ARC_ANGLE_TIP, ARC_RADIUS_TIP, ARC_RISE_TIP, AXIS_LENGTH_TIP, keepsReference, lengthRows, REFERENCE_LENGTH_TIP, referenceLengthField, shownArcAngle, shownArcRadius, shownArcRise, type ReferenceLength } from './wallReferenceLength';

/** The finished floor field's tip, one phrase for the translations. */
export const FLOOR_TIP = 'The top of the finished floor over this wall\'s base (0 to 1 m), where a window or door sill measured from the finished floor starts. Empty: its wall type\'s, else 0.';

export const REVERSE_TIP = 'Swap the wall\'s exterior and interior: its faces stay where they are and its direction turns. Flip mirrors it across its axis instead.';
export const THICKNESS_TIP = 'The wall\'s thickness comes from its type\'s layers. Type a new one and the selected walls take the type with the same build-up and that thickness (the core resized, the finishes kept): the project\'s, or a new one named after their type, e.g. Partition wall 150mm.';

/** A straight wall's end moved along its axis so the wall is `length` long. */
export function setLength(node: NodeDto, length: number) {
  const [x1, y1] = node.props.start as number[];
  const [x2, y2] = node.props.end as number[];
  const k = length / Math.hypot(x2 - x1, y2 - y1);
  return execute('architecture.updateWall', { id: node.id, x2: x1 + (x2 - x1) * k, y2: y1 + (y2 - y1) * k });
}

export function WallLayers({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  const types = ofClass(model, 'IfcWallType');
  // Of no type (forum chat, Akani 18.12.2026): its own layers, as its usage lays them.
  const layers = type ? typeLayers(model, type.id) : usedLayers(model, node.id);
  const usage = usageOf(model, node.id);
  const total = layers.reduce((s, l) => s + l.thickness, 0);
  const own = !type && layers.length > 0;
  const straight = !node.props.arc && Array.isArray(node.props.start) && Array.isArray(node.props.end);
  // Layers are listed from the face right of the drawn direction; a flipped wall lays them from the left one.
  const shown = usage?.negative ? [...layers].reverse() : layers;
  // GitHub #207: its length along the reference line it keeps, as its joins leave it (asked again as the model changes: its neighbours' joins).
  const kept = keepsReference(node);
  const along = useEngineQuery<ReferenceLength>(kept ? 'architecture.wallReferenceLength' : null, { id: node.id }, [node.id, kept], [nodes]);
  const alongField = referenceLengthField(node, along);
  const rows = lengthRows(node, along);
  // The layer whose texture in 3D is open (GitHub #266, decision 3935), by its key.
  const [textureOf, setTextureOf] = useState<string | null>(null);
  return (
    <div className="layers">
      <label className="type-pick">
        <span className="eyebrow">Type</span>
        <span className="row">
          <select value={pickedType(type)} disabled={!node.editable} data-testid="wall-type" title={type ? undefined : NO_TYPE_TIP} onChange={(e) => pickType(node, e.target.value, 'architecture.setWallType')}>
            {types.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
            <option value={NO_TYPE}>No type</option>
          </select>
          {!type && <MakeTypeButton node={node} />}
          <button type="button" className="icon" title="Wall types…" aria-label="Wall types…" onClick={() => openTypeDialog('wallTypes', type?.id)}><Settings2 size={14} /></button>
        </span>
      </label>
      {layers.length > 0 && (
        <>
          <div className="layer-bar" title="Right face → left face">
            {/* A layer of no thickness (a membrane, paint) as a thin dark line where it lies. */}
            {shown.map((l, i) => <span key={i} style={l.thickness > 0 ? { flex: l.thickness, background: materialColor(model, l.material) } : { flex: '0 0 2px', background: 'var(--ink)' }} title={materialName(model, l.material)} />)}
          </div>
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
        </>
      )}
      <dl className="fields">
        {/* Each wall's own length (report #107): a straight wall's end moved along it; an arc's measured here, changed by its grips.
            GitHub #233: one Length, along the reference line a wall keeps (#207's measure: as its joins leave it); its axis's then apart, read only. */}
        {rows.length === 'axis' ? <>
          <dt title="Its end moves along it">Length</dt>
          {straight && node.editable
            ? <dd><LengthField metres={wallLength(node)} min={1e-3} testId="wall-length" onCommit={(l) => { if (l != null) void setLength(node, l); }} /></dd>
            : <dd className="num" data-testid="wall-length">{lengthText(wallLength(node))}</dd>}
        </> : along && <>
          <dt title={REFERENCE_LENGTH_TIP}>Length</dt>
          {alongField === 'edit'
            ? <dd><LengthField metres={along.length} min={1e-3} testId="wall-length" title={REFERENCE_LENGTH_TIP}
                onCommit={(l) => { if (l != null) void execute('architecture.setWallReferenceLength', { id: node.id, length: l }); }} /></dd>
            : <dd className="num" data-testid="wall-length" title={REFERENCE_LENGTH_TIP}>{lengthText(along.length)}</dd>}
          <dt title={AXIS_LENGTH_TIP}>Axis length</dt>
          <dd className="num" data-testid="wall-axis-length" title={AXIS_LENGTH_TIP}>{lengthText(wallLength(node))}</dd>
        </>}
        {/* GitHub #233: its arc rise, off the reference line it keeps (its ends kept), else off its axis; several walls at once. */}
        <dt title={ARC_RISE_TIP}>Arc rise</dt>
        <dd><LengthField metres={shownArcRise(node)} readOnly={!node.editable} testId="wall-arc-rise" title={ARC_RISE_TIP}
          onCommit={(v) => void execute('architecture.setWallArcRise', { ids: sameKind(node), rise: v ?? 0 })} /></dd>
        {/* GitHub #387: a curved wall's radius (at its reference line, else its axis) and angle; typed, each keeps the centre. */}
        {shownArcRadius(node) != null && <>
          <dt title={ARC_RADIUS_TIP}>Arc radius</dt>
          <dd><LengthField metres={shownArcRadius(node)} min={1e-3} readOnly={!node.editable} testId="wall-arc-radius" title={ARC_RADIUS_TIP}
            onCommit={(v) => { if (v != null) void execute('architecture.setWallArcRadius', { ids: sameKind(node), radius: v }); }} /></dd>
        </>}
        {shownArcAngle(node) != null && <>
          <dt title={ARC_ANGLE_TIP}>Arc angle</dt>
          <dd><NumberField value={Math.round(shownArcAngle(node)! * 1e6) / 1e6} suffix="°" min={0.01} max={359.99} readOnly={!node.editable} testId="wall-arc-angle" title={ARC_ANGLE_TIP}
            onCommit={(v) => { if (v != null) void execute('architecture.setWallArcAngle', { ids: sameKind(node), angle: v }); }} /></dd>
        </>}
        {/* Its thickness (report #107): its type's build-up; a new one gives it the type with that thickness, made when the project has none. */}
        <dt title={own ? OWN_THICKNESS_TIP : THICKNESS_TIP}>Thickness</dt>
        {node.editable
          ? <dd><LengthField metres={layers.length ? total : typeof node.props.thickness === 'number' ? node.props.thickness : null} min={1e-3} testId="wall-thickness" title={own ? OWN_THICKNESS_TIP : THICKNESS_TIP}
              onCommit={(t) => { if (t != null) void execute('architecture.setWallThickness', { ids: sameKind(node), thickness: t }); }} /></dd>
          : <dd className="num">{lengthText(total)}</dd>}
        {/* Of no type: its core's material, its own. */}
        {own && <><dt title={OWN_MATERIAL_TIP}>Material</dt><dd><OwnMaterialSelect node={node} layers={layers} /></dd></>}
        {/* Forum topic 192: the finished floor over the wall's base, which a sill measured from it starts at; empty: its type's. */}
        <dt title={FLOOR_TIP}>Finished floor above base</dt>
        <dd><LengthField metres={typeof node.props.finishedFloor === 'number' ? node.props.finishedFloor : null} min={0} max={1} blank testId="wall-finished-floor" readOnly={!node.editable}
          placeholder={typeof type?.props.finishedFloor === 'number' ? lengthText(type.props.finishedFloor) : undefined} title={FLOOR_TIP}
          onCommit={(m) => void execute('architecture.updateWall', { id: node.id, finishedFloor: m })} /></dd>
        {/* Forum topic 396 (decision 1280; in-app report #192's wrap): the shape of each free end; empty: its type's. A straight wall's only. */}
        {straight && (['start', 'end'] as const).map((end) => (
          <Fragment key={end}>
            <dt title={END_TIP}>{end === 'start' ? 'Shape at start' : 'Shape at end'}</dt>
            <dd><EndShapeField inherit testId={`wall-end-${end}`} value={wallEndOf(node.props, end)} disabled={!node.editable}
              onChange={(v) => void execute('architecture.setWallEndShape', { ids: sameKind(node), end, shape: v })} /></dd>
            {/* In-app report #307 (decision 3340): the end bevelled in plan, degrees from square; its grip in plan drags it. */}
            <dt title={END_ANGLE_TIP}>{end === 'start' ? 'Cut angle at start' : 'Cut angle at end'}</dt>
            <dd><NumberField value={endAngleOf(node.props, end) || null} suffix="°" min={-END_ANGLE_MAX} max={END_ANGLE_MAX} blank placeholder="0" readOnly={!node.editable}
              testId={`wall-end-angle-${end}`} title={END_ANGLE_TIP}
              onCommit={(n) => void execute('architecture.setWallEndAngle', { ids: sameKind(node), end, angle: n ?? 0 })} /></dd>
          </Fragment>
        ))}
        {/* Forum topic 426 (decision 1831), GitHub #381 (decision 4993): its free top and bottom shaped; empty: its type's. A straight wall's only. */}
        {straight && <>
          <dt title={TOP_TIP}>Shape at top</dt>
          <dd><EdgeShapeField inherit testId="wall-wrap-top" value={topShapeOf(node.props)} disabled={!node.editable}
            onChange={(v) => void execute('architecture.updateWall', { id: node.id, topShape: v })} /></dd>
          <dt title={BOTTOM_TIP}>Shape at bottom</dt>
          <dd><EdgeShapeField inherit bottom testId="wall-wrap-bottom" value={bottomShapeOf(node.props)} disabled={!node.editable}
            onChange={(v) => void execute('architecture.updateWall', { id: node.id, bottomShape: v })} /></dd>
        </>}
        {/* In-app report #191: its lean from vertical (several walls at once); empty: its type's. A straight wall's only. */}
        {straight && <WallLeanFields node={node} type={type} />}
        {/* Its thickness at the top (plan-wall-lean-taper, L2), one face plumb, one layer taking the change; several walls at once. */}
        {straight && <WallTaperFields node={node} type={type} layers={layers.map((l) => l.name ?? materialName(model, l.material))} />}
        <dt>Layers run</dt><dd>{usage ? (usage.negative ? 'flipped' : 'as drawn') : '—'}</dd>
        {/* The line it keeps besides its axis (forum topic 159, decision 685). */}
        <WallReferenceField node={node} layers={layers} name={(l) => l.name ?? materialName(model, l.material)} />
      </dl>
      {/* Where it goes up to (the forum's topic #45): the storey above, a storey, or a height of its own. */}
      <WallTopFields node={node} />
      {node.editable && (
        <span className="row" style={{ gap: 6 }}>
          <button type="button" className="btn" title="Swap the wall's faces (its ends stay)" onClick={() => void execute('architecture.flipWall', { ids: sameKind(node) })}>
            <FlipHorizontal2 size={14} />Flip
          </button>
          {/* Forum topic 366 (decision 1075): exterior and interior swapped, the wall staying where it is (AutoCAD Architecture's Wall Reverse). */}
          <button type="button" className="btn" data-action="wall-reverse" title={REVERSE_TIP} onClick={() => void execute('architecture.reverseWall', { ids: sameKind(node) })}>
            <ArrowRightLeft size={14} />Reverse direction
          </button>
          {!node.props.arc && <button type="button" className="btn" data-action="wall-profile" title="Its top drawn in elevation: a gable, a slope, steps (decision 372)" onClick={() => void openWallProfile(node.id)}>
            <Mountain size={14} />Profile…
          </button>}
          {/* Forum topic 411 (decision 1670): U-value, Rw, fire rating, vapour control; the selected walls' own over their type's. */}
          <WallDataButton ids={sameKind(node)} typeNode={type ?? null} own={node} />
        </span>
      )}
    </div>
  );
}
