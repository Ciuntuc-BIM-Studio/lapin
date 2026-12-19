/**
 * A section's heads and cut line in its properties (forum topic 565): its heads at both ends, the start, the end or none, its
 * cut line drawn whole, as short heavy segments at its ends (a paper length) or not at all, each the project's (Drafting
 * standards) until set (view.sectionMarkLook, one undo step for every section selected). A view may still draw it its own way
 * (right-click → Section marker in this view). With the ends only and one head, the one-sided detail mark of GB/T 50001 fig. 7.2.2.
 */

import type { NodeDto } from '../../../engine/protocol';
import { execute } from '../../../engine/session';
import { Cell } from '../../../shell/cells';
import { parseNumber } from '../../../shell/cellKeys';

export const SECTION_HEADS: [string, string][] = [['both', 'At both ends'], ['start', 'At the start'], ['end', 'At the end'], ['none', 'None']];
export const SECTION_LINES: [string, string][] = [['whole', 'Drawn whole'], ['ends', 'Its ends only'], ['none', 'Not drawn']];
export const DEFAULT_SECTION_LINE_ENDS = 10;

/** What a section says of its heads, its line and its ends' length; null where it takes the project's. */
export function sectionLook(node: NodeDto): { ends: string | null; line: string | null; length: number | null } {
  const p = node.props;
  return {
    ends: SECTION_HEADS.some(([v]) => v === p.markEnds) ? (p.markEnds as string) : null,
    line: SECTION_LINES.some(([v]) => v === p.markLine) ? (p.markLine as string) : null,
    length: typeof p.markLineLength === 'number' ? p.markLineLength : null,
  };
}

/** The command a choice sends: empty for the project's; the length typed in paper mm (empty: the project's), or null when it is not a number. */
export function sectionLookStep(ids: string[], key: 'ends' | 'line' | 'length', value: string): { command: string; args: Record<string, unknown> } | null {
  let v: string | number | null = value.trim() || null;
  if (key === 'length' && v != null) {
    const n = parseNumber(String(v));
    if (n == null || !(n > 0)) return null;
    v = n;
  }
  return { command: 'view.sectionMarkLook', args: { ids, [key]: v } };
}

/** The rows under a section's marker symbols: its heads, its cut line and how long its ends are. */
export function SectionEndsFields({ node, ids }: { node: NodeDto; ids: string[] }) {
  const look = sectionLook(node);
  const send = (key: 'ends' | 'line' | 'length', value: string) => { const s = sectionLookStep(ids, key, value); if (s) void execute(s.command, s.args); };
  return (
    <>
      <dt title="Where the section's heads are drawn: at both ends, at its start, at its end or none; Project's choice: as Drafting standards says">Heads</dt>
      <dd><select className="cell" data-field="section-heads" value={look.ends ?? ''} onChange={(e) => send('ends', e.target.value)}>
        <option value="">Project's choice</option>
        {SECTION_HEADS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
      </select></dd>
      <dt title="How the section's cut line is drawn: whole, as short heavy segments at its ends only (at the ends with a head), or not at all; Project's choice: as Drafting standards says">Cut line</dt>
      <dd><select className="cell" data-field="section-line" value={look.line ?? ''} onChange={(e) => send('line', e.target.value)}>
        <option value="">Project's choice</option>
        {SECTION_LINES.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
      </select></dd>
      <dt title="How long the cut line's ends are drawn when it is drawn as its ends only, in paper mm; empty: the project's (10 mm until set)">Cut line ends (mm)</dt>
      <dd><Cell className="num" testId="section-line-ends" value={look.length == null ? '' : String(look.length)} placeholder="project's"
        onCommit={(t) => send('length', t)} /></dd>
    </>
  );
}
