/**
 * A group in the inspector (docs/groups.md): how many elements it holds, and opening it for editing,
 * ungrouping it or selecting its members one by one. Its IFC class (decision 1203; in-app question #237): given one (Furniture…),
 * the group is one element of that class in schedules and IFC; an instance's class is its component's, every instance alike.
 */

import { useEffect, useState } from 'react';
import { Copy, Feather, Group, PencilRuler, PenLine, Trash2, Ungroup, Unlink, MousePointer2 } from 'lucide-react';
import { isDesktop } from '../../engine/files';
import { fileName, openOptimize } from '../../engine/ifcOptimize';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { groupKindOf, membersOf, openGroup } from '../../platform/groups';
import { addToDetailSet, ungroup } from './groupTools';
import { openGroupManager } from './groupRows';

export function GroupSection({ node }: { node: NodeDto }) {
  const relations = useSession((s) => s.relations);
  const members = membersOf(node.id, relations);
  const kind = groupKindOf(node);
  const nodes = useSession((s) => s.nodes);
  const component = typeof node.props.component === 'string' ? node.props.component : null;
  const instances = component ? [...nodes.values()].filter((n) => n.type === node.type && n.props.component === component).map((n) => n.id) : [];
  // Its detail sets (forum #224): the 2D drafting every instance draws.
  const detailSets = [...new Set(members.map((id) => nodes.get(id)?.props.detailSet).filter((x): x is string => typeof x === 'string'))].sort();
  return (
    <>
      <dl className="fields">
        <dt>Elements</dt><dd className="ro">{members.length}</dd>
        {instances.length > 0 && <><dt>Component</dt><dd className="ro" data-testid="group-component"><span data-no-i18n>{node.name}</span> · {instances.length}×</dd></>}
        {detailSets.length > 0 && <><dt>Detail sets</dt><dd className="ro" data-testid="group-detail-sets"><span data-no-i18n>{detailSets.join(', ')}</span></dd></>}
      </dl>
      {instances.length > 0 && <p className="muted small pad">An instance: what you change inside it changes in all of them. Move and turn it on its own.</p>}
      {!kind?.classless && <GroupClass node={node} />}
      <div className="pad row-wrap">
        {/* A module's kind of group (a shell's) opens in its own edit mode on a double-click; Edit group still picks its members one by one. */}
        {kind && <button type="button" className="btn" data-action="group-kind-open" title={kind.openTitle} onClick={() => kind.open(node)}><PencilRuler size={14} />{kind.openLabel}</button>}
        <button type="button" className="btn" data-action="group-edit" title={kind ? 'Its members picked one by one' : 'Double-click a member to do the same'} onClick={() => openGroup(node.id)}><PencilRuler size={14} />Edit group</button>
        <button type="button" className="btn" data-action="group-ungroup" onClick={() => void ungroup([node.id])}><Ungroup size={14} />{kind?.ungroupLabel ?? 'Ungroup'}</button>
        {kind?.remove && <button type="button" className="btn" data-action="group-kind-remove" title={kind.remove.title} onClick={() => void kind.remove!.run(node)}><Trash2 size={14} />{kind.remove.label}</button>}
        <button type="button" className="btn" onClick={() => useUi.setState({ selected: members, selection: members[members.length - 1] ?? null })}><MousePointer2 size={14} />Select members</button>
        <button type="button" className="btn" data-action="group-manager" title="Every group, visible, grey or invisible, in the project and in this view" onClick={() => openGroupManager()}><Group size={14} />Group Manager</button>
        {instances.length > 0 && <button type="button" className="btn" data-action="component-instances" onClick={() => useUi.setState({ selected: instances, selection: node.id })}><Copy size={14} />Select instances</button>}
        {instances.length > 0 && <button type="button" className="btn" data-action="component-detail" title="Select the 2D drafting drawn on a plan, a section or an elevation with this instance: every instance draws it" onClick={() => void addToDetailSet()}><PenLine size={14} />Add to detail set</button>}
        {instances.length > 1 && <button type="button" className="btn" data-action="component-unique" title="This instance goes its own way; the others stay as they are" onClick={() => void execute('component.makeUnique', { id: node.id })}><Unlink size={14} />Make unique</button>}
        {/* An imported IFC's group keeps its file: a lighter copy of it, its GlobalIds and properties the same (docs/ifc-optimize.md). */}
        {isDesktop() && typeof node.props.source === 'string' && /\.ifc(zip)?$/i.test(node.props.source) && (
          <button type="button" className="btn" data-group="optimize" title={node.props.source} onClick={() => openOptimize([{ name: fileName(node.props.source as string), path: node.props.source as string }])}><Feather size={14} />Optimize the source file…</button>
        )}
      </div>
    </>
  );
}

/** What `group.class` answers: the group's class (its component's for an instance), its type, and the classes a group may take. */
export interface GroupClassInfo {
  class: string | null;
  predefinedType: string | null;
  typeName: string | null;
  component: string | null;
  componentName: string | null;
  offered: { class: string; label: string; predefined: string[] }[];
}

/** The IFC class a group is given (none: a group), its predefined type and its type's name: one undo step each change. */
function GroupClass({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const [info, setInfo] = useState<GroupClassInfo | null>(null);
  const [typeName, setTypeName] = useState('');
  useEffect(() => {
    let live = true;
    void query<GroupClassInfo>('group.class', { id: node.id }).then((i) => { if (live && i) { setInfo(i); setTypeName(i.typeName ?? ''); } });
    return () => { live = false; };
  }, [node.id, version]);
  if (!info) return null;
  const set = (args: Record<string, unknown>) => void execute('group.setClass', { id: node.id, ...args });
  const offered = info.offered.find((o) => o.class === info.class);
  const options = info.class && !offered ? [...info.offered, { class: info.class, label: info.class.replace(/^Ifc/, ''), predefined: [] }] : info.offered;
  return (
    <>
      <dl className="fields">
        <dt>IFC class</dt>
        <dd>
          <select data-field="group-class" value={info.class ?? ''} disabled={!node.editable} title="Given a class, the group is one element of it: schedules list it once and the IFC export writes it as one element, its members its body" onChange={(e) => set({ class: e.target.value || null })}>
            <option value="">None (a group)</option>
            {options.map((o) => <option key={o.class} value={o.class}>{o.label}</option>)}
          </select>
        </dd>
        {info.class && (offered?.predefined.length ?? 0) > 0 && <>
          <dt>Predefined type</dt>
          <dd>
            <select data-field="group-predefined" value={info.predefinedType ?? ''} disabled={!node.editable} onChange={(e) => set({ class: info.class, predefinedType: e.target.value || null })}>
              <option value="">Not defined</option>
              {offered!.predefined.map((p) => <option key={p} value={p} data-no-i18n>{p}</option>)}
            </select>
          </dd>
        </>}
        {info.class && (info.component
          ? <><dt>Type</dt><dd className="ro" title="An instance's type is its component's name: rename it in Manage → Components"><span data-no-i18n>{info.componentName}</span></dd></>
          : <><dt>Type</dt><dd><input data-field="group-type" value={typeName} placeholder={node.name} disabled={!node.editable} onChange={(e) => setTypeName(e.target.value)}
            onBlur={(e) => { if (e.target.value !== (info.typeName ?? '')) set({ class: info.class, typeName: e.target.value }); }}
            onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} /></dd></>)}
      </dl>
      {info.class && <p className="muted small pad">{info.component ? 'Every instance of the component is one element of this class in schedules and in IFC.' : 'One element of this class in schedules and in IFC: its members are its body.'}</p>}
    </>
  );
}
