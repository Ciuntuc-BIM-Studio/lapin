/**
 * A class's Properties built from descriptor files (forum topic 571; docs/plan-properties-descriptors.md): its layout resolved
 * against the registry and what the element has, drawn as groups of rows. On the Model tab, the proposal's two main categories:
 * Basic (General, Geometry, Location for every class) and Advanced (what is the class's own); on the other tabs the layout's
 * sub-categories come first, then what the tab always had. A module's section the layout does not place shows where it was
 * (a Model tab one under Advanced); a class field no row draws, under Advanced too. Every row is the dialog frame's.
 */

import { useState, type ComponentType, type ReactNode } from 'react';
import { create } from 'zustand';
import { EyeOff, GripVertical, Image, Star, Undo2 } from 'lucide-react';
import { setPrefs, usePrefs } from '../../app/prefs';
import { ScrubStep } from '../cells';
import type { FieldDescriptor, NodeDto } from '../../engine/protocol';
import type { PropertyLayoutDef, PropertySectionDef, PropRowProps } from '../../platform/module';
import { propertyLayoutOf, propertyRegistry } from '../../platform/modules';
import { FieldRow } from '../FieldRow';
import { Group } from '../PropsGroup';
import { PartBoundary } from '../PartBoundary';
import { DimensionDiagram, isAdvancedModelSection, propsTabOf, type PropsTab } from '../propsTabs';
import { resolveLayout, type LayoutGroup, type LayoutItem, type ResolvedLayout } from './descriptors';
import { applyUserLayout, hiddenNames, isEmptyUserLayout, moveRow, setHidden, setStep, toggleStar, type UserLayout } from './userLayout';
import { GENERIC_ROWS } from './genericRows';

/** Each warning once a session, not at every draw. */
const warned = new Set<string>();
const warnOnce = (m: string) => { if (warned.has(m)) return; warned.add(m); console.warn(m); };

export interface DescriptorLayout {
  def: PropertyLayoutDef;
  resolved: ResolvedLayout;
  rows: Readonly<Record<string, ComponentType<PropRowProps>>>;
  /** The sections the layout places, or its rows stand in for: left out of their tabs. */
  placed: ReadonlySet<string>;
  /** The user's arrangement of this class (stars, moved and hidden rows, steps) already applied to `resolved`. */
  user: UserLayout;
  /** The rows the user starred that apply to this element, in their order. */
  mine: LayoutItem[];
}

/**
 * The layout of this element's class resolved, or null when its class has none (it keeps the panel it had). `sections`: the
 * modules' sections that show for it; `fields`: the class fields it shows (its offset from its level left out, which a row draws).
 */
export function descriptorLayout(node: NodeDto, sections: readonly PropertySectionDef[], fields: readonly FieldDescriptor[], user?: UserLayout): DescriptorLayout | null {
  const def = propertyLayoutOf(node.type);
  if (!def) return null;
  const rows = { ...GENERIC_ROWS, ...def.rows };
  const replaced = new Set(def.replaces ?? []);
  const present = sections.map((s) => s.id).filter((id) => !replaced.has(id));
  const base = resolveLayout(def.layout, propertyRegistry(), { rows: new Set(Object.keys(rows)), sections: present, fields: fields.map((f) => f.key), warn: warnOnce });
  const arranged = applyUserLayout(base, user, warnOnce);
  const resolved = arranged.layout;
  const placed = new Set([...replaced, ...present.filter((id) => !resolved.unplacedSections.includes(id))]);
  return { def, resolved, rows, placed, user: user ?? {}, mine: arranged.mine };
}

/** A module's section in a sub-category: its own component, kept by its id (`data-group`) so a scene or a test still finds it. */
function InlineSection({ section, node }: { section: PropertySectionDef; node: NodeDto }) {
  return (
    <div className="props-inline-section" data-group={section.id}>
      <PartBoundary part={`Properties: ${section.label}`} compact resetKey={node.id}><section.component node={node} /></PartBoundary>
    </div>
  );
}

/** Whether the user is arranging the panel (stars shown on every row, moving, hiding, steps): one switch for the panel. */
export const useArrange = create<{ on: boolean; set: (on: boolean) => void }>((set) => ({ on: false, set: (on) => set({ on }) }));

/** The class's arrangement stored for this computer, changed by one function of userLayout.ts. */
const arrange = (cls: string, change: (u: UserLayout | undefined) => UserLayout) => {
  const all = { ...usePrefs.getState().propsUser };
  const next = change(all[cls]);
  if (isEmptyUserLayout(next)) delete all[cls]; else all[cls] = next;
  setPrefs({ propsUser: all });
};

