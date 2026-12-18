/**
 * A drafted text's properties (forum topic 148): its style chosen from the project's text styles (by id; a name typed earlier
 * is matched by the engine too), its alignment, its width. Each change is one `element.update`, one undo step.
 */

import { LEADER_ENDS, type LeaderEnd } from '../core/leaderEnds';

export interface StyleEntry { id: string; name: string; height?: number }

/** The text's alignments, as the engine keeps them (`align`); left is the default and is kept as none. */
export const TEXT_ALIGNS = ['left', 'center', 'right'] as const;
export type TextAlign = (typeof TEXT_ALIGNS)[number];
export const TEXT_ALIGN_LABELS: Record<TextAlign, string> = { left: 'Left', center: 'Centre', right: 'Right' };

/** The alignment a text has: its own, else left. */
export function alignOf(v: unknown): TextAlign {
  return v === 'center' || v === 'right' ? v : 'left';
}

/** The `align` attribute for a choice: left (the default) as none. */
export function alignAttr(a: string): TextAlign | null {
  return a === 'center' || a === 'right' ? a : null;
}

/**
 * The style list's options and the one chosen: the project's styles by name, the chosen one by id; a style the text names
 * that the project no longer has (or a name typed before) stays in the list, so the select shows what it holds.
 */
export function styleOptions(styles: StyleEntry[], current: unknown): { value: string; options: { id: string; label: string }[] } {
  const options = styles.map((s) => ({ id: s.id, label: s.height != null ? `${s.name} (${s.height} mm)` : s.name }));
  if (typeof current !== 'string' || !current) return { value: '', options };
  const byId = styles.find((s) => s.id === current);
  if (byId) return { value: byId.id, options };
  const byName = styles.find((s) => s.name.trim().toLowerCase() === current.trim().toLowerCase());
  if (byName) return { value: byName.id, options };
  return { value: current, options: [...options, { id: current, label: current }] };
}

/**
 * Where a text's point is on its box (GitHub issue 95): nine anchors, row then column, as the engine keeps them (`anchor`);
 * none: as it was drawn, the first line's baseline at its alignment's side.
 */
export const TEXT_ANCHORS = ['top-left', 'top-center', 'top-right', 'middle-left', 'middle-center', 'middle-right', 'bottom-left', 'bottom-center', 'bottom-right'] as const;
export type TextAnchor = (typeof TEXT_ANCHORS)[number];
export const TEXT_ANCHOR_LABELS: Record<TextAnchor, string> = {
  'top-left': 'Top left', 'top-center': 'Top centre', 'top-right': 'Top right',
  'middle-left': 'Middle left', 'middle-center': 'Middle centre', 'middle-right': 'Middle right',
  'bottom-left': 'Bottom left', 'bottom-center': 'Bottom centre', 'bottom-right': 'Bottom right',
};

/** The anchor a text has, or null (none: its first line's baseline). */
export function anchorOf(v: unknown): TextAnchor | null {
  return typeof v === 'string' && (TEXT_ANCHORS as readonly string[]).includes(v) ? (v as TextAnchor) : null;
}

/**
 * The attributes for an anchor picked: the anchor, and the alignment taken off so the lines follow the anchor's column
 * (a text anchored top right reads right-justified); picked again, the anchor comes off and the text is as it was drawn.
 */
export function anchorAttrs(current: unknown, picked: TextAnchor): { anchor: TextAnchor | null; align: null } {
  return { anchor: anchorOf(current) === picked ? null : picked, align: null };
}

/** A text's formatting toggles (GitHub issue 95): each its own attribute, on (true) or by its style (none). */
export const TEXT_FORMATS = [
  { key: 'bold', letter: 'B', label: 'Bold' },
  { key: 'italic', letter: 'I', label: 'Italic' },
  { key: 'underline', letter: 'U', label: 'Underline' },
  { key: 'overline', letter: 'O', label: 'Overline' },
  { key: 'strike', letter: 'S', label: 'Strikethrough' },
] as const;

/** A format toggled: on when it was not, off (by the style) when it was. */
export function formatToggle(props: Record<string, unknown>, key: string): Record<string, true | null> {
  return { [key]: props[key] === true ? null : true };
}

/** A leader note's ends (forum topic 560), kept beside the drafting standards in core. */
export { LEADER_ENDS, LEADER_END_LABELS, type LeaderEnd } from '../core/leaderEnds';

/** A note's own leader end as stored: one of the ends, or null (empty: as its text style says). */
export function leaderEndAttr(v: string): LeaderEnd | null {
  return (LEADER_ENDS as readonly string[]).includes(v) ? (v as LeaderEnd) : null;
}

/** Whether a text is a leader note (it has a leader to end). */
export function hasLeader(props: Record<string, unknown>): boolean {
  return Array.isArray(props.leader) && props.leader.length > 0;
}
