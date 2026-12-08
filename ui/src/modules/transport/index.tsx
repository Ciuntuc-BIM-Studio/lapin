/**
 * Transport (docs/plan-elevators.md, testers' reports #54 and #97): elevators in Architecture → Elevators. The Elevator
 * tool puts one down at a click in the style the bar says (the catalogue's twelve kinds or the project's own), from the
 * plan's storey to the highest, and opens its configurator; the Elevator schedule; Shaft openings for floors drawn after.
 * The circular vacuum lifts of report #149 are styles of the same tool.
 */

import { ListOrdered, MoveUpRight, SquareDashed } from 'lucide-react';
import { ElevatorIcon } from '../../icons';
import type { LapinModule, ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { CLASS, elevatorGrips, groupStyles, styleAbout, useElevatorPrefs, type ElevatorStyle, type OwnStyle } from './elevator';
import { activate } from '../../platform/modules';
import { ElevatorSection } from './ElevatorSection';
import { EscalatorSection } from './EscalatorSection';
import { escalatorAbout, escalatorGrips, escalatorOutline, escalatorSize, isConveyor, useEscalatorPrefs, type EscalatorStyle } from './escalator';
import { openConfigurator } from './openConfigurator';
import { lazyPart } from '../../platform/lazyPart';
import { createScheduleOf } from '../../shell/fieldSchedule';
import { phrase } from '../../shell/prompts';

// Fetched the first time each is opened (platform/lazyPart.tsx).
const ElevatorDialog = lazyPart(() => import('./ElevatorDialog').then((m) => m.ElevatorDialog), { title: 'Elevator' });

function useStyles(): { catalogue: ElevatorStyle[]; own: OwnStyle[] } {
  const info = useSession((s) => s.info);
  const nodes = useSession((s) => s.nodes);
  const project = [...nodes.values()].find((n) => n.type === 'IfcProject');
  return {
    catalogue: (info?.catalogs['transport.styles'] as unknown as ElevatorStyle[] | undefined) ?? [],
    own: (project?.props.elevatorStyles as OwnStyle[] | undefined) ?? [],
  };
}

function StyleSelect({ testId }: { testId?: string }) {
  const { catalogue, own } = useStyles();
  const style = useElevatorPrefs((s) => s.style);
  return (
    <select value={style} data-testid={testId} title="The style it puts down" onChange={(e) => useElevatorPrefs.setState({ style: e.target.value })}>
      {own.length > 0 && <optgroup label="Project">{own.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.label}</option>)}</optgroup>}
      {groupStyles(catalogue).map(([g, list]) => <optgroup key={g} label={g}>{list.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}</optgroup>)}
    </select>
  );
}

function ElevatorOptions() {
  const rotation = useElevatorPrefs((s) => s.rotation);
  return (
    <>
      <span className="cad-layer on"><StyleSelect testId="elevator-style" /></span>
      <span className="cad-layer">
        <select value={rotation} data-testid="elevator-rotation" title="Its turn: 0° its doors face down the plan" onChange={(e) => useElevatorPrefs.setState({ rotation: Number(e.target.value) })}>
          {[0, 90, 180, 270].map((a) => <option key={a} value={a}>{a}°</option>)}
        </select>
      </span>
    </>
  );
}

function ElevatorNew() {
  const { catalogue, own } = useStyles();
  const style = useElevatorPrefs((s) => s.style);
  const picked = catalogue.find((s) => s.id === style);
  const mine = own.find((s) => s.id === style);
  return (
    <div className="pad new-element" data-field="new-element" data-i18n-ctx="transport">
      <label className="field-line"><span className="eyebrow">Style</span><StyleSelect /></label>
      {picked && <p className="small">{picked.description}</p>}
      {(picked || mine) && <p className="small" data-no-i18n>{styleAbout(picked?.values ?? mine!.attrs)}</p>}
      <p className="muted small">A click puts the elevator's shaft centre there, from this storey to the highest; its configurator opens.</p>
    </div>
  );
}

const elevator: ToolDef = {
  id: 'transport.elevator', label: 'Elevator', icon: ElevatorIcon, shortcut: 'LF',
  gesture: { kind: 'point' },
  options: ElevatorOptions,
  properties: ElevatorNew,
  complete: async ({ points: [p] }, ctx) => {
    const { style, rotation } = useElevatorPrefs.getState();
    const r = (await ctx.execute('transport.place', { storeyId: ctx.storeyId, x: p.x, y: p.y, rotation, style })) as { id?: string } | null;
    if (r?.id) {
      useUi.setState({ selected: [r.id], selection: r.id, tool: null });
      openConfigurator(r.id);
    }
  },
};

function useEscalatorStyles(): EscalatorStyle[] {
  const info = useSession((s) => s.info);
  return (info?.catalogs['transport.escalatorStyles'] as unknown as EscalatorStyle[] | undefined) ?? [];
}

function EscalatorStyleSelect({ testId }: { testId?: string }) {
  const styles = useEscalatorStyles();
  const style = useEscalatorPrefs((s) => s.style);
  return (
    <select value={style} data-testid={testId} title="The style it puts down" onChange={(e) => useEscalatorPrefs.setState({ style: e.target.value })}>
      {groupStyles(styles).map(([g, list]) => <optgroup key={g} label={g}>{list.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}</optgroup>)}
    </select>
  );
}

