/**
 * Constraints where a sketch keeps them (decision 3804, docs/plan-unified-modelling.md §4.5, stage U6): the tools the Draft tab
 * shares with Studio's Constraints group and the sketch bar. **Make driving** turns a Draft dimension on drafted points into the
 * sketch's driving dimension (`studio.makeDriving`), and a sketch's driven dimension into a driving one; **Make driven** the other
 * way (`studio.makeDriven`: a dimension made from a Draft one comes back as it, measuring). **EQ** on a Draft string held on
 * drafted points keeps it equally spaced (`studio.dimensionEq`); on a string on elements it stays EQ's one-off spacing
 * (`drafting.setDimensionEq`, decision 3715); with no string selected it is the Equal constraint (CNEQUAL). **Record constraints**
 * is the switch of `viewport/cad/recordSwitch.ts`. Each is one undo step.
 */

import { CircleDot, CircleOff, Equal, Magnet } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { execute, useSession } from '../../engine/session';
import { notify, useUi } from '../../app/store';
import type { ToolDef } from '../../platform/module';
import { refreshRibbon } from '../../platform/ribbonTick';
import { t } from '../../i18n';
import { parseLength } from '../../engine/unitsStore';
import { tp } from '../../viewport/cad/prompts';
import { cadLog, registerCommand, startCommand, useCad, type Step } from '../../viewport/cad/session';
import { recordPlace, recordsConstraints, switchRecordConstraints } from '../../viewport/cad/recordSwitch';
import { useSketch } from '../../viewport/cad/sketchStore';
import { isDimension } from '../../viewport/cad/constraints';
import { holdsOnDrafts } from '../drafting/dimensionMenu';

export { holdsOnDrafts };

/** A Draft linear or aligned dimension (not an angle, a radius, a level…). */
const isDraftDimension = (n: NodeDto | undefined): n is NodeDto => n?.props.predefinedType === 'DIMENSION' && !n.props.dimKind;

/** Make driving can take this Draft dimension: two points, both on drafted points. */
export const canMakeDriving = (n: NodeDto | undefined): boolean => isDraftDimension(n) && holdsOnDrafts(n) && (n!.props.pts as unknown[]).length === 2;

/** EQ on this string is kept by the sketch: three points or more, every one on a drafted point. */
export const eqIsKept = (n: NodeDto | undefined): boolean => isDraftDimension(n) && holdsOnDrafts(n) && (n!.props.pts as unknown[]).length >= 3;

/** The command EQ runs for a string: kept in a sketch, else the one-off spacing of elements. */
export function eqCommand(n: NodeDto, on: boolean): [string, { id: string; on: boolean }] {
  return [eqIsKept(n) ? 'studio.dimensionEq' : 'drafting.setDimensionEq', { id: n.id, on }];
}

function said(r: unknown, done: string): void {
  const err = useSession.getState().error;
  if (err) notify(err);
  else if (r !== undefined) notify(t(done));
}

/** Make driving on a Draft dimension: the sketch's driving dimension at what it measures (or the value typed). */
export async function makeDriving(id: string, value?: number): Promise<unknown> {
  const r = await execute('studio.makeDriving', { id, ...(value != null ? { value } : {}) });
  said(r, 'Driving dimension: double-click its value to change it; Make driven turns it back into a measuring one.');
  return r;
}

/** Make driven on a sketch's dimension: a Draft dimension again when it was one, else a reference. */
export async function makeDriven(id: string): Promise<unknown> {
  const r = await execute('studio.makeDriven', { id });
  said(r, 'Driven: the dimension only measures now.');
  return r;
}

/** The sketch dimensions selected in the overlay. */
function selectedSketchDimensions(): { id: string; driving: boolean }[] {
  const s = useSketch.getState();
  const all = Object.values(s.views).flatMap((v) => v?.constraints ?? []);
  return all.filter((c) => s.selected.includes(c.id) && isDimension(c.kind)).map((c) => ({ id: c.id, driving: c.driving !== false }));
}

