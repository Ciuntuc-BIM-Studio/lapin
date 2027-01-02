import type { NodeDto } from '../engine/protocol';

/** What Center on host takes (docs/plan-hosting.md H1): doors, windows and openings in their walls, pieces hosted on a wall's face. */
export function alongHost(selected: readonly string[], nodes: ReadonlyMap<string, NodeDto>): string[] {
  return selected.filter((id) => {
    const n = nodes.get(id);
    if (!n?.editable) return false;
    if (['IfcDoor', 'IfcWindow', 'IfcOpeningElement'].includes(n.type)) return true;
    return typeof n.props.host === 'string' && typeof n.props.hostFace === 'string';
  });
}