function EscalatorNew() {
  const styles = useEscalatorStyles();
  const style = useEscalatorPrefs((s) => s.style);
  const picked = styles.find((s) => s.id === style);
  return (
    <div className="pad new-element" data-field="new-element" data-i18n-ctx="transport">
      <label className="field-line"><span className="eyebrow">Style</span><EscalatorStyleSelect /></label>
      {picked && <p className="small">{picked.description}</p>}
      {picked && <p className="small" data-no-i18n>{escalatorAbout(picked.values)}</p>}
      <p className="muted small">Click its lower end, then the way it climbs: it rises to the storey above (a horizontal walkway: click its two ends).</p>
    </div>
  );
}

/** The rise to the storey above the plan's (0 on the highest). */
function riseAbove(): number {
  const storeys = [...useSession.getState().nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').map((n) => ({ id: n.id, z: Number(n.props.elevation ?? 0) }));
  const here = storeys.find((s) => s.id === useUi.getState().storeyId);
  if (!here) return 0;
  const above = storeys.filter((s) => s.z > here.z + 0.01).sort((a, b) => a.z - b.z)[0];
  return above ? above.z - here.z : 0;
}

const escalator: ToolDef = {
  id: 'transport.escalator', label: 'Escalator', icon: MoveUpRight, shortcut: 'EK',
  gesture: {
    kind: 'twoPoints',
    hint: 'its lower end, then the way it climbs',
    body: ({ a, b }) => {
      const styles = (useSession.getState().info?.catalogs['transport.escalatorStyles'] as unknown as EscalatorStyle[] | undefined) ?? [];
      const s = styles.find((x) => x.id === useEscalatorPrefs.getState().style);
      const values = s?.values ?? { conveyor: 'escalator', stepWidth: 1, inclination: 30, flatSteps: 2 };
      const { length, width } = escalatorSize(values, riseAbove(), Math.hypot(b.x - a.x, b.y - a.y));
      const outline = escalatorOutline(a, b, length, width);
      return [[...outline, outline[0]]];
    },
  },
  options: () => <span className="cad-layer on"><EscalatorStyleSelect testId="escalator-style" /></span>,
  properties: EscalatorNew,
  complete: async ({ points: [a, b] }, ctx) => {
    const { style } = useEscalatorPrefs.getState();
    const r = (await ctx.execute('transport.placeEscalator', { storeyId: ctx.storeyId, x: a.x, y: a.y, x2: b.x, y2: b.y, style })) as { id?: string } | null;
    if (r?.id) useUi.setState({ selected: [r.id], selection: r.id, tool: null });
  },
};

const escalatorSchedule: ToolDef = {
  id: 'transport.escalatorSchedule', label: 'Escalator schedule', icon: ListOrdered,
  run: () => void createScheduleOf('escalators').then((r) => { if (r) notify('Escalator schedule made: it is in the project browser, under Schedules.'); }),
};

const schedule: ToolDef = {
  id: 'transport.schedule', label: 'Elevator schedule', icon: ListOrdered,
  run: () => void createScheduleOf('elevators').then((r) => { if (r) notify('Elevator schedule made: it is in the project browser, under Schedules.'); }),
};

const openings: ToolDef = {
  id: 'transport.syncOpenings', label: 'Shaft openings', icon: SquareDashed,
  // What it did, said (forum topic 421): it seemed to do nothing when every floor was open already.
  run: () => void execute('transport.syncOpenings', {}).then((r) => {
    const x = r as { lifts?: number; made?: number; closed?: number } | null;
    if (!x?.lifts) return;
    notify(x.made || x.closed
      ? phrase('{made} floor opening(s) made and {closed} closed, for {lifts} elevator(s) or escalator(s).', { made: x.made ?? 0, closed: x.closed ?? 0, lifts: x.lifts })
      : phrase('Every floor the shafts pass through is open already: a floor drawn after its elevator is opened here.'));
  }),
};

const transport: LapinModule = {
  id: 'transport',
  name: 'Transport',
  summary: 'Elevators from a configurator of twelve kinds after EN 81-20 and EN 81-70: the shaft over the storeys it serves with its pit, headroom and machine room, the car, the landing doors, the openings in the floors, plans, schedule, cost and IFC; circular vacuum lifts for houses too.',
  tabs: [{
    id: 'architecture', label: 'Architecture', order: 20,
    groups: [{ label: 'Elevators', tools: [elevator, escalator], small: [schedule, escalatorSchedule, openings] }],
  }],
  propertySections: [
    { id: 'elevator', label: 'Elevator', classes: [CLASS], component: ElevatorSection, shows: (n) => !isConveyor(n) },
    { id: 'escalator', label: 'Escalator', classes: [CLASS], component: EscalatorSection, shows: isConveyor },
  ],
  dialogs: { elevator: ElevatorDialog },
  grips: {
    [CLASS]: (node: NodeDto) => {
      if (isConveyor(node)) return escalatorGrips(node);
      const w = Number(node.props.cabinWidth ?? 1.1), d = Number(node.props.cabinDepth ?? 1.4);
      return elevatorGrips(node, Math.max(w, d) / 2 + 0.9);
    },
  },
  similar: {
    [CLASS]: (node: NodeDto) => {
      if (isConveyor(node)) {
        if (typeof node.props.style === 'string') useEscalatorPrefs.setState({ style: node.props.style });
        activate(escalator);
        return;
      }
      if (typeof node.props.style === 'string') useElevatorPrefs.setState({ style: node.props.style, rotation: Number(node.props.rotation ?? 0) });
      activate(elevator);
    },
  },
};

export default transport;