/** DRIVING / DRIVEN: pick a dimension; DRIVING then asks for its value (Enter keeps what it measures). */
function drivingStep(driving: boolean): Step {
  return {
    prompt: driving ? t('Make driving: pick a dimension on drafted points (Esc ends)') : t('Make driven: select a sketch dimension, or Esc'),
    want: 'pick', pickInViews: true,
    pick: () => { cadLog(t('Pick a dimension, not a drafted shape.')); return drivingStep(driving); },
    pickElement: (id) => {
      const n = useSession.getState().nodes.get(id);
      if (!driving) { cadLog(t('Make driven takes a sketch dimension: select it on the sketch, then Make driven.')); return null; }
      if (!canMakeDriving(n)) { cadLog(t('Make driving takes a dimension of two points, each on a drafted line\'s or polyline\'s point.')); return drivingStep(driving); }
      return {
        prompt: t('Value, or Enter to keep what it measures'), want: 'text',
        text: async (input) => {
          // In the project's unit, as every length typed (metres to the engine).
          const v = parseLength(input);
          if (v == null || v <= 0) { cadLog(tp('„{0}” is not a length.', input)); return drivingStep(driving); }
          await makeDriving(id, v);
          return drivingStep(driving);
        },
        enter: async () => { await makeDriving(id); return drivingStep(driving); },
      };
    },
  };
}

registerCommand({ names: ['DRIVING', 'MAKEDRIVING'], label: 'Make driving', start: () => {
  const dims = selectedSketchDimensions().filter((d) => !d.driving);
  if (dims.length) { for (const d of dims) void makeDriving(d.id); return null; }
  return drivingStep(true);
} });
registerCommand({ names: ['DRIVEN', 'MAKEDRIVEN'], label: 'Make driven', start: () => {
  const dims = selectedSketchDimensions().filter((d) => d.driving);
  if (dims.length) { for (const d of dims) void makeDriven(d.id); return null; }
  return drivingStep(false);
} });

/** EQ: the selected Draft string spaced equally (kept in a sketch), on or off; else the Equal constraint's picks. */
function eqStart(): Step | null {
  const { selected } = useUi.getState();
  const nodes = useSession.getState().nodes;
  const strings = selected.map((id) => nodes.get(id)).filter((n): n is NodeDto => isDraftDimension(n) && Array.isArray(n.props.pts) && n.props.pts.length >= 3);
  if (strings.length) {
    for (const n of strings) void execute(...eqCommand(n, n.props.eq !== true));
    return null;
  }
  void startCommand('CNEQUAL');
  return null;
}
registerCommand({ names: ['EQ'], label: 'EQ', start: eqStart });

/** The view the switch is read for: the one drawn on now. */
const here = () => ({ view: useCad.getState().host?.viewId ?? null, role: useCad.getState().role });

export const recordConstraintsTool: ToolDef = {
  id: 'studio.recordConstraints', label: 'Record constraints', icon: Magnet,
  lit: () => { const h = here(); return recordsConstraints(h.view, h.role); },
  run: () => {
    const h = here();
    const on = switchRecordConstraints(h.view, h.role);
    refreshRibbon();
    const where = recordPlace(h.view, h.role) === 'sketch' ? t('in sketches') : t('on plain drafting');
    notify(`${on ? t('Record constraints is on') : t('Record constraints is off')} ${where}.`);
  },
};

export const makeDrivingTool: ToolDef = {
  id: 'studio.makeDriving', label: 'Make driving', icon: CircleDot,
  run: () => {
    const n = useSession.getState().nodes.get(useUi.getState().selected[0] ?? '');
    if (useUi.getState().selected.length === 1 && canMakeDriving(n)) { void makeDriving(n!.id); return; }
    void startCommand('DRIVING');
  },
};

export const makeDrivenTool: ToolDef = { id: 'studio.makeDriven', label: 'Make driven', icon: CircleOff, run: () => void startCommand('DRIVEN') };

export const eqTool: ToolDef = { id: 'studio.eq', label: 'EQ', icon: Equal, run: () => void startCommand('EQ') };
