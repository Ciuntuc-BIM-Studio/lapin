/**
 * One chain tool for a linear element with a Line / Arc option (audit 2026-11-15, S3), as a polyline's "A": the Wall, the Beam, the
 * Strip footing and the room separation line draw chained straight pieces (each end the start of the next) or, set to Arc, a start, an
 * end and a point the arc passes through. The engine takes the arc's third point (x3, y3). The old Curved … tools stay as tools
 * (`legacyTools`) that open the chain tool already in Arc mode, so a quick slot, My tools or a shortcut naming them keeps working.
 */
import type { ComponentType } from 'react';
import { create } from 'zustand';
import { useUi } from '../../app/store';
import { activate, useToolTick } from '../../platform/modules';
import type { Gesture, ToolContext, ToolDef, ToolInput, Vec2 } from '../../platform/module';
import { circleAsTwoArcs, middle } from '../../viewport/arc';
import type { DrawMethod, DrawMethods, MethodState } from '../../platform/drawMethods';
import { MethodArc3ptIcon, MethodArcCentreIcon, MethodArcTangentIcon, MethodArcTwoTangentsIcon, MethodLineIcon } from '../../icons';

export type ChainMode = 'line' | 'arc' | 'arcCenter' | 'arcTangent' | 'arcTanTanPt';

/**
 * More ways a chain tool draws beside Line and the arcs (GitHub #68: the Wall tool's Rectangle, Circle, Ellipse, Spline and picked
 * lines): their methods, the gesture each takes and what each makes. Their ids are modes of the tool as Line's is.
 */
export interface ChainExtra {
  methods: readonly DrawMethod[];
  gesture: (mode: string) => Gesture;
  complete: (mode: string, input: ToolInput, ctx: ToolContext) => Promise<void> | void;
}

/** The mode each chain tool is in, by its id (a tool not set is in Line). */
const useChain = create<Record<string, string>>(() => ({}));
export const chainMode = (id: string): string => useChain.getState()[id] ?? 'line';
/** A chain tool's mode, as a React hook. */
export const useChainMode = (id: string): string => useChain((s) => s[id] ?? 'line');
export function setChainMode(id: string, mode: ChainMode | string): void {
  useChain.setState({ [id]: mode });
  // Views read the tool's gesture as they draw: they draw again, and a gesture half made starts over (`mode`).
  useToolTick.setState((s) => ({ n: s.n + 1 }));
}


/** The chain tools' methods (forum topic 293), one list for the bar's choice and the methods palette (decision 1021). */
export const CHAIN_METHODS: readonly DrawMethod[] = [
  { id: 'line', label: 'Line', hint: 'Straight pieces, each end the start of the next', icon: MethodLineIcon },
  { id: 'arc', label: 'Arc (3-point)', hint: 'A start, an end and a point the arc passes through', icon: MethodArc3ptIcon },
  { id: 'arcCenter', label: 'Arc / Circle (Centre)', hint: 'Its centre, a start and an end (click the start again for a full circle)', icon: MethodArcCentreIcon },
  { id: 'arcTangent', label: 'Arc (Tangent)', hint: 'A start at an element end, then the end: tangent to what it starts from', icon: MethodArcTangentIcon },
  { id: 'arcTanTanPt', label: 'Arc (2 Tangents + Pt)', hint: 'Two lines it is tangent to, then a point on the arc', icon: MethodArcTwoTangentsIcon },
];

/** A chain tool's methods, read from and set in its mode. */
export function chainMethods(id: string, extra: readonly DrawMethod[] = []): DrawMethods {
  const items = [...CHAIN_METHODS, ...extra];
  const state = (mode: string): MethodState => ({ items, on: [mode] });
  return {
    use: () => state(useChain((s) => s[id] ?? 'line')),
    get: () => state(chainMode(id)),
    choose: (m) => { if (items.some((c) => c.id === m)) setChainMode(id, m); },
  };
}

/** The Line / Arc mode choice in the command line's bar (forum topic 293). */
function ModeOption({ id, extra = [] }: { id: string; extra?: readonly DrawMethod[] }) {
  const mode = useChain((s) => s[id] ?? 'line');
  return (
    <select className={`cad-layer${mode !== 'line' ? ' on' : ''}`} value={mode} data-testid={`chain-mode-${id}`} title="Choose straight line or curve drawing mode (3-point, centre-start-end, tangent, or 2 tangents + point)"
      onChange={(e) => setChainMode(id, e.target.value)}>
      {[...CHAIN_METHODS, ...extra].map((m) => <option key={m.id} value={m.id}>{m.label}</option>)}
    </select>
  );
}

