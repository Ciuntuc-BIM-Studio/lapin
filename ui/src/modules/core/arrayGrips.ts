/**
 * An array's start and end grips (forum topic 381, decision 1176): shown on the first item still there of an array along a path
 * (where its first and last copies stand: dragged near the path they set the start and end distances, array.update's startAt and
 * endAt) or of a row made between two points (its end, where the last copy's base point goes: the count shared out again, or as
 * many as the spacing fits). Kept apart from the inspector so they are tested alone.
 */
import type { Grip, GripStep } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';

type Vec2 = { x: number; y: number };
interface Item { ids?: string[]; at?: number[] }

const itemsOf = (n: NodeDto): Item[] => (Array.isArray(n.props.items) ? (n.props.items as unknown as Item[]) : []);
const pt = (v: unknown): Vec2 | null => (Array.isArray(v) && v.length >= 2 && v.every((x) => typeof x === 'number') ? { x: v[0] as number, y: v[1] as number } : null);

/** Where the rule put an item's base point: its pose ([x, y, turn°, z]) applied to the array's base point. */
export function placeOf(at: number[] | undefined, base: Vec2): Vec2 {
  const [x = 0, y = 0, turn = 0] = at ?? [];
  const a = (turn * Math.PI) / 180, c = Math.cos(a), s = Math.sin(a);
  return { x: base.x * c - base.y * s + x, y: base.x * s + base.y * c + y };
}

/** The array's grips on one of its elements: only on the first item still there, so a selection of several drags each once. */
export function arrayGrips(node: NodeDto, nodes: Map<string, NodeDto>): Grip[] {
  // The array selected as one (decision 1183), or its first item.
  let arr: NodeDto | null = node.type === 'LapinArray' ? node : null;
  if (!arr) for (const n of nodes.values()) if (n.type === 'LapinArray' && itemsOf(n).some((i) => i.ids?.includes(node.id))) { arr = n; break; }
  if (!arr) return [];
  const items = itemsOf(arr);
  const first = items.find((i) => (i.ids ?? []).some((id) => nodes.has(id)));
  if (arr !== node && (!first || first.ids?.[0] !== node.id)) return [];
  const base = pt(arr.props.base);
  if (!base) return [];
  const id = arr.id;
  const step = (key: 'startAt' | 'endAt') => (to: Vec2): GripStep => ({ command: 'array.update', args: { id, [key]: [to.x, to.y] } });
  if (arr.props.kind === 'path') {
    const last = [...items].reverse().find((i) => i.ids?.length) ?? items[items.length - 1];
    return [
      { key: 'array-start', at: placeOf(items[0]?.at, base), kind: 'end', title: 'Array start: drag along the path', step: step('startAt') },
      { key: 'array-end', at: placeOf(last?.at, base), kind: 'end', title: 'Array end: drag along the path', step: step('endAt') },
    ];
  }
  const fit = Array.isArray(arr.props.fit) ? (arr.props.fit as number[]) : null;
  if ((arr.props.kind ?? 'row') === 'row' && fit) {
    return [{ key: 'array-end', at: { x: base.x + Number(fit[0] ?? 0), y: base.y + Number(fit[1] ?? 0) }, kind: 'end', title: 'Array end: the last copy goes here', step: step('endAt') }];
  }
  return [];
}