/** One row, field or section of a sub-category, drawn by what it is. */
function ItemView({ item, node, layout, sections, fields, picture, mine }: { item: LayoutItem; node: NodeDto; layout: DescriptorLayout; sections: readonly PropertySectionDef[]; fields: readonly FieldDescriptor[]; picture: boolean; mine?: boolean }) {
  const arranging = useArrange((a) => a.on);
  if (item.kind === 'section') {
    const sec = sections.find((x) => x.id === item.id);
    return sec ? <InlineSection key={`@${sec.id}`} section={sec} node={node} /> : null;
  }
  const f = item.kind === 'field' ? fields.find((x) => x.key === item.field) : undefined;
  const Row = item.kind === 'row' ? layout.rows[item.name] : undefined;
  if (item.kind === 'field' ? !f : !Row) return null;
  const starred = layout.user.myProperties?.includes(item.name) === true;
  const numeric = item.d.kind === 'length' || item.d.kind === 'number' || item.d.kind === 'angle';
  const own = layout.user.step?.[item.name];
  const label = item.d.label;
  return (
    <div className={`props-item${starred ? ' starred' : ''}${arranging ? ' arranging' : ''}`} data-prop={item.name} data-mine={mine ? 'true' : undefined}
      draggable={arranging && !mine} onDragStart={(e) => { e.dataTransfer.setData('text/lapin-prop', item.name); e.dataTransfer.effectAllowed = 'move'; }}>
      <button type="button" className={`icon mini props-star${starred ? ' on' : ''}`} data-action="props-star" aria-pressed={starred}
        title={starred ? 'Take it out of My properties' : 'Put it in My properties'} aria-label={starred ? 'Take it out of My properties' : 'Put it in My properties'}
        onClick={() => arrange(node.type, (u) => toggleStar(u, item.name))}><Star size={11} /></button>
      <ScrubStep.Provider value={own ?? null}>
        {item.kind === 'field' && f ? <FieldRow node={node} field={f} compact /> : Row ? (
          <PartBoundary part={`Properties: ${label}`} compact resetKey={node.id}>
            <Row node={node} name={item.name} d={item.d} letter={picture ? item.letter : undefined} />
          </PartBoundary>
        ) : null}
      </ScrubStep.Provider>
      {arranging && !mine && (
        <span className="props-arrange-tools">
          <GripVertical size={11} aria-hidden="true" className="props-grip" />
          {numeric && <input className="props-step" type="number" min="0" step="any" value={own ?? ''} placeholder="step" aria-label={`Drag step of ${label}`} title="How far one drag step moves it (blank: the default)"
            onChange={(e) => arrange(node.type, (u) => setStep(u, item.name, e.target.value === '' ? null : Number(e.target.value)))} />}
          <button type="button" className="icon mini" data-action="props-hide" title="Hide this row" aria-label={`Hide ${label}`} onClick={() => arrange(node.type, (u) => setHidden(u, item.name, true))}><EyeOff size={11} /></button>
        </span>
      )}
    </div>
  );
}

/** One sub-category: its rows in the layout's order, the picture it opens on request (forum topic 571: pictures only when asked). */
function SubCategory({ g, node, layout, sections, fields }: { g: LayoutGroup; node: NodeDto; layout: DescriptorLayout; sections: readonly PropertySectionDef[]; fields: readonly FieldDescriptor[] }) {
  const [picture, setPicture] = useState(false);
  const arranging = useArrange((a) => a.on);
  const pictureButton = g.picture ? (
    <button type="button" className={`icon mini${picture ? ' on' : ''}`} data-action="props-picture" aria-pressed={picture}
      title={picture ? 'Hide the picture' : 'Show the picture'} aria-label={picture ? 'Hide the picture' : 'Show the picture'} onClick={() => setPicture(!picture)}><Image size={12} /></button>
  ) : undefined;
  return (
    <div className="props-drop" data-drop={g.id}
      onDragOver={arranging ? (e) => { if (e.dataTransfer.types.includes('text/lapin-prop')) e.preventDefault(); } : undefined}
      onDrop={arranging ? (e) => { const name = e.dataTransfer.getData('text/lapin-prop'); if (name) { e.preventDefault(); arrange(node.type, (u) => moveRow(u, name, g.id)); } } : undefined}>
      <Group id={g.id} label={g.label} extra={pictureButton}>
        <div className="props-compact-rows props-desc-rows">
          {g.items.map((item) => <ItemView key={item.kind === 'section' ? `@${item.id}` : item.name} item={item} node={node} layout={layout} sections={sections} fields={fields} picture={picture} />)}
        </div>
        {picture && <DimensionDiagram node={node} />}
      </Group>
    </div>
  );
}

