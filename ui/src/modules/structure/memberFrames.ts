/**
 * Members from lines (docs/plan-members-from-lines.md, decisions 3262–3266): trusses and frames drawn as lines. The tools open
 * Convert to… on the selected drafted lines (the engine's `memberFrame` converter), replace a frame's lines with the drafted
 * lines selected, and make the Member frames schedule; the pure helpers shape what the properties panel shows.
 */

import { Table2, Waypoints, Replace } from 'lucide-react';
import { create } from 'zustand';
import type { ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';

export const FRAME = 'LapinMemberFrame';
export const FRAME_TYPE = 'LapinMemberFrameType';

/** A member as the engine builds it (structure.frameMembers). */
export interface FrameMemberDto {
  key: string; role: string; roleLabel: string; section: unknown; sectionLabel: string; grade: string | null; effectiveGrade: string | null;
  offset: number; rank: number; startJoint: string; endJoint: string; a: [number, number]; b: [number, number];
  length: number; volume: number; problem: string | null;
}

export interface FrameInfo { typeId: string; name: string; kind: string | null; assembly: string | null; grade: string | null; frames: number; members: FrameMemberDto[] }

/** The profiles, grades and roles the engine offers (its catalog `structure.memberFrameProfiles`). */
export interface FrameCatalog { timber: string[]; steel: string[]; grades: string[]; roles: { role: string; label: string }[]; joints: string[] }

export const ROLE_ORDER = ['topChord', 'bottomChord', 'rafter', 'web', 'post', 'brace', 'strut', 'collar', 'purlin', 'member'];

/** The members in the order a truss is read: chords first, then by role, then along the frame (left to right, bottom to top). */
export function memberRows(members: FrameMemberDto[]): FrameMemberDto[] {
  const rank = (r: string) => { const i = ROLE_ORDER.indexOf(r); return i < 0 ? ROLE_ORDER.length : i; };
  const mid = (m: FrameMemberDto) => [(m.a[0] + m.b[0]) / 2, (m.a[1] + m.b[1]) / 2];
  return [...members].sort((p, q) => rank(p.role) - rank(q.role) || mid(p)[0] - mid(q)[0] || mid(p)[1] - mid(q)[1]);
}

/** Totals for the panel: members, their length (m) and volume (m³). */
export function frameTotals(members: FrameMemberDto[]): { count: number; length: number; volume: number } {
  return { count: members.length, length: members.reduce((s, m) => s + m.length, 0), volume: members.reduce((s, m) => s + m.volume, 0) };
}

/** The profiles a member may take: the type's own first (those already used), then timber sizes, then steel names; no repeats. */
export function profileChoices(catalog: FrameCatalog | null, used: string[]): string[] {
  return [...new Set([...used, ...(catalog?.timber ?? []), ...(catalog?.steel ?? [])])];
}

/** A frame whose lines are being edited (Edit lines put them on a view): Replace lines falls back on it when no frame is selected. */
export const useFrameEdit = create<{ frameId: string | null; viewId: string | null }>(() => ({ frameId: null, viewId: null }));

/** Drafted shapes among the ids (lines and polylines on a view). */
const drafted = (ids: string[]) => {
  const nodes = useSession.getState().nodes;
  return ids.filter((id) => { const n = nodes.get(id); return n?.type === 'IfcAnnotation' && typeof n.props.viewId === 'string' && !!n.props.shape; });
};

/** Truss from lines: Convert to… opened on Member frame (truss) with the selected drafted lines of the view in front. */
export const trussFromLines: ToolDef = {
  id: 'structure.trussFromLines', label: 'Truss from lines', icon: Waypoints,
  run: () => {
    if (!drafted(useUi.getState().selected).length) {
      notify('Draw the truss\'s lines with the Draft tools on a section, an elevation or a reference plane, select them, then Truss from lines.');
      return;
    }
    void import('../drafting/convert/convert').then((m) => m.convertSelection('memberFrame'));
  },
};

/** Replace lines: the frame selected (or the one whose lines are being edited) takes the drafted lines selected as its lines. */
export const replaceFrameLines: ToolDef = {
  id: 'structure.replaceFrameLines', label: 'Replace frame lines', icon: Replace,
  run: () => {
    const { selected } = useUi.getState();
    const nodes = useSession.getState().nodes;
    const frameId = selected.find((id) => nodes.get(id)?.type === FRAME) ?? useFrameEdit.getState().frameId;
    const lines = drafted(selected);
    if (!frameId || !nodes.get(frameId)) { notify('Select the member frame and its new lines together, or use Edit lines on the frame first.'); return; }
    if (lines.length < 2) { notify('Select the frame\'s new lines (two or more drafted lines) on a view lying on its plane.'); return; }
    const viewId = nodes.get(lines[0])?.props.viewId as string;
    void execute('structure.replaceFrameLines', { id: frameId, viewId, ids: lines }).then((r) => {
      if (r !== null) { useFrameEdit.setState({ frameId: null, viewId: null }); useUi.setState({ selected: [frameId], selection: frameId }); notify('The frame\'s lines were replaced.'); }
    });
  },
};

/** The Member frames schedule: every frame's members by profile, grade and length. */
export const memberFramesSchedule: ToolDef = {
  id: 'structure.memberFramesSchedule', label: 'Member frames schedule', icon: Table2,
  run: () => void execute('architecture.createSchedule', { kind: 'memberFrames' }).then((r) => { if (r) notify('Member frames schedule made: it is in the project browser, under Schedules.'); }),
};
