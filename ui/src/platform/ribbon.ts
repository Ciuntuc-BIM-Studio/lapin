/**
 * The ribbon's tabs from the product's modules: tabs with the same id are one
 * tab (a module adds its groups to another's: phases into Manage), in the
 * order of the lowest `order`; a tab's `include` brings shared groups after
 * its own (core's Modify tools on Architecture and Structure).
 */

import type { LapinModule, RibbonGroupDef, RibbonTabDef, ToolDef } from './module';
import { moduleDiscipline, type Discipline } from './discipline';

/** The shared groups every tab may include that belong to no discipline; any other shared group (Joins) takes the discipline of the tab it is in. */
const GENERAL_SHARED = ['modify', 'groups'];

export function mergeTabs(modules: readonly LapinModule[], orders: Record<string, number> = {}): RibbonTabDef[] {
  const shared: Record<string, RibbonGroupDef> = {};
  for (const m of modules) Object.assign(shared, m.sharedGroups ?? {});
  const byId = new Map<string, RibbonTabDef>();
  // How many groups each module's discipline has in a tab (and none: a general module's): the most is the tab's discipline.
  const votes = new Map<string, Map<Discipline | null, number>>();
  for (const m of modules) for (const t of m.tabs ?? []) {
    const d = moduleDiscipline(m.id);
    const v = votes.get(t.id) ?? votes.set(t.id, new Map()).get(t.id)!;
    v.set(d, (v.get(d) ?? 0) + t.groups.length);
  }
  const tabDiscipline = (id: string): Discipline | null => [...(votes.get(id) ?? [])].sort((a, b) => b[1] - a[1])[0]?.[0] ?? null;
  for (const m of modules) for (const t of m.tabs ?? []) {
    const td = tabDiscipline(t.id);
    const d = td ? (moduleDiscipline(m.id) ?? td) : null;
    const groups = d ? t.groups.map((g) => ({ ...g, discipline: g.discipline ?? d })) : t.groups;
    const had = byId.get(t.id);
    if (!had) { byId.set(t.id, { ...t, groups: [...groups], include: [...(t.include ?? [])] }); continue; }
    // Two modules' groups of one label (Site's Earthworks: the civil module's platforms and the site works' excavation) are one group, as
    // a shared group and a tab's own are (withShared), never two with the same key.
    for (const g of groups) {
      const same = had.groups.findIndex((x) => x.label === g.label);
      if (same < 0) { had.groups.push(g); continue; }
      const o = had.groups[same];
      const fresh = (list: ToolDef[], have: ToolDef[]) => list.filter((t) => !have.some((x) => x.id === t.id));
      had.groups[same] = { ...o, tools: [...o.tools, ...fresh(g.tools, o.tools)], small: [...(o.small ?? []), ...fresh(g.small ?? [], o.small ?? [])], shown: o.shown && g.shown ? () => o.shown!() || g.shown!() : undefined };
    }
    had.order = Math.min(had.order, t.order);
    for (const i of t.include ?? []) if (!had.include!.includes(i)) had.include!.push(i);
  }
  return [...byId.values()]
    .map((t) => ({ ...t, order: orders[t.id] ?? t.order, groups: withShared(placed(t.groups), (t.include ?? []).filter((i) => shared[i]).map((i) => (GENERAL_SHARED.includes(i) ? shared[i] : { ...shared[i], discipline: tabDiscipline(t.id) ?? undefined }))) }))
    .sort((a, b) => a.order - b.order);
}

/**
 * The shared groups after a tab's own. A shared group with the label of one the tab has (Draft's own Modify; Architecture's own Joins)
 * is one group with it: the tab's tools first, then the shared ones. A shared tool the tab already has anywhere (the same label, or one
 * `alsoCalled` says) is left out, so a tab never shows two Move or two Offset buttons, wherever its own is. The shared tools left out
 * stay tools (their ids resolve).
 */
function withShared(own: RibbonGroupDef[], shared: RibbonGroupDef[]): RibbonGroupDef[] {
  const out = [...own];
  const names = (t: ToolDef) => [t.label, ...(t.alsoCalled ?? [])];
  const have = new Set(own.flatMap((g) => [...g.tools, ...(g.small ?? [])].flatMap(names)));
  const fresh = (t: ToolDef) => !names(t).some((n) => have.has(n));
  for (const s of shared) {
    const at = out.findIndex((g) => g.label === s.label);
    const tools = s.tools.filter(fresh), small = (s.small ?? []).filter(fresh);
    for (const t of [...tools, ...small]) names(t).forEach((n) => have.add(n));
    if (at < 0) { if (tools.length + small.length > 0) out.push({ ...s, tools, small }); continue; }
    const g = out[at];
    out[at] = { ...g, tools: [...g.tools, ...tools], small: [...(g.small ?? []), ...small] };
  }
  return out;
}

/** The groups with each that says so (`after`) moved right after the group it names, when the tab has it. */
function placed(groups: RibbonGroupDef[]): RibbonGroupDef[] {
  const out = groups.filter((g) => !g.after || !groups.some((x) => x.label === g.after));
  for (const g of groups) {
    if (!g.after || !out.some((x) => x.label === g.after) || out.includes(g)) continue;
    out.splice(out.findIndex((x) => x.label === g.after) + 1, 0, g);
  }
  return out;
}
