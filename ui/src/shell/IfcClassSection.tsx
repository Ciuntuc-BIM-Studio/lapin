/**
 * The IFC group of Properties (forum topic 451, Mike's point 1): the IFC class, predefined type and object type an MEP device, box,
 * run, carrier or their type is written as, for the elements whose module lets them be chosen (`element.ifcClass` answers). The
 * element keeps its own class, role and GlobalId; a typed element takes its type's class (changed on the type), its predefined type
 * may be its own. Its property sets are the Parameters group's, the standard ones of the class chosen offered there.
 */

import { useEffect, useState } from 'react';
import { RotateCcw } from 'lucide-react';
import { Cell } from './cells';
import { execute, query, useSession } from '../engine/session';
import { notify } from '../app/store';
import { promptText } from './prompts';
import { classChange, classIsOwn, isChosen, predefinedOptions, type IfcClassInfo } from './ifcClass';
import { Group } from './PropsGroup';
import type { NodeDto } from '../engine/protocol';

/** What the engine says of the element's IFC class, asked again on every change of the model; null: its class is not chosen here. */
export function useIfcClassInfo(id: string | undefined): IfcClassInfo | null {
  const version = useSession((s) => s.version);
  const [info, setInfo] = useState<IfcClassInfo | null>(null);
  useEffect(() => {
    let live = true;
    if (!id) { setInfo(null); return; }
    void query<IfcClassInfo>('element.ifcClass', { id }).then((r) => { if (live) setInfo(r ?? null); });
    return () => { live = false; };
  }, [id, version]);
  return info;
}

export function IfcClassSection({ node, info: given }: { node: NodeDto; info?: IfcClassInfo | null }) {
  const asked = useIfcClassInfo(given === undefined ? node.id : undefined);
  const info = given === undefined ? asked : given;
  if (!info) return null;
  const set = async (args: Record<string, unknown>) => {
    const r = await execute('element.setIfcClass', { ids: [node.id], ...args }) as { removed?: number } | null;
    if (r?.removed) notify('Standard properties the new class does not take were removed (Undo brings them back).');
  };
  const cls = info.effective.class;
  const pre = info.effective.predefinedType ?? '';
  const options = predefinedOptions(info, cls);
  const pickPredefined = async (p: string) => {
    if (p !== 'USERDEFINED') { void set({ predefinedType: p }); return; }
    const named = (await promptText('What it is (its object type)', info.effective.objectType ?? ''))?.trim();
    if (named) void set({ predefinedType: p, objectType: named });
  };
  const own = classIsOwn(info);
  return (
    <dl className="fields" data-testid="ifc-class">
      <dt title={info.isType ? 'The IFC class its elements are written as (their type as its …Type); the element keeps its role in Lapin' : 'The IFC class it is written as; it keeps its role, ports and GlobalId in Lapin'}>IFC class</dt>
      <dd>
        {own
          ? <select className="cell" data-field="ifc-class" value={cls} onChange={(e) => void set(classChange(info, e.target.value))}>
              {info.classes.map((c) => <option key={c.class} value={c.class} data-no-i18n>{c.class}{c.class === info.native ? ' *' : ''}</option>)}
            </select>
          : <span title={`Its type „${info.type!.name}” says its class: change it on the type`}><span data-no-i18n>{cls}</span> <span className="muted small">· from its type</span></span>}
      </dd>
      {options.length > 0 && (
        <>
          <dt title="IFC's predefined type of the class (USERDEFINED: named by its object type)">Predefined type</dt>
          <dd>
            <select className="cell" data-field="ifc-predefined" value={options.includes(pre) ? pre : 'NOTDEFINED'} onChange={(e) => void pickPredefined(e.target.value)}>
              {options.map((o) => <option key={o} value={o} data-no-i18n>{o}</option>)}
            </select>
          </dd>
        </>
      )}
      {(pre === 'USERDEFINED' || info.own?.objectType) && (
        <>
          <dt title="What it is when its predefined type does not say it (IFC's ObjectType)">Object type</dt>
          <dd><Cell value={info.own?.objectType ?? info.effective.objectType ?? ''} testId="ifc-object-type" onCommit={(t) => void set({ objectType: t.trim() })} /></dd>
        </>
      )}
      {isChosen(info) && (
        <dd className="wide">
          <button type="button" className="btn small" data-action="ifc-class-reset" title={`Written as it is by itself again (${info.type && !info.isType ? info.type.class : info.native})`}
            onClick={() => void set({ class: '', predefinedType: '', objectType: '' })}><RotateCcw size={12} /> Back to its own class</button>
        </dd>
      )}
    </dl>
  );
}

/** The IFC group of an element or of its type, shown only when its class is one to choose. */
export function IfcClassGroup({ node, id = 'ifcClass', label = 'IFC' }: { node: NodeDto; id?: string; label?: string }) {
  const info = useIfcClassInfo(node.id);
  if (!info) return null;
  return <Group id={id} label={label} badge={info.effective.class}><IfcClassSection node={node} info={info} /></Group>;
}
