/**
 * An element of a linked project held apart, selected by its key (`linkId#GlobalId`, docs/plan-federation-chunks.md, S2b): its
 * properties read from the link's source (`link.element`), read-only, as the Properties panel shows them. It belongs to the
 * linked project: changed there (Manage → Links → Open separately), or here once the link is converted to native.
 */

import { Fragment, useEffect, useState } from 'react';
import { Link2 } from 'lucide-react';
import { useUi } from '../../app/store';
import { query } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';

interface LinkedElement {
  id: string; globalId: string; sourceId: string; type: string; predefinedType?: string | null; name: string; typeName?: string | null;
  storey?: string | null; linkId: string; linkName: string; file: string; readOnly: boolean; props: Record<string, unknown>;
}

/** A value as one line: a number rounded, a text, a list's length; null for what does not read as one (an outline, an object). */
function shown(v: unknown): string | null {
  if (typeof v === 'number') return Number.isInteger(v) ? String(v) : v.toFixed(3).replace(/\.?0+$/, '');
  if (typeof v === 'string') return v.length <= 120 ? v : `${v.slice(0, 117)}…`;
  if (typeof v === 'boolean') return v ? 'yes' : 'no';
  return null;
}

export function LinkedElementPanel({ owner, id }: { owner: NodeDto; tag: string; id: string }) {
  const [el, setEl] = useState<LinkedElement | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  useEffect(() => {
    let live = true;
    setEl(null); setProblem(null);
    query<LinkedElement>('link.element', { id }).then((r) => { if (live) setEl(r); }).catch((e: unknown) => { if (live) setProblem(e instanceof Error ? e.message : String(e)); });
    return () => { live = false; };
  }, [id]);
  const attrs = el ? Object.entries(el.props).map(([k, v]) => [k, shown(v)] as const).filter((x): x is readonly [string, string] => x[1] != null) : [];
  return (
    <aside className="panel props" aria-label="Properties" data-testid="linked-element-panel">
      <div className="panel-head">
        <span className="eyebrow">Linked element{el ? <> · <span data-no-i18n>{el.type}</span></> : null}</span>
        <span className="panel-title" data-no-i18n>{el?.name || owner.name}</span>
      </div>
      {problem && <p className="pad hint">{problem}</p>}
      {!el && !problem && <p className="pad hint">Reading the linked element…</p>}
      {el && (
        <>
          <p className="pad hint">Read-only: it belongs to the linked project. Change it there, or convert the link to native.</p>
          <dl className="fields pad">
            {el.typeName && <><dt>Type</dt><dd className="ro" data-no-i18n>{el.typeName}</dd></>}
            {el.storey && <><dt>Storey</dt><dd className="ro" data-no-i18n>{el.storey}</dd></>}
            <dt>Link</dt><dd className="ro" data-no-i18n>{el.linkName}</dd>
            <dt>File</dt><dd className="ro" data-no-i18n>{el.file}</dd>
            <dt>GlobalId</dt><dd className="ro" data-no-i18n>{el.globalId}</dd>
          </dl>
          {attrs.length > 0 && (
            <details className="sect advanced">
              <summary>Attributes</summary>
              <dl className="fields pad">{attrs.map(([k, v]) => <Fragment key={k}><dt data-no-i18n>{k}</dt><dd className="ro" data-no-i18n>{v}</dd></Fragment>)}</dl>
            </details>
          )}
          <div className="pad"><button type="button" className="btn" onClick={() => useUi.setState({ selection: el.linkId, selected: [el.linkId] })}><Link2 size={14} />Select the link</button></div>
        </>
      )}
    </aside>
  );
}
