/**
 * The discipline of a tool, for Icon colours (forum topic 439, decision 2510; docs/plan-ui-consolidation.md T7). It is worked
 * out from what the definitions already say, never from a list of tool ids: the module that owns the tool, and for the MEP module
 * the service the tool's own id and name speak of. A tool with a `discipline` of its own keeps it. The general tools (drafting,
 * annotation, view, core, studio, planning, cost, scripts) and every module this table does not know (a premium or a third
 * party's) have none, so a colour always means a discipline and the rest stays as it is.
 */

import { createElement, forwardRef, type ComponentType } from 'react';
import type { LapinModule, ToolDef } from './module';
import type { Icon, IconProps } from '../icons';

export type Discipline = 'architecture' | 'structure' | 'mechanical' | 'electrical' | 'plumbing' | 'civil' | 'fire' | 'telecom';
export const DISCIPLINES: readonly Discipline[] = ['architecture', 'structure', 'mechanical', 'electrical', 'plumbing', 'civil', 'fire', 'telecom'];

/** The discipline of a whole module (null: a general tool, or a module unknown here). */
const OF_MODULE: Record<string, Discipline> = {
  architecture: 'architecture', roofpanels: 'architecture', furniture: 'architecture', earth: 'architecture', transport: 'architecture',
  structure: 'structure', steel: 'structure', wood: 'structure', rebar: 'structure', analysis: 'structure',
  civil: 'civil', sitework: 'civil', garden: 'civil',
};

/** What a MEP tool speaks of, by the words of its id and name; none of them: the module's generic MEP, drawn as mechanical. */
const MEP_WORDS: readonly [Discipline, RegExp][] = [
  ['fire', /fire|detector|smoke|sounder|alarm|sprinkler|hydrant|extinguish|hose ?reel/i],
  ['telecom', /telecom|data|network|comms?\b|phone|antenna|fib(re|er)|ethernet|\bcat ?[5-8]/i],
  ['plumbing', /pipe|plumb|water|drain|sewer|sanit|waste|stack|sink|basin|\bwc\b|toilet|shower|bath|gas|oil|fill ?point|cleanout|tap/i],
  ['electrical', /electr|cable|circuit|outlet|socket|switch|light|lamp|panel|consumer|conduit|tray/i],
  ['mechanical', /duct|air|fan|diffuser|grille|vent|hvac|heat|boiler|radiator|manifold|cool|chiller|damper|ahu/i],
];

/** The discipline of a whole module (null: a general one, MEP too: its tools say theirs). */
export const moduleDiscipline = (moduleId: string): Discipline | null => OF_MODULE[moduleId] ?? null;

/**
 * The icon of a tool as a ribbon group shows it: a tool of a general module (core's Mitre, Butt and Swap in Architecture's Joins) takes
 * the discipline of the group it sits in, so a group is one colour; a tool with a discipline already keeps it. The tool itself is not
 * touched (it is shared by the tabs that offer it, and a group on Structure is Structure's, on Architecture Architecture's).
 */
export const iconInGroup = (icon: Icon, d: Discipline | null | undefined): Icon => (d && !own.has(icon) ? disciplineIcon(icon, d) : icon);

/** The discipline a tool of this module has: its own `discipline`, else by its module (and for MEP, by its service); null for a general tool. */
export function disciplineOf(moduleId: string, tool: Pick<ToolDef, 'id' | 'label' | 'discipline'>): Discipline | null {
  if (tool.discipline) return tool.discipline;
  if (moduleId === 'mep') return MEP_WORDS.find(([, re]) => re.test(`${tool.id} ${tool.label}`))?.[0] ?? 'mechanical';
  return OF_MODULE[moduleId] ?? null;
}

const tagged = new Map<Icon, Map<Discipline, Icon>>();

/** The icon drawn as it was, with `data-discipline` on its svg (theme.css tints it when Icon colours is on). One component per icon and discipline. */
export function disciplineIcon(icon: Icon, d: Discipline): Icon {
  let byD = tagged.get(icon);
  if (!byD) tagged.set(icon, (byD = new Map()));
  let t = byD.get(d);
  if (!t) {
    const Inner = icon as ComponentType<IconProps & { ref?: unknown }>;
    t = forwardRef<SVGSVGElement, IconProps>((props, ref) => createElement(Inner, { ...props, 'data-discipline': d, ref } as IconProps)) as unknown as Icon;
    (t as { displayName?: string }).displayName = `Discipline(${d})`;
    own.add(t);
    byD.set(d, t);
  }
  return t;
}

/** The tags' own components, so an icon is never wrapped twice (a tool shared by two lists is tagged once). */
const own = new WeakSet<object>();

/** Tags a tool's icon in place: a tool is a live object (its gesture, its type, its mode change as it is used), so it is never copied. */
function tagTool(moduleId: string, tool: ToolDef): void {
  const d = disciplineOf(moduleId, tool);
  if (d && !own.has(tool.icon)) tool.icon = disciplineIcon(tool.icon, d);
  tool.items?.forEach((x) => tagTool(moduleId, x));
}

/** Tags the icons of the modules' tools by discipline, in place; a module with none, or an unknown one, is left as it is. Returns them. */
export function withDisciplines<T extends readonly LapinModule[]>(modules: T): T {
  for (const m of modules) {
    if (m.id !== 'mep' && !OF_MODULE[m.id]) continue;
    for (const t of m.tabs ?? []) for (const g of t.groups) { g.tools.forEach((x) => tagTool(m.id, x)); g.small?.forEach((x) => tagTool(m.id, x)); }
    m.hotbar?.forEach((x) => tagTool(m.id, x));
  }
  return modules;
}