interface ChainSpec extends Omit<ToolDef, 'gesture' | 'complete' | 'options' | 'mode'> {
  /** The straight piece, from a to b; `input`: the gesture's whole input (its points' heights in 3D, a beam's ends there). */
  line: (a: Vec2, b: Vec2, ctx: ToolContext, input?: ToolInput) => Promise<void> | void;
  /** The arc, from a to b through p. */
  arc: (a: Vec2, b: Vec2, p: Vec2, ctx: ToolContext) => Promise<void> | void;
  /** What else the tool lets one choose while it is on, beside the Line / Arc choice. */
  more?: ComponentType;
  /** What the path drawn would build, drawn with it before the click (a wall's body, decision 692). */
  body?: (path: { a: Vec2; b: Vec2; rise: number }) => Vec2[][];
  /** More ways to draw (the Wall tool's shapes and picked lines, GitHub #68). */
  extra?: ChainExtra;
}

/** A chain tool: its gesture and what it makes follow its mode. */
export function chainTool(spec: ChainSpec): ToolDef {
  const { line, arc, more: More, body, extra, ...def } = spec;
  const id = def.id;
  const LINE: Gesture = { kind: 'twoPoints', repeat: true, ...(body ? { body } : {}) };
  const ARC_3PT: Gesture = { kind: 'threePoints', arc: true, chain: true, arcMode: '3pt', ...(body ? { body } : {}) };
  const ARC_CENTER: Gesture = { kind: 'threePoints', arc: true, chain: true, arcMode: 'center', hint: 'pick centre, start point, then end point (click start again for full circle)', ...(body ? { body } : {}) };
  const ARC_TANGENT: Gesture = { kind: 'threePoints', arc: true, chain: true, arcMode: 'tangent', hint: 'pick start at an element end (or continue tangentially), then end point', ...(body ? { body } : {}) };
  const ARC_TTP: Gesture = { kind: 'threePoints', arc: true, arcMode: 'tanTanPt', hint: 'pick first tangent line, second tangent line, then a point on the arc', ...(body ? { body } : {}) };
  const gestureFor = (m: string): Gesture => {
    if (extra?.methods.some((x) => x.id === m)) return extra.gesture(m);
    switch (m) {
      case 'arc': return ARC_3PT;
      case 'arcCenter': return ARC_CENTER;
      case 'arcTangent': return ARC_TANGENT;
      case 'arcTanTanPt': return ARC_TTP;
      default: return LINE;
    }
  };
  const tool: ToolDef = {
    ...def,
    get gesture(): Gesture { return gestureFor(chainMode(id)); },
    mode: () => chainMode(id),
    complete: async (input: ToolInput, ctx: ToolContext) => {
      const m = chainMode(id);
      if (extra?.methods.some((x) => x.id === m)) { await extra.complete(m, input, ctx); return; }
      if (m === 'line') {
        const [a, b] = input.points;
        if (b) await line(a, b, ctx, input);
        return;
      }
      if (m === 'arcCenter' && input.fullCircle && input.points.length >= 2) {
        const pair = circleAsTwoArcs(input.points[0], input.points[1]);
        if (pair) {
          // Its two halves are one edit (one undo step): either both are made or neither. The halves' commands are gathered, then sent as a batch.
          const steps: { command: string; args: Record<string, unknown> }[] = [];
          const gather: ToolContext = { ...ctx, execute: async (command, args) => { steps.push({ command, args: args ?? {} }); return null; } };
          await arc(pair[0].a, pair[0].b, middle(pair[0]), gather);
          await arc(pair[1].a, pair[1].b, middle(pair[1]), gather);
          if (steps.length) await ctx.execute('edit.batch', { steps, label: 'Circle' });
        }
        return;
      }
      const [a, b, p] = input.points;
      if (p) await arc(a, b, p, ctx);
      else if (b) await line(a, b, ctx);
    },
    options: () => <><ModeOption id={id} extra={extra?.methods} />{More && <More />}</>,
    methods: chainMethods(id, extra?.methods),
  };
  return tool;
}

/** An old Curved … tool: the chain tool, switched to Arc. */
export function arcAlias(def: Pick<ToolDef, 'id' | 'label' | 'icon' | 'shortcut'> & Partial<ToolDef>, chain: ToolDef): ToolDef {
  return { ...def, typed: chain.typed, properties: chain.properties, run: () => { setChainMode(chain.id, 'arc'); if (useUi.getState().tool !== chain.id) activate(chain); } };
}
