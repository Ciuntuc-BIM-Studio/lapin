/**
 * What an element's ends are attached to (docs/plan-attach-to.md §4.4), in its Properties: per end, the bodies it goes to (a
 * click selects one), or the level, or nothing (it stands at its own height or base); the end's problems as the engine
 * finds them; Detach lets that end go (element.detach, one undo step). Asked of the engine on every change
 * (`element.attachments`), never kept; the classes that attach are the engine's too.
 */

import { useEffect, useState } from 'react';
import { select } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { formatLength } from '../../engine/unitsStore';
import { refreshPropertySections } from '../../platform/modules';

export interface AttachEndDto {
  end: 'top' | 'bottom';
  attached: boolean;
  targets?: { id: string; name?: string | null; gone?: boolean }[];
  level?: { storey: string; offset: number };
  offset?: number;
  mode?: string;
  everyRoof?: boolean;
  result?: { height?: number; base?: number };
  problems?: string[];
}

let classes: Set<string> | null = null;
let asking = false;

/** Whether elements of this class have ends that attach: asked of the engine once, the section shown when it answers. */
export function attachable(type: string): boolean {
  if (classes) return classes.has(type);
  if (!asking) {
    asking = true;
    void query<{ classes?: string[] }>('element.attachments').then((r) => {
      asking = false;
      if (!r?.classes) return;
      classes = new Set(r.classes);
      refreshPropertySections();
    });
  }
  return false;
}
/** For tests: the classes as the engine would answer them. */
export const setAttachableClasses = (c: string[] | null): void => { classes = c ? new Set(c) : null; };

/** What an end goes to, in words: every roof over it, a level (and its offset, apart), or nothing (its own height or base). */
export function endText(e: AttachEndDto, storeyName: (id: string) => string): { text: string; offset: string | null; raw: boolean } {
  if (!e.attached && !e.level) return { text: e.end === 'top' ? 'Its own height' : 'Its own base', offset: null, raw: false };
  if (e.everyRoof) return { text: 'Every roof over it', offset: null, raw: false };
  if (e.level) {
    const named = e.level.storey !== 'above' && e.level.storey !== 'below';
    const text = e.level.storey === 'above' ? 'The storey above' : e.level.storey === 'below' ? 'The storey below' : storeyName(e.level.storey);
    return { text, offset: e.level.offset ? `${e.level.offset > 0 ? '+' : '−'} ${formatLength(Math.abs(e.level.offset))}` : null, raw: named };
  }
  return { text: '', offset: null, raw: false };
}

export function AttachmentsSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const [ends, setEnds] = useState<AttachEndDto[] | null>(null);
  useEffect(() => {
    let live = true;
    void query<{ elements?: { ends?: AttachEndDto[] }[] }>('element.attachments', { id: node.id }).then((r) => { if (live) setEnds(r?.elements?.[0]?.ends ?? null); });
    return () => { live = false; };
  }, [node.id, nodes]);
  if (!ends?.length) return null;
  const storeyName = (id: string) => nodes.get(id)?.name ?? id;
  return (
    <dl className="fields" data-testid="attachments">
      {ends.map((e) => (
        <AttachEnd key={e.end} e={e} node={node} storeyName={storeyName} />
      ))}
    </dl>
  );
}

function AttachEnd({ e, node, storeyName }: { e: AttachEndDto; node: NodeDto; storeyName: (id: string) => string }) {
  const on = e.attached || !!e.level;
  const targets = e.everyRoof ? [] : e.targets ?? [];
  return (
    <>
      <dt title={e.end === 'top' ? 'What its top goes to' : 'What its bottom stands on'}>{e.end === 'top' ? 'Top attached to' : 'Bottom attached to'}</dt>
      <dd className="row" data-attach-end={e.end}>
        <span className="grow small">
          {targets.length > 0
            ? targets.map((x, i) => (
              <span key={x.id}>{i > 0 && ', '}{x.gone
                ? <span className="muted" title="It is no longer in the model">{x.name ?? x.id}</span>
                : <button type="button" className="link" data-attach-target={x.id} title="Select it" onClick={() => select(x.id)}><span data-no-i18n>{x.name ?? x.id}</span></button>}</span>
            ))
            : (() => { const w = endText(e, storeyName); return <span data-attach-text><span {...(w.raw ? { 'data-no-i18n': true } : {})}>{w.text}</span>{w.offset && <span data-no-i18n> {w.offset}</span>}</span>; })()}
        </span>
        {on && e.attached && <button type="button" className="btn mini" data-attach-detach={e.end} disabled={!node.editable} title={e.end === 'top' ? 'It goes back to its own height' : 'It stands on its own base again'} onClick={() => void execute('element.detach', { ids: [node.id], end: e.end })}>Detach</button>}
      </dd>
      {(e.problems ?? []).map((p) => <dd key={p} className="error-text small" data-attach-problem>{p}</dd>)}
    </>
  );
}
