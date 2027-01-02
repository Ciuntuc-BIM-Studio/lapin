/**
 * What a north arrow does besides showing north, all of it in its right-click menu.
 *
 * - The plan turned by it: its tip is a grip, dragged to where north is to point on the screen and on the sheets, and a double
 *   click puts north up, or the plan back as it was drawn. Only the view turns (`view.setOrientation`): the model, its coordinates
 *   and the project's true north stay as they are.
 * - True north said or corrected: a project with no survey has none until somebody says it, so the first arrow placed asks for it
 *   (sheetAnnotations.tsx), and the menu corrects one that is wrong, shown by two clicks or typed. In a project tied to the map it
 *   turns every map coordinate, so it is asked first.
 */

import { Compass } from 'lucide-react';
import type { Grip, GripStep, GripView, ToolDef, Vec2 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { doubleClickHandlers } from '../../platform/scope';
import { useUi } from '../../app/store';
import { useSession, execute } from '../../engine/session';
import { basePoint, ucsOf, useLocation, useTrueNorth, viewTrueNorth, type LocationDto } from '../../app/location';
import { normalizeDeg, orientationOf } from '../../viewport/orientation';
import { isPaperView } from '../../viewport/paperView';
import { doubleClickEditsOn } from '../../viewport/doubleClickEdit';
import { confirmAction, phrase } from '../../shell/prompts';
import { ask, numberField } from '../../shell/AskBox';
import { registerOwnMenu } from '../../viewport/ownMenu';
import type { MenuItem } from '../../shell/ContextMenu';
import { pt } from '../../viewport/gripKit';

/** How near (degrees) a drag takes north up, or the plan square to its own axes. */
const SNAP = 3;
const deg = (v: Vec2) => (Math.atan2(v.y, v.x) * 180) / Math.PI;

/** How a plan is turned on the screen: the direction it shows to the right (degrees), and whether that is only its true north up. */
export interface PlanTurn { angle: number; byNorth: boolean }

/** `north`: the project's angle to true north. A view's own orientation takes over from true north up. */
export function planTurn(props: Record<string, unknown> | undefined, ucsAngle: number | null, north: number, remembered?: boolean): PlanTurn {
  const own = orientationOf(props?.orientation, ucsAngle === null ? null : { origin: { x: 0, y: 0 }, angle: ucsAngle });
  if (Math.abs(own) > 1e-9) return { angle: own, byNorth: false };
  const byNorth = Math.abs(north) > 1e-9 && viewTrueNorth(props?.trueNorth, remembered);
  return { angle: byNorth ? north : 0, byNorth };
}

/** The command that turns a plan to show `angle` to the right; null when it is turned so already. */
export function turnStep(viewId: string, now: PlanTurn, angle: number): GripStep | null {
  const to = Math.round(normalizeDeg(angle) * 1e6) / 1e6;
  if (Math.abs(normalizeDeg(to - now.angle)) < 1e-6) return null;
  if (Math.abs(to) < 1e-6) return now.byNorth ? { command: 'view.setTrueNorth', args: { id: viewId, on: false } } : { command: 'view.setOrientation', args: { id: viewId, angle: null } };
  return { command: 'view.setOrientation', args: { id: viewId, angle: to } };
}

/** The turn a drag of the tip to `to` asks for, in a project whose true north is `north` from its Y: it then points on the screen where the drag points now. `free`: not taken to north up or the plan's axes. */
export function turnOfDrag(at: Vec2, to: Vec2, north: number, now: number, free = false): number {
  const angle = normalizeDeg(now + 90 + north - deg({ x: to.x - at.x, y: to.y - at.y }));
  if (free) return angle;
  const near = [north, 0, 90, 180, -90].find((a) => Math.abs(normalizeDeg(angle - a)) <= SNAP);
  return near === undefined ? angle : normalizeDeg(near);
}

/** Where the tip stands for a turn: `turnOfDrag` the other way, as far from the middle as `to`. */
export function tipFor(at: Vec2, to: Vec2, north: number, now: number, angle: number): Vec2 {
  const a = ((now + 90 + north - angle) * Math.PI) / 180;
  const r = Math.hypot(to.x - at.x, to.y - at.y);
  return { x: at.x + Math.cos(a) * r, y: at.y + Math.sin(a) * r };
}

/** The plan an arrow is on, and how it is turned now; null on a sheet's paper, where the arrow follows what the sheet shows. */
function planOf(node: NodeDto): { viewId: string; now: PlanTurn; northAngle: number } | null {
  const viewId = node.props.viewId;
  if (node.props.predefinedType !== 'NORTHARROW' || typeof viewId !== 'string' || isPaperView(viewId)) return null;
  const { loc } = useLocation.getState();
  const { northAngle } = basePoint(loc);
  return { viewId, northAngle, now: planTurn(useSession.getState().nodes.get(viewId)?.props, ucsOf(loc)?.angle ?? null, northAngle, useTrueNorth.getState().on[viewId]) };
}

export function northGrip(node: NodeDto, view?: GripView): Grip | null {
  const data = view?.mark?.data as { at?: unknown; tip?: unknown } | undefined;
  const plan = planOf(node);
  const at = pt(data?.at), tip = pt(data?.tip);
  if (!plan || !at || !tip) return null;
  const { viewId, now, northAngle: north } = plan;
  return {
    key: 'north', kind: 'rotate', at: tip, center: at, view: viewId, stretch: false,
    title: 'Drag: turn the view by its north (Shift: any angle) · Double click: north up, or as drawn',
    constrain: (to, free) => tipFor(at, to, north, now.angle, turnOfDrag(at, to, north, now.angle, free)),
    step: (to) => turnStep(viewId, now, turnOfDrag(at, to, north, now.angle, true)),
    guide: (to) => {
      const angle = turnOfDrag(at, to, north, now.angle, true);
      const up = Math.abs(normalizeDeg(angle - north)) < 1e-6;
      return { a: at, b: to, label: up ? phrase('True north up') : `${normalizeDeg(angle).toFixed(1)}°` };
    },
  };
}

/** What a double click on the arrow does: the plan as drawn, when it is turned; else north up. */
export const northToggle = (now: PlanTurn, north: number): number => (Math.abs(now.angle) > 1e-6 ? 0 : north);

doubleClickHandlers.add((id, view) => {
  const node = id ? useSession.getState().nodes.get(id) : undefined;
  const plan = node && view !== '3d' && !useUi.getState().tool && doubleClickEditsOn() ? planOf(node) : null;
  if (!plan) return false;
  const step = turnStep(plan.viewId, plan.now, northToggle(plan.now, plan.northAngle));
  if (step) void execute(step.command, step.args);
  return step !== null;
});

// ------------------------------------------------------------ true north, said or corrected

/** Whether the project is tied to the map, which fixes its true north. */
const tied = (loc: LocationDto): boolean => !!loc.survey || !!loc.tie;

/** Whether something has said the project's true north yet: its tie to the map, or an angle given (0 too). */
export const northKnown = (loc: LocationDto): boolean => tied(loc) || typeof loc.base?.northAngle === 'number';

/** The angle to true north (degrees, anticlockwise from the plan's Y) two points show, from the first towards north; null when they are one. */
export function northFrom(a: Vec2, b: Vec2): number | null {
  const d = { x: b.x - a.x, y: b.y - a.y };
  return Math.hypot(d.x, d.y) < 1e-6 ? null : Math.round(normalizeDeg(deg(d) - 90) * 1e6) / 1e6;
}

/** The project's true north corrected, one undo step; asked first when its tie to the map says it. */
async function correctNorth(angle: number): Promise<void> {
  if (tied(useLocation.getState().loc) && !(await confirmAction('True north comes from the survey or from the project\'s place on the map: changing it turns every map coordinate. Change it all the same?'))) return;
  await execute('project.location', { base: { northAngle: angle } });
}

/** True north shown by two clicks, from the first to the second: along a wall that runs from south to north, or the north arrow of a map laid under the plan. */
export const setNorthTool: ToolDef = {
  id: 'drafting.setNorth', label: 'Set true north', icon: Compass,
  gesture: { kind: 'twoPoints', hint: 'click a point, then another towards true north' },
  complete: async ({ points: [a, b] }) => {
    const angle = a && b ? northFrom(a, b) : null;
    useUi.setState({ tool: null });
    if (angle !== null) await correctNorth(angle);
  },
};

/** The arrow's own entries of the right-click menu: the view turned, true north corrected, the arrow's size. */
export function northItems(node: NodeDto): MenuItem[] {
  const plan = planOf(node);
  const { northAngle } = basePoint(useLocation.getState().loc);
  const items: MenuItem[] = [];
  if (plan) {
    const turn = (angle: number) => { const step = turnStep(plan.viewId, plan.now, angle); if (step) void execute(step.command, step.args); };
    const shows = (angle: number) => Math.abs(normalizeDeg(plan.now.angle - angle)) < 1e-5;
    if (Math.abs(northAngle) > 1e-9) items.push({ label: 'True north up', checked: shows(northAngle), onSelect: () => turn(northAngle) });
    items.push(
      { label: 'View as drawn', checked: shows(0), onSelect: () => {
        // North up in a project whose north is up the drawing: it looks as drawn, and follows a correction until it is set so.
        if (useSession.getState().nodes.get(plan.viewId)?.props.orientation === 0) void execute('view.setOrientation', { id: plan.viewId, angle: null });
        else turn(0);
      } },
      { label: 'Rotate view…', onSelect: async () => {
        const v = await ask('Rotate view', [numberField('angle', 'Direction shown horizontal (° from X)', Math.round(plan.now.angle * 1e6) / 1e6)]);
        if (v && Number.isFinite(Number(v.angle))) turn(Number(v.angle));
      } },
      { label: 'Correct true north: show it with two clicks', onSelect: () => useUi.setState({ tool: setNorthTool.id }) },
    );
  }
  items.push(
    { label: 'Correct true north: type the angle…', onSelect: async () => {
      const v = await ask('Set true north', [numberField('angle', 'True north, anticlockwise from the top of the drawing (°)', Math.round(northAngle * 1e6) / 1e6)]);
      if (v && Number.isFinite(Number(v.angle))) await correctNorth(Number(v.angle));
    } },
    { label: 'Arrow size…', onSelect: async () => {
      const v = await ask('North arrow', [numberField('size', 'Size on paper (mm)', typeof node.props.size === 'number' ? node.props.size : 14)]);
      if (v && Number.isFinite(Number(v.size))) await execute('sheet.updateKey', { id: node.id, size: Number(v.size) });
    } },
  );
  return items;
}

registerOwnMenu((node) => (node.props.predefinedType === 'NORTHARROW' ? northItems(node) : []));
