/**
 * A class's Properties built from descriptor files (forum topic 571; docs/plan-properties-descriptors.md): its layout resolved
 * against the registry and what the element has, drawn as groups of rows. On the Model tab, the proposal's two main categories:
 * Basic (General, Geometry, Location for every class) and Advanced (what is the class's own); on the other tabs the layout's
 * sub-categories come first, then what the tab always had. A module's section the layout does not place shows where it was
 * (a Model tab one under Advanced); a class field no row draws, under Advanced too. Every row is the dialog frame's.
 */

import { useState, type ComponentType, type ReactNode } from 'react';
import { Image } from 'lucide-react';
import type { FieldDescriptor, NodeDto } from '../../engine/protocol';
import type { PropertyLayoutDef, PropertySectionDef, PropRowProps } from '../../platform/module';
import { propertyLayoutOf, propertyRegistry } from '../../platform/modules';
import { FieldRow } from '../FieldRow';
import { Group } from '../PropsGroup';
import { PartBoundary } from '../PartBoundary';
import { DimensionDiagram, isAdvancedModelSection, propsTabOf, type PropsTab } from '../propsTabs';
import { resolveLayout, type LayoutGroup, type ResolvedLayout } from './descriptors';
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
}

/**
 * The layout of this element's class resolved, or null when its class has none (it keeps the panel it had). `sections`: the
 * modules' sections that show for it; `fields`: the class fields it shows (its offset from its level left out, which a row draws).
 */
export function descriptorLayout(node: NodeDto, sections: readonly PropertySectionDef[], fields: readonly FieldDescriptor[]): DescriptorLayout | null {
  const def = propertyLayoutOf(node.type);
  if (!def) return null;
  const rows = { ...GENERIC_ROWS, ...def.rows };
  const replaced = new Set(def.replaces ?? []);
  const present = sections.map((s) => s.id).filter((id) => !replaced.has(id));
  const resolved = resolveLayout(def.layout, propertyRegistry(), { rows: new Set(Object.keys(rows)), sections: present, fields: fields.map((f) => f.key), warn: warnOnce });
  const placed = new Set([...replaced, ...present.filter((id) => !resolved.unplacedSections.includes(id))]);
  return { def, resolved, rows, placed };
}

/** A module's section in a sub-category: its own component, kept by its id (`data-group`) so a scene or a test still finds it. */
function InlineSection({ section, node }: { section: PropertySectionDef; node: NodeDto }) {
  return (
    <div className="props-inline-section" data-group={section.id}>
      <PartBoundary part={`Properties: ${section.label}`} compact resetKey={node.id}><section.component node={node} /></PartBoundary>
    </div>
  );
}

/** One sub-category: its rows in the layout's order, the picture it opens on request (forum topic 571: pictures only when asked). */
function SubCategory({ g, node, layout, sections, fields }: { g: LayoutGroup; node: NodeDto; layout: DescriptorLayout; sections: readonly PropertySectionDef[]; fields: readonly FieldDescriptor[] }) {
  const [picture, setPicture] = useState(false);
  const pictureButton = g.picture ? (
    <button type="button" className={`icon mini${picture ? ' on' : ''}`} data-action="props-picture" aria-pressed={picture}
      title={picture ? 'Hide the picture' : 'Show the picture'} aria-label={picture ? 'Hide the picture' : 'Show the picture'} onClick={() => setPicture(!picture)}><Image size={12} /></button>
  ) : undefined;
  return (
    <Group id={g.id} label={g.label} extra={pictureButton}>
      <div className="props-compact-rows props-desc-rows">
        {g.items.map((item) => {
          if (item.kind === 'section') {
            const s = sections.find((x) => x.id === item.id);
            return s ? <InlineSection key={`@${s.id}`} section={s} node={node} /> : null;
          }
          if (item.kind === 'field') {
            const f = fields.find((x) => x.key === item.field);
            return f ? <FieldRow key={item.name} node={node} field={f} compact /> : null;
          }
          const Row = layout.rows[item.name];
          return Row ? (
            <PartBoundary key={item.name} part={`Properties: ${item.d.label}`} compact resetKey={node.id}>
              <Row node={node} name={item.name} d={item.d} letter={picture ? item.letter : undefined} />
            </PartBoundary>
          ) : null;
        })}
      </div>
      {picture && <DimensionDiagram node={node} />}
    </Group>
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
