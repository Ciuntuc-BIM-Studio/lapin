/**
 * The one host relation in Properties (docs/plan-hosting.md §2, H4): what an element is hosted by and how (on a wall's face, in its
 * thickness, under a ceiling, on a floor, in a room), with Change side, Detach and Pick host (host.flipSide, host.detach, host.set),
 * each one undo step. An element let go by its host says so on its Why line (element.why: "Unhosted: was on W12").
 */

import { useEffect, useState } from 'react';
import { ArrowLeftRight, Link, Unlink } from 'lucide-react';
import type { NodeDto } from '../engine/protocol';
import { execute, query, useSession } from '../engine/session';
import { LengthField } from './cells';
import { t } from '../i18n';
import { useUi } from '../app/store';

export type HostModeName = 'free' | 'inside' | 'at' | 'room';

/** The mode an element's keys say (the engine's Hosts.ModeOf for the keys it carries; a door's or window's opening is read elsewhere). */
export function hostModeOf(node: NodeDto, host: NodeDto | undefined): HostModeName {
  if (typeof node.props.host !== 'string' || !host) return 'free';
  if (host.type === 'IfcSpace') return 'room';
  return node.props.hostFace === 'inside' ? 'inside' : 'at';
}

/** How it sits on its host, in a few words. */
export function hostHow(node: NodeDto, mode: HostModeName): string {
  if (mode === 'room') return 'in the room';
  const face = String(node.props.hostFace ?? '');
  return face === 'left' || face === 'right' ? 'wall face' : face === 'inside' ? 'in the wall' : face === 'under' ? 'under' : face === 'top' ? 'on top' : '';
}

