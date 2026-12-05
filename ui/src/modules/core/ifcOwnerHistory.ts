/**
 * The IFC export's owner history (forum topic 387, GitHub issue 138, decision 1198): whether the project writes an
 * IfcOwnerHistory (IfcProject's `ifcOwnerHistory`, project.setIfcOwnerHistory), off unless set. The export dialog starts
 * from it and keeps the choice on the project when the export runs.
 */

import type { NodeDto } from '../../engine/protocol';

export function ownerHistoryOf(nodes: ReadonlyMap<string, NodeDto>): boolean {
  for (const n of nodes.values()) if (n.type === 'IfcProject') return n.props.ifcOwnerHistory === true;
  return false;
}

/** The export's parameter, and the project's setting changed first when the choice differs from it (one undo step). */
export function ownerHistoryRequest(chosen: boolean, saved: boolean): { args: { ownerHistory: boolean }; save: boolean } {
  return { args: { ownerHistory: chosen }, save: chosen !== saved };
}