/** My properties (forum topic 571): the rows the user starred, above Basic; each stays in its own place too. */
function MyProperties({ node, layout, sections, fields }: { node: NodeDto; layout: DescriptorLayout; sections: readonly PropertySectionDef[]; fields: readonly FieldDescriptor[] }) {
  if (layout.mine.length === 0) return null;
  return (
    <Group id="props-mine" label="My properties">
      <div className="props-compact-rows props-desc-rows" data-testid="props-mine">
        {layout.mine.map((item) => <ItemView key={item.kind === 'section' ? `@${item.id}` : item.name} item={item} node={node} layout={layout} sections={sections} fields={fields} picture={false} mine />)}
      </div>
    </Group>
  );
}

/** Arrange, and the way back: the switch, what is hidden (each brought back by a click) and Back to the default. */
function ArrangeBar({ node }: { node: NodeDto }) {
  const on = useArrange((a) => a.on);
  const set = useArrange((a) => a.set);
  const user = usePrefs((p) => p.propsUser[node.type]);
  const hidden = hiddenNames(user);
  const registry = propertyRegistry();
  return (
    <div className="props-arrange-bar" data-testid="props-arrange">
      <button type="button" className={`btn small${on ? ' primary' : ''}`} aria-pressed={on} data-action="props-arrange" onClick={() => set(!on)}
        title="Star rows for My properties, drag a row to another sub-category, hide a row or set its drag step">Arrange</button>
      {!isEmptyUserLayout(user) && (
        <button type="button" className="btn small" data-action="props-arrange-reset" title="Put this panel back as it comes" onClick={() => arrange(node.type, () => ({}))}><Undo2 size={11} /> Back to the default</button>
      )}
      {on && hidden.length > 0 && (
        <span className="props-hidden-list" data-testid="props-hidden">
          <span className="muted small">Hidden:</span>
          {hidden.map((n) => <button key={n} type="button" className="chip" title="Show it again" onClick={() => arrange(node.type, (u) => setHidden(u, n, false))}>{registry[n]?.label ?? n}</button>)}
        </span>
      )}
    </div>
  );
}

/** The groups the layout puts on a tab other than Model, before what the tab always had. */
export function DescriptorGroups({ tab, node, layout, sections, fields }: { tab: PropsTab; node: NodeDto; layout: DescriptorLayout; sections: readonly PropertySectionDef[]; fields: readonly FieldDescriptor[] }) {
  const groups = layout.resolved.tabs[tab]?.groups ?? [];
  return <>{groups.map((g) => <SubCategory key={g.id} g={g} node={node} layout={layout} sections={sections} fields={fields} />)}</>;
}

/**
 * The Model tab: the element's tools, Basic and Advanced. Under Advanced, after the layout's sub-categories, the Model tab's
 * sections it does not place (each its own sub-category, as before) and the class fields no row draws.
 */
export function DescriptorModelTab({ node, layout, sections, fields, renderSection }: {
  node: NodeDto; layout: DescriptorLayout; sections: readonly PropertySectionDef[]; fields: readonly FieldDescriptor[];
  /** How the panel draws a section in a fold of its own (its part boundary, its remembered fold). */
  renderSection: (s: PropertySectionDef) => ReactNode;
}) {
  const model = layout.resolved.tabs.model;
  const basic = model?.main.basic ?? [];
  const advanced = model?.main.advanced ?? [];
  const unplaced = sections.filter((s) => !layout.placed.has(s.id) && propsTabOf(s.id) === 'model');
  // The sections that were already Advanced (auto-join, array…) after the others, as the panel had them.
  const others = [...unplaced.filter((s) => !isAdvancedModelSection(s.id)), ...unplaced.filter((s) => isAdvancedModelSection(s.id))];
  const looseFields = fields.filter((f) => layout.resolved.unplacedFields.includes(f.key));
  const Tools = layout.def.tools;
  const hasAdvanced = advanced.length > 0 || others.length > 0 || looseFields.length > 0;
  return (
    <div className="props-desc" data-props-layout={layout.def.layout.object}>
      {Tools && node.editable && <div className="props-tools row" data-testid="props-tools"><Tools node={node} /></div>}
      {node.editable && <ArrangeBar node={node} />}
      <MyProperties node={node} layout={layout} sections={sections} fields={fields} />
      {basic.length > 0 && (
        <Group id="props-basic" label="Basic">
          {basic.map((g) => <SubCategory key={g.id} g={g} node={node} layout={layout} sections={sections} fields={fields} />)}
        </Group>
      )}
      {hasAdvanced && (
        <Group id="props-advanced" label="Advanced">
          {advanced.map((g) => <SubCategory key={g.id} g={g} node={node} layout={layout} sections={sections} fields={fields} />)}
          {others.map(renderSection)}
          {looseFields.length > 0 && (
            <Group id="props-more-fields" label="More">
              <div className="props-compact-rows props-desc-rows">{looseFields.map((f) => <FieldRow key={f.key} node={node} field={f} compact />)}</div>
            </Group>
          )}
        </Group>
      )}
    </div>
  );
}