export function HostRows({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const hostId = typeof node.props.host === 'string' ? node.props.host : null;
  const host = hostId ? nodes.get(hostId) : undefined;
  const mode = hostModeOf(node, host);
  const face = String(node.props.hostFace ?? '');
  const ids = [node.id];
  return (
    <>
      <dt>Host</dt>
      <dd>
        <span className="row" data-host-row data-host-mode={mode} style={{ flexWrap: 'wrap', gap: 4, minWidth: 0 }}>
          {host ? <button type="button" className="link" data-no-i18n onClick={() => useUi.setState({ selected: [host.id], selection: host.id })}>{host.name}</button> : <span className="muted">Free</span>}
          {host && <span className="muted small">{hostHow(node, mode)}</span>}
          {host && (face === 'left' || face === 'right') && (
            <button type="button" className="icon" data-action="host-flip" title="Change side" aria-label="Change side" disabled={!node.editable} onClick={() => void execute('host.flipSide', { ids })}><ArrowLeftRight size={13} /></button>
          )}
          {host
            ? <button type="button" className="icon" data-action="host-detach" title="Detach: free where it stands" aria-label="Detach" disabled={!node.editable} onClick={() => void execute('host.detach', { ids })}><Unlink size={13} /></button>
            : <button type="button" className="icon" data-action="host-pick" title="Pick host: the wall it is on or the room it stands in" aria-label="Pick host" disabled={!node.editable} onClick={() => void execute('host.set', { ids, host: 'auto' })}><Link size={13} /></button>}
        </span>
      </dd>
    </>
  );
}

// ─── The Host section's values (docs/plan-hosting.md H3) ─────────────────────

/** What host.of says of an element hosted along a wall, with its stored references and kept formulas. */
interface HostOfRef {
  id: string; mode: HostModeName; face?: string; faceOffset?: number;
  ref?: { stored?: boolean; along: { from: string; to: string; distance: number }; vertical?: { to: string; distance: number }; span?: [number, number] };
  formulas?: { along?: string; height?: string };
  formulaError?: string;
}

const ALONG_FROM: Record<string, string> = { start: 'Wall start', end: 'Wall end', centre: 'Wall centre', span: 'Clear span start', spanEnd: 'Clear span end' };
const ALONG_TO: Record<string, string> = { start: 'Its start', centre: 'Its centre', end: 'Its end' };
const VERTICAL_TO: Record<string, string> = { bottom: 'Its bottom', centre: 'Its centre', top: 'Its top' };

/** host.of for one element, asked again when the model changes. */
function useHostOf(id: string): HostOfRef | null {
  const nodes = useSession((s) => s.nodes);
  const [of, setOf] = useState<HostOfRef | null>(null);
  useEffect(() => {
    let live = true;
    void query<{ items: HostOfRef[] }>('host.of', { ids: [id] }).then((r) => { if (live) setOf(r?.items?.[0] ?? null); }, () => { if (live) setOf(null); });
    return () => { live = false; };
  }, [id, nodes]);
  return of;
}

/**
 * A formula for a Host field: fx opens it; typed with `=` (host.length, host.clearSpan, host.spanStart, host.spanEnd, self.width,
 * self.height and the element's parameters), Enter works it out into the field once, or with **Keep formula** ticked keeps it and
 * works it out again whenever the host changes (host.setFormula); an empty one takes a kept formula off.
 */
function FormulaButton({ id, field, kept, editable }: { id: string; field: 'along' | 'height'; kept?: string; editable: boolean }) {
  const [open, setOpen] = useState(false);
  const [text, setText] = useState(kept ? `= ${kept}` : '= ');
  const [keep, setKeep] = useState(true);
  useEffect(() => { setText(kept ? `= ${kept}` : '= '); }, [kept]);
  return (
    <>
      <button type="button" className={`icon fx${kept ? ' on' : ''}`} data-action={`host-fx-${field}`} data-kept={kept ? 'true' : undefined} disabled={!editable}
        title={kept ? `${t('Kept formula')}: ${kept}` : t('A formula: worked out once, or kept and worked out again when the host changes')} onClick={() => setOpen((o) => !o)}>fx</button>
      {open && (
        <span className="row host-formula" data-field={`host-formula-${field}`} style={{ flexBasis: '100%', gap: 4 }}>
          <input type="text" value={text} spellCheck={false} data-no-i18n style={{ flex: 1, minWidth: 0 }} onChange={(e) => setText(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Escape') setOpen(false);
              if (e.key !== 'Enter') return;
              e.preventDefault();
              e.stopPropagation();
              e.currentTarget.blur();
              const formula = text.trim().replace(/^=\s*/, '');
              void execute('host.setFormula', { id, field, formula, keep }).then(() => setOpen(false), () => undefined);
            }} />
          <label className="small"><input type="checkbox" data-field={`host-keep-${field}`} checked={keep} onChange={(e) => setKeep(e.target.checked)} /> Keep formula</label>
        </span>
      )}
    </>
  );
}

/**
 * The Host section's values for an element hosted on a wall's face (AutoCAD Architecture's anchor): **Along** (a distance from the
 * wall's start, end or centre, or its clear span's start or end, to the element's start, centre or end), **Within** (off the face)
 * and **Vertical** (its bottom, centre or top over what its height is measured from). The choices are stored on the element
 * (host.setRef), so it keeps the reference it was placed with; a value typed moves it (host.place); fx takes a formula.
 */
export function HostFields({ node }: { node: NodeDto }) {
  const of = useHostOf(node.id);
  if (!of?.ref || (of.mode !== 'at' && of.mode !== 'inside')) return null;
  const id = node.id, ids = [id], ed = node.editable;
  const { along, vertical } = of.ref;
  return (
    <>
      <dt data-i18n-ctx="host">Along</dt>
      <dd>
        <span className="row" data-field="host-along" style={{ flexWrap: 'wrap', gap: 4, minWidth: 0 }}>
          <LengthField metres={along.distance} readOnly={!ed || !!of.formulas?.along} testId="host-along-value" onCommit={(v) => { if (v != null) void execute('host.place', { id, along: v }); }} />
          <select data-field="host-along-from" title="Measured from" value={along.from} disabled={!ed} onChange={(e) => void execute('host.setRef', { ids, along: { from: e.target.value } })}>
            {Object.entries(ALONG_FROM).map(([k, l]) => <option key={k} value={k}>{l}</option>)}
          </select>
          <select data-field="host-along-to" title="Measured to" value={along.to} disabled={!ed} onChange={(e) => void execute('host.setRef', { ids, along: { to: e.target.value } })}>
            {Object.entries(ALONG_TO).map(([k, l]) => <option key={k} value={k}>{l}</option>)}
          </select>
          <FormulaButton id={id} field="along" kept={of.formulas?.along} editable={ed} />
        </span>
      </dd>
      {of.mode === 'at' && (of.face === 'left' || of.face === 'right') && (
        <>
          <dt data-i18n-ctx="host">Within</dt>
          <dd><LengthField metres={of.faceOffset ?? 0} readOnly={!ed} testId="host-within-value" title="Off the wall's face" onCommit={(v) => { if (v != null) void execute('host.place', { id, offset: v }); }} /></dd>
        </>
      )}
      {vertical && (
        <>
          <dt data-i18n-ctx="host">Vertical</dt>
          <dd>
            <span className="row" data-field="host-vertical" style={{ flexWrap: 'wrap', gap: 4, minWidth: 0 }}>
              <LengthField metres={vertical.distance} readOnly={!ed || !!of.formulas?.height} testId="host-vertical-value" onCommit={(v) => { if (v != null) void execute('host.place', { id, height: v }); }} />
              <select data-field="host-vertical-to" title="Measured to" value={vertical.to} disabled={!ed} onChange={(e) => void execute('host.setRef', { ids, vertical: { to: e.target.value } })}>
                {Object.entries(VERTICAL_TO).map(([k, l]) => <option key={k} value={k}>{l}</option>)}
              </select>
              <FormulaButton id={id} field="height" kept={of.formulas?.height} editable={ed} />
            </span>
          </dd>
        </>
      )}
    </>
  );
}
