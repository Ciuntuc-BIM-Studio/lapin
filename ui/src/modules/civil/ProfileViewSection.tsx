/**
 * A profile drawing in Properties (docs/plan-site-works.md: a long profile or its cross sections, placed on sheets): changed after
 * it is made, each change one engine command (`civil.updateProfileView`, one undo step), its sheets redrawn from it. A long
 * profile: its scale and vertical exaggeration; cross sections besides: their width either side, every so many metres or at
 * chosen stations.
 */

import type { NodeDto } from '../../engine/protocol';
import { execute } from '../../engine/session';
import { LengthField, NumberField } from '../../shell/cells';

export const PROFILE_VIEW = 'LapinProfileView';

/** Stations typed as a list ("5; 12,5 40"): the numbers in metres, a comma read as the decimal mark; none: an empty list. */
export function parseStations(text: string): number[] {
  return text.split(/[\s;]+/).filter(Boolean).map((x) => Number(x.replace(',', '.'))).filter((x) => Number.isFinite(x) && x >= 0);
}

const update = (id: string, patch: Record<string, unknown>) => execute('civil.updateProfileView', { id, ...patch });

export function ProfileViewSection({ node }: { node: NodeDto }) {
  const cross = node.props.kind === 'cross';
  const ro = !node.editable;
  const stations = Array.isArray(node.props.stations) ? (node.props.stations as number[]) : [];
  const interval = typeof node.props.interval === 'number' ? node.props.interval : null;
  return (
    <dl className="fields" data-field="profile-view">
      <dt>Drawing</dt><dd>{cross ? 'Cross sections' : 'Long profile'}</dd>
      <dt>Scale 1:</dt>
      <dd><NumberField value={Number(node.props.scale ?? (cross ? 100 : 500))} min={1} max={5000} readOnly={ro} testId="profile-view-scale" onCommit={(v) => { if (v != null) void update(node.id, { scale: v }); }} /></dd>
      <dt title="Heights drawn this many times taller than lengths">Vertical exaggeration</dt>
      <dd><NumberField value={Number(node.props.exaggeration ?? (cross ? 1 : 5))} min={1} max={20} suffix="×" readOnly={ro} testId="profile-view-exaggeration" onCommit={(v) => { if (v != null) void update(node.id, { exaggeration: v }); }} /></dd>
      {cross && <>
        <dt title="How far each cross section reaches either side of the line">Width</dt>
        <dd><LengthField metres={Number(node.props.width ?? 10)} min={0.5} readOnly={ro} testId="profile-view-width" onCommit={(v) => { if (v != null) void update(node.id, { width: v }); }} /></dd>
        <dt title="A cross section every so many metres along the line; empty: only the stations below">Every</dt>
        <dd><LengthField metres={interval} blank placeholder="—" min={0.5} readOnly={ro} testId="profile-view-interval" onCommit={(v) => void update(node.id, { interval: v ?? null })} /></dd>
        <dt title="Stations of their own, in metres along the line, separated by spaces or semicolons">Stations</dt>
        <dd><input className="cell" data-field="profile-view-stations" defaultValue={stations.join('; ')} key={stations.join(';')} readOnly={ro} placeholder="—"
          onBlur={(e) => { const next = parseStations(e.target.value); if (next.join(';') !== stations.join(';')) void update(node.id, { stations: next }); }}
          onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} /></dd>
      </>}
    </dl>
  );
}
