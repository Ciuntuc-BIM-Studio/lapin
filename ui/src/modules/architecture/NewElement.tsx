/**
 * What a placing tool puts down, shown in Properties while the tool is on (a tester's report, decision 247):
 * the type it uses, chosen there before the first click, what that type is (its layers and thickness, a door's
 * or window's size), how many elements already use it, and the way to its types' dialog. The choice is the
 * tool's own type (wallTypeId, doorTypeId…), as Create similar and Draw with it set it.
 */

import type { ComponentType } from 'react';
import { Settings2 } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import type { TypedTool } from '../../platform/module';
import { useUi, type UiState } from '../../app/store';
import { useSession } from '../../engine/session';
import { materialName, mm, ofClass, relatedOf, typeLayers } from '../../engine/model';
import { typeKey, useToolDefault } from '../../app/toolDefaults';
import { UseForNew } from '../../shell/UseForNew';
import { LengthField } from '../../shell/cells';
import { NO_TYPE, setNoTypeLayer, useNoType, type NoTypeKind } from '../../app/noType';

export type TypeField = 'wallTypeId' | 'doorTypeId' | 'windowTypeId' | 'slabTypeId' | 'ceilingTypeId' | 'skirtingTypeId' | 'roomFinishTypeId' | 'curtainTypeId' | 'curtainSystemTypeId' | 'stairTypeId' | 'rampTypeId' | 'memberTypeId' | 'joistTypeId';

/** A tool's types for the quick slots (decision 260) and the catalog (decision 263): the class, its choice kept in `field`, edited in `dialog`, drawn by `thumb`. */
export const typedBy = (cls: string, field: TypeField, dialog?: string, thumb?: ComponentType<{ type: NodeDto }>, noType?: boolean): TypedTool => ({
  cls, noType, get: () => useUi.getState()[field] as string | null, set: (id) => useUi.setState({ [field]: id } as Partial<UiState>), dialog, thumb,
  about: (t) => { const { nodes, relations } = useSession.getState(); return about({ nodes, relations }, t); },
});

interface Spec { width?: number; height?: number; sillHeight?: number; profile?: string; thickness?: number; material?: string }

/** A type in a few words: a layered type's layers and thickness, a door's or window's size and sill. */
function about(model: { nodes: Map<string, NodeDto>; relations: Parameters<typeof typeLayers>[0]['relations'] }, t: NodeDto): string | null {
  const layers = typeLayers(model, t.id);
  if (layers.length) {
    const total = layers.reduce((s, l) => s + l.thickness, 0);
    return `${layers.map((l) => `${materialName(model, l.material)} ${mm(l.thickness)}${l.core ? '*' : ''}`).join(' · ')} = ${mm(total)}`;
  }
  const spec = t.props.spec as Spec | undefined;
  // A skirting's: its profile, height × thickness and material.
  if (spec?.profile && spec.height && spec.thickness) return `${spec.profile} · ${mm(spec.height)} × ${mm(spec.thickness)}${spec.material ? ` · ${spec.material}` : ''}`;
  if (spec?.width && spec.height) return `${mm(spec.width)} × ${mm(spec.height)}${spec.sillHeight ? ` · sill ${mm(spec.sillHeight)}` : ''}`;
  return null;
}

/** What No type's material falls back to when none is picked: the engine's (NoType.WallMaterial, NoType.FloorMaterial). */
const NO_TYPE_MATERIAL: Record<NoTypeKind, string> = { wall: 'Brick', slab: 'Reinforced concrete' };

export const NO_TYPE_TOOL_TIP = 'No type: each element drawn has one layer of its own, this thickness and material, changed later in Properties on that element alone; pick a type for it then, or make one from it.';

/** No type's own fields in the tool: the thickness and material the elements drawn take. */
function NoTypeFields({ kind }: { kind: NoTypeKind }) {
  const layer = useNoType((s) => s[kind]);
  const nodes = useSession((s) => s.nodes);
  const materials = [...nodes.values()].filter((n) => n.type === 'IfcMaterial').sort((a, b) => a.name.localeCompare(b.name));
  return (
    <>
      <label className="field-line"><span className="eyebrow">Thickness</span>
        <LengthField metres={layer.thickness} min={1e-3} testId="new-element-no-type-thickness" onCommit={(m) => { if (m != null) setNoTypeLayer(kind, { thickness: m }); }} />
      </label>
      <label className="field-line"><span className="eyebrow">Material</span>
        <select value={layer.material} data-testid="new-element-no-type-material" onChange={(e) => setNoTypeLayer(kind, { material: e.target.value })}>
          <option value="">{NO_TYPE_MATERIAL[kind]}</option>
          {materials.filter((m) => m.name !== NO_TYPE_MATERIAL[kind]).map((m) => <option key={m.id} value={m.name} data-no-i18n>{m.name}</option>)}
        </select>
      </label>
      <p className="muted small">{NO_TYPE_TOOL_TIP}</p>
    </>
  );
}

/**
 * The Properties section of a tool placing elements of a type class, its choice kept in `field`, its types edited in `dialog`;
 * `noType`: the tool offers No type too (walls and floors, forum chat, Akani 18.12.2026), its layer chosen here.
 */
export function newElement(cls: string, field: TypeField, dialog: string, noType?: NoTypeKind): ComponentType {
  return function NewElementType() {
    const nodes = useSession((s) => s.nodes);
    const relations = useSession((s) => s.relations);
    const chosen = useUi((s) => s[field] as string | null);
    const model = { nodes, relations };
    const types = ofClass(model, cls);
    const kept = useToolDefault(typeKey(cls));
    const none = !!noType && chosen === NO_TYPE;
    // None chosen yet: the project's type for new elements (★ Use for new, audit P13), else its first.
    const current = none ? undefined : types.find((t) => t.id === chosen) ?? types.find((t) => t.id === kept) ?? types[0];
    const text = current ? about(model, current) : null;
    return (
      <div className="pad new-element" data-field="new-element">
        <label className="field-line"><span className="eyebrow">Type</span>
          {types.length || noType
            ? <select value={none ? NO_TYPE : current?.id ?? ''} data-testid="new-element-type" onChange={(e) => useUi.setState({ [field]: e.target.value } as Partial<UiState>)}>
                {!types.length && <option value="">Default</option>}
                {types.map((t) => <option key={t.id} value={t.id} data-no-i18n>{t.name}</option>)}
                {noType && <option value={NO_TYPE}>No type</option>}
              </select>
            : <span className="muted small">The first one is made as you place it.</span>}
        </label>
        {none && noType && <NoTypeFields kind={noType} />}
        {current && <div className="field-line"><span /><UseForNew field={typeKey(cls)} value={current.id} testId="new-element-use-for-new" /></div>}
        {text && <p className="small" data-no-i18n>{text}</p>}
        {current && <p className="muted small"><span>Elements of this type:</span> {relatedOf(model, current.id, 'IfcRelDefinesByType').length}</p>}
        <button type="button" className="btn small" onClick={() => useUi.setState({ dialog })}><Settings2 size={13} /> Edit types…</button>
      </div>
    );
  };
}
