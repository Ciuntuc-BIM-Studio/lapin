/**
 * A floor in the inspector: its type (and the floor types dialog), its build-up from the top down, its area. Of no type (forum
 * chat, Akani 18.12.2026): its own build-up, its thickness and core material changed on it alone.
 */

import { Settings2 } from 'lucide-react';
import { execute, useSession } from '../../engine/session';
import { materialColor, materialName, ofClass, typeLayers, typeOf, usedLayers } from '../../engine/model';
import { LengthField } from '../../shell/cells';
import { NO_TYPE } from '../../app/noType';
import { MakeTypeButton, NO_TYPE_TIP, OWN_MATERIAL_TIP, OWN_THICKNESS_TIP, OwnMaterialSelect, pickType, pickedType } from './noTypeProps';
import type { NodeDto } from '../../engine/protocol';
import { lengthText } from '../../engine/unitsStore';
import { sameKind } from '../../shell/params';
import { beamBlockOf, spanEdges } from './beamBlock';
import { openTypeDialog } from '../../shell/typeToEdit';
import { t } from '../../i18n';
import { SLAB_KINDS, SLAB_KIND_TIP, slabKindLabel, slabKindOf } from './slabKind';

export function SlabSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  const layers = type ? typeLayers(model, type.id) : usedLayers(model, node.id);
  const own = !type && layers.length > 0;
  const total = layers.reduce((s, l) => s + l.thickness, 0);
  const bb = beamBlockOf(type?.props.beamBlock);
  const contour = (node.props.contour as [number, number][] | undefined) ?? [];
  const span = typeof node.props.spanAngle === 'number' ? node.props.spanAngle : null;
  const edges = spanEdges(contour);
  // Issue #187: its own kind in IFC, or its type's.
  const ownKind = node.props.ownKind === true ? slabKindOf(node.props.predefinedType) : '';
  return (
    <div className="layers">
      <label className="type-pick">
        <span className="eyebrow">Type</span>
        <span className="row">
          <select value={pickedType(type)} disabled={!node.editable} data-testid="floor-type" title={type ? undefined : NO_TYPE_TIP} onChange={(e) => pickType(node, e.target.value, 'architecture.setSlabType')}>
            {ofClass(model, 'IfcSlabType').map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
            <option value={NO_TYPE}>No type</option>
          </select>
          {!type && <MakeTypeButton node={node} />}
          <button type="button" className="icon" title="Floor types…" aria-label="Floor types…" onClick={() => openTypeDialog('slabTypes', type?.id)}><Settings2 size={14} /></button>
        </span>
      </label>
      <table>
        <tbody>
          {layers.map((l, i) => (
            <tr key={i}><td><span className="swatch" style={{ background: materialColor(model, l.material) }} />{l.name ?? materialName(model, l.material)}{l.core && <span className="chip">core</span>}</td><td className="num">{lengthText(l.thickness)}</td></tr>
          ))}
          <tr className="total"><td>Total</td><td className="num">{lengthText(total)}</td></tr>
        </tbody>
      </table>
      {own && (
        <>
          <label className="field-line" title={OWN_THICKNESS_TIP}>
            <span className="eyebrow">Thickness</span>
            <LengthField metres={total} min={1e-3} readOnly={!node.editable} testId="floor-thickness" title={OWN_THICKNESS_TIP}
              onCommit={(m) => { if (m != null) void execute('architecture.setOwnLayers', { ids: sameKind(node), thickness: m }); }} />
          </label>
          <label className="field-line" title={OWN_MATERIAL_TIP}>
            <span className="eyebrow">Material</span>
            <OwnMaterialSelect node={node} layers={layers} />
          </label>
        </>
      )}
      <label className="field-line" data-field="ifcKind" title={SLAB_KIND_TIP}>
        <span className="eyebrow">In IFC</span>
        <select value={ownKind} disabled={!node.editable} data-testid="floor-ifc-kind"
          onChange={(e) => void execute('architecture.setSlabKind', { ids: sameKind(node), ...(e.target.value ? { kind: e.target.value } : {}) })}>
          <option value="">{`${t("The type's")}: ${t(slabKindLabel(slabKindOf(type?.props.predefinedType)))}`}</option>
          {SLAB_KINDS.map((k) => <option key={k.value} value={k.value}>{k.label}</option>)}
        </select>
      </label>
      {bb && (
        <label className="field-line" data-field="span" title="The joists' way in this floor: the type's, or across the edge they bear on">
          <span className="eyebrow">Span direction</span>
          <select value={span == null ? '' : String(span)} disabled={!node.editable} data-testid="floor-span"
            onChange={(e) => {
              const v = e.target.value;
              if (v === '') void execute('architecture.setFloorSpan', { ids: sameKind(node) });
              else if (v.startsWith('edge:')) void execute('architecture.setFloorSpan', { ids: [node.id], edge: Number(v.slice(5)) });
              else void execute('architecture.setFloorSpan', { ids: sameKind(node), angle: Number(v) });
            }}>
            <option value="">The type's</option>
            {span != null && <option value={String(span)}>{`${Math.round(span * 10) / 10}°`}</option>}
            {edges.map((e) => <option key={e.index} value={`edge:${e.index}`}>{`Across edge ${e.index + 1} (${lengthText(e.length)})`}</option>)}
          </select>
        </label>
      )}
    </div>
  );
}
