/**
 * Modify → Light string (the Christmas model's gap 3): copies of the selected placed part (a bulb) hung along a line, one undo step
 * (`studio.lightString`). The dialog (lightStringModel.ts) asks the line, the spacing or the count, a sag between the points for
 * scallops and a thin cable; the line's points are then clicked in a plan (Enter ends them), a line or 3D path is clicked, or a
 * spiral is made round the centre typed (a tree's garland). The string stays one arrangement: Properties → Array changes it, and
 * its copies keep their ids.
 */
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { ask, choiceField, lengthField, numberField, type Field } from '../../shell/AskBox';
import { cadLog, registerCommand, startCommand, useCad, type Step } from '../../viewport/cad/session';
import type { Shape } from '../../viewport/cad/shapes';
import { isPlacedPart } from './families/FamilyTools';
import { checkLight, clickedPoints, lightArgs, lightFieldShown, type Answers } from './lightStringModel';

type Vec2 = { x: number; y: number };

/** The string being set up: the part copied and the dialog's rule, for the command line's steps. */
let job: { id: string; rule: Record<string, unknown>; z: number } | null = null;

async function run(args: Record<string, unknown>): Promise<null> {
  const r = await execute('studio.lightString', args);
  if (!r) cadLog(useSession.getState().error ?? 'The light string could not be made.');
  job = null;
  return null;
}

/** LIGHTSTRING: the line's points clicked one after another; Enter (two at least) hangs the string. */
function pointsStep(): Step {
  const j = job;
  if (!j) return { prompt: 'Select a placed part first', want: 'none', enter: () => null };
  const pts: Vec2[] = [];
  const next = (): Step => ({
    prompt: pts.length < 2 ? 'Click the string\'s next point' : 'Click the next point, or Enter to hang the string',
    want: 'point', base: pts.at(-1) ?? null,
    preview: (c): Shape[] => (pts.length ? [{ type: 'polyline', pts: [...pts, c], closed: false }] : []),
    point: (p) => { pts.push(p); return next(); },
    enter: () => {
      if (pts.length < 2) { cadLog('A string needs two points at least.'); return next(); }
      return run({ id: j.id, ...j.rule, points: clickedPoints(pts, j.z) });
    },
  });
  return next();
}
registerCommand({ names: ['LIGHTSTRING'], label: 'Light string along clicked points', start: pointsStep });

/** LIGHTSTRINGALONG: the line or 3D path the string follows, clicked. */
function alongStep(): Step {
  const j = job;
  if (!j) return { prompt: 'Select a placed part first', want: 'none', enter: () => null };
  const choose = (): Step => ({
    prompt: 'Click the line the string follows (a line, polyline, arc, wall or 3D path)', want: 'select',
    point: (p) => {
      const along = useCad.getState().host?.pickAny(p);
      if (!along || along === j.id) { cadLog('Pick a line, polyline, arc, wall or 3D path.'); return choose(); }
      return run({ id: j.id, ...j.rule, along });
    },
  });
  return choose();
}
registerCommand({ names: ['LIGHTSTRINGALONG'], label: 'Light string along a line', start: alongStep });

/** The dialog, on the selected placed part. */
export async function lightStringSelection(): Promise<void> {
  const nodes = useSession.getState().nodes;
  const id = useUi.getState().selected.find((s) => isPlacedPart(nodes.get(s)));
  if (!id) { notify('Select a placed part (a bulb) first, then Light string.'); return; }
  const inPlan = !!useCad.getState().host && useUi.getState().view !== '3d';
  const fields: Field[] = [
    choiceField('line', 'Line', inPlan ? 'points' : 'spiral', [{ value: 'points', label: 'Points clicked in a plan' }, { value: 'along', label: 'Along a line clicked in a plan' }, { value: 'spiral', label: 'A spiral round an upright axis' }]),
    choiceField('by', 'Copies given by', 'spacing', [{ value: 'spacing', label: 'Their spacing' }, { value: 'count', label: 'Their count' }]),
    lengthField('spacing', 'Spacing', 0.17), numberField('count', 'Copies (with the first)', 50),
    lengthField('z', 'Height of the points', 2),
    lengthField('sag', 'Sag between the points (0: taut)', 0), lengthField('sagEvery', 'Hooks every (0: at the points)', 0),
    choiceField('sagShape', 'Hangs as', 'catenary', [{ value: 'catenary', label: 'A catenary (a real cable)' }, { value: 'parabola', label: 'A parabola' }]),
    lengthField('cx', 'Centre x', 0), lengthField('cy', 'Centre y', 0), lengthField('sz', 'Bottom height', 0.5), lengthField('height', 'Spiral height', 3),
    numberField('turns', 'Turns', 7), lengthField('radius', 'Radius at the bottom', 1.2), lengthField('radiusTop', 'Radius at the top', 0.1),
    lengthField('cable', 'Cable radius (0: no cable)', 0),
  ].map((f) => ({ ...f, show: (v: Record<string, string>) => lightFieldShown(f.key, v) }));
  const r = await ask('Light string', fields, { check: checkLight });
  if (!r) return;
  // Heights typed from the part's level; the engine takes model heights.
  const part = nodes.get(id);
  const level = Number(part?.storeyId ? nodes.get(part.storeyId)?.props.elevation ?? 0 : 0) || 0;
  const rule = lightArgs({ ...r, z: Number(r.z) + level, sz: Number(r.sz) + level } as Answers);
  if (r.line === 'spiral') { await run({ id, ...rule }); return; }
  if (!inPlan) { notify('Open a plan to click the string\'s line in.'); return; }
  job = { id, rule, z: Number(r.z) + level };
  await startCommand(r.line === 'along' ? 'LIGHTSTRINGALONG' : 'LIGHTSTRING');
}

// The command line's Light string: the dialog, on the selection.
registerCommand({ names: ['LIGHTSTRINGS'], label: 'Light string', start: () => { void lightStringSelection(); return null; } });
