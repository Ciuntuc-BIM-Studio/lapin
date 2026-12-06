/**
 * A placed symbol's controls (GitHub #69, decision 1373): the clickable spots its definition lays round its insertion point,
 * shown with the copy's grips when it is selected (never printed). A click does one thing to that copy, one undo step: cycles
 * an attribute through its values, toggles one between yes and no, turns the copy or flips it. What each control does is the
 * user's own, set in the symbol's board (Symbol fields → Controls).
 */

import type { NodeDto } from '../../../engine/protocol';
import type { Grip, GripStep, Vec2 } from '../../../platform/module';
import type { SymControl, SymDef } from './symbolModel';

/** Where a point of the symbol (mm) lands for a copy placed at `at`, turned `angle`°, scaled and flipped, `unit` metres a mm. */
export function placedPoint(p: [number, number], pose: { at: Vec2; angle: number; unit: number; flipX: boolean; flipY: boolean }): Vec2 {
  const x = pose.flipX ? -p[0] : p[0], y = pose.flipY ? -p[1] : p[1];
  const a = (pose.angle * Math.PI) / 180, c = Math.cos(a), s = Math.sin(a);
  return { x: pose.at.x + (x * c - y * s) * pose.unit, y: pose.at.y + (x * s + y * c) * pose.unit };
}

const YES = /^(yes|true|on|1)$/i;

/** The one command a click on the control gives for the copy (its attributes' values as they are now). */
export function controlStep(c: SymControl, id: string, values: Record<string, string>, angle: number): GripStep | null {
  switch (c.action) {
    case 'cycle': {
      if (!c.attr || !c.values?.length) return null;
      const now = values[c.attr] ?? '';
      const i = c.values.indexOf(now);
      return { command: 'drafting.setSymbol', args: { id, values: { [c.attr]: c.values[(i + 1) % c.values.length] } } };
    }
    case 'toggle':
      if (!c.attr) return null;
      return { command: 'drafting.setSymbol', args: { id, values: { [c.attr]: YES.test((values[c.attr] ?? '').trim()) ? 'no' : 'yes' } } };
    case 'rotate': return { command: 'drafting.setSymbol', args: { id, angle: (((angle + (c.angle ?? 90)) % 360) + 360) % 360 } };
    case 'flipX': return { command: 'drafting.flipSymbol', args: { ids: [id], axis: 'x' } };
    case 'flipY': return { command: 'drafting.flipSymbol', args: { ids: [id], axis: 'y' } };
  }
  return null;
}

const num = (v: unknown, d: number) => (typeof v === 'number' && Number.isFinite(v) ? v : d);

/** What the control says over it: its own label, else what it does. */
export function controlTitle(c: SymControl): string {
  if (c.label) return c.label;
  switch (c.action) {
    case 'cycle': return `${c.attr}: next value`;
    case 'toggle': return `${c.attr}: on or off`;
    case 'rotate': return `Turn ${c.angle ?? 90}°`;
    case 'flipX': return 'Flip left ↔ right';
    case 'flipY': return 'Flip up ↔ down';
  }
  return '';
}

/** A placed symbol's controls as grips (kind `control`, a click each), in its view; none for one on a sheet or with no controls. */
export function symbolControlGrips(n: NodeDto, nodes: ReadonlyMap<string, NodeDto>): Grip[] {
  if (n.type !== 'IfcAnnotation' || n.props.predefinedType !== 'SYMBOL' || typeof n.props.viewId !== 'string') return [];
  const def = nodes.get(String(n.props.symbolId ?? ''))?.props.def as SymDef | undefined;
  const controls = Array.isArray(def?.controls) ? def!.controls : [];
  if (!controls.length || !Array.isArray(n.props.at)) return [];
  const view = nodes.get(n.props.viewId);
  const mm = num(view?.props.scale, 100) / 1000;
  const scale = num(n.props.scale, 1) > 0 ? num(n.props.scale, 1) : 1;
  const unit = (def!.scale === 'model' ? 0.001 : mm) * scale;
  const at = { x: num((n.props.at as unknown[])[0], 0), y: num((n.props.at as unknown[])[1], 0) };
  const angle = num(n.props.angle, 0);
  const pose = { at, angle, unit, flipX: n.props.flipX === true, flipY: n.props.flipY === true };
  // The copy's values over the definition's defaults.
  const values: Record<string, string> = Object.fromEntries((def!.attributes ?? []).map((a) => [a.key, a.default ?? '']));
  if (n.props.values && typeof n.props.values === 'object') for (const [k, v] of Object.entries(n.props.values as Record<string, unknown>)) values[k] = String(v ?? '');
  return controls.filter((c) => Array.isArray(c.at)).map((c) => ({
    key: `control:${c.id}`, kind: 'control' as const, at: placedPoint(c.at, pose), view: n.props.viewId as string,
    title: controlTitle(c), label: c.label, stretch: false as const,
    click: () => controlStep(c, n.id, values, angle),
  }));
}
