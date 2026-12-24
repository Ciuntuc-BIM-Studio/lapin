/**
 * Cutter bodies in a Studio solid's or a placed part's Properties (decision 1233, docs/plan-cutter-bodies.md §5): whether it is a
 * cutter (its whole body, or its part's cutter bodies), what it cuts in its assembly (its group) and what cuts it, the parts it may
 * cut ticked, a filter word, what it follows from the carcass it is inserted into, and Insert into: the assembly of a part chosen.
 */

import { useEffect, useState } from 'react';
import { MousePointerClick, Scissors } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { formatLength } from '../../engine/unitsStore';
import { notify, useUi } from '../../app/store';
import { t as tr } from '../../i18n';
import { isInsert } from './families/familyModel';
import { useFamilies } from './families/familyApi';
import { partOf } from './families/FamilyTools';
import { filterArgs, followsLine, isTicked, namesLine, onlyArgs, wholeArgs, type CutterInfo } from './cutterModel';

const said = () => { const e = useSession.getState().error; if (e) notify(e); };

export function CutterSection({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const { families } = useFamilies();
  const [info, setInfo] = useState<CutterInfo | null>(null);
  const [filter, setFilter] = useState('');
  useEffect(() => {
    let live = true;
    void query<CutterInfo>('studio.cutters', { id: node.id }).then((r) => { if (live) { setInfo(r); setFilter(r?.cutFilter ?? ''); } });
    return () => { live = false; };
  }, [node.id, version]);
  if (!info) return null;
  const run = async (command: string, args: Record<string, unknown>) => { await execute(command, args); said(); };
  const select = (id: string) => useUi.setState({ selection: id, selected: [id] });
  // The parts it may be inserted into: placed parts on its storey that are no inserts themselves.
  const myPart = families.find((f) => f.id === partOf(node.id));
  const hosts = isInsert(myPart?.def) ? [...nodes.values()].filter((n) => n.id !== node.id && n.props.operation === 'part' && !isInsert(families.find((f) => f.id === partOf(n.id))?.def)) : [];
  return (
    <dl className="fields" data-section="cutter">
      <dt>Cutter</dt>
      <dd>
        {info.bodies && !info.whole
          ? <span className="row" data-field="cutter-bodies"><Scissors size={11} /><span>{tr('Its part\'s cutter bodies cut its assembly')}</span></span>
          : (
            <label className="row" title="Its whole body takes its volume from the other parts of its group it reaches, as a door cuts its wall; it is drawn as a ghost and counted nowhere.">
              <input type="checkbox" checked={info.whole} data-field="cutter-whole" onChange={(e) => void run('studio.setCutter', wholeArgs(node.id, e.target.checked))} />
              <span>{info.whole ? tr('Cuts its assembly') : tr('Make it a cutter')}</span>
            </label>
          )}
      </dd>
      {info.assembly && (
        <>
          <dt>Assembly</dt>
          <dd className="row"><span data-no-i18n>{info.assembly.name}</span><span className="muted small" data-no-i18n> · {info.assembly.members}</span></dd>
        </>
      )}
      {info.cutter && (
        <>
          <dt>Cuts</dt>
          <dd data-field="cutter-cuts">{info.cuts?.length ? <span data-no-i18n>{namesLine(info.cuts)}</span> : <span className="muted small">{info.assembly ? tr('Nothing it reaches') : tr('Nothing: put it in a group with the parts to cut')}</span>}</dd>
          {(info.candidates?.length ?? 0) > 0 && (
            <>
              <dt>Only</dt>
              <dd className="cutter-only">
                {info.candidates!.map((c) => (
                  <label key={c.id} className="row">
                    <input type="checkbox" checked={isTicked(info, c.id)} data-cutter-only={c.name} onChange={(e) => void run('studio.setCutter', onlyArgs(node.id, info, c.id, e.target.checked))} />
                    <span data-no-i18n>{c.name}</span>
                  </label>
                ))}
              </dd>
            </>
          )}
          <dt title="A word the bodies it cuts have in their name, their part's, their material's or their class (side, Oak…); empty: every body it reaches">Bodies named</dt>
          <dd>
            <input value={filter} data-field="cutter-filter" data-no-i18n placeholder={info.partFilter ?? tr('every body')} onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }}
              onChange={(e) => setFilter(e.target.value)} onBlur={() => { if (filter.trim() !== (info.cutFilter ?? '')) void run('studio.setCutter', filterArgs(node.id, filter)); }} />
          </dd>
        </>
      )}
      {(info.cutBy?.length ?? 0) > 0 && (
        <>
          <dt>Cut by</dt>
          <dd data-field="cutter-cut-by">
            {info.cutBy!.map((c) => (
              <span key={c.id} className="row"><Scissors size={11} /><span data-no-i18n>{c.name}</span>
                <button type="button" className="icon mini" title="Select it" aria-label="Select it" onClick={() => select(c.id)}><MousePointerClick size={12} /></button></span>
            ))}
          </dd>
        </>
      )}
      {(info.follows?.length ?? 0) > 0 && (
        <>
          <dt title="Taken from the carcass it is inserted into, worked out on every change">Follows</dt>
          <dd className="muted small" data-field="cutter-follows" data-no-i18n>{followsLine(info.follows, (m) => formatLength(m))}</dd>
        </>
      )}
      {hosts.length > 0 && (
        <>
          <dt>Insert into</dt>
          <dd>
            <select value="" data-field="cutter-insert" onChange={(e) => { if (e.target.value) void run('studio.insertInto', { id: node.id, hostId: e.target.value }); }}>
              <option value="">{tr('Choose a part…')}</option>
              {hosts.map((h) => <option key={h.id} value={h.id} data-no-i18n>{h.name}</option>)}
            </select>
          </dd>
        </>
      )}
    </dl>
  );
}
