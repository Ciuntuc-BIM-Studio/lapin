/**
 * What Load into project does, as the engine reports it (docs/plan-parts-editor-window.md §5.4, stage P4): `part.loadPreview` before the
 * step and `part.load` after it answer the same report. Here it is turned into the lines the Parts editor window shows before loading
 * (when anything would be lost) and the summary the project's window keeps after. Each line is a phrase with `{…}` places, filled
 * after it is translated (shell/prompts.ts's `phrase`), so a language file holds one phrase, not a sentence built in English.
 */

export interface LoadReport {
  name: string;
  target?: { id: string; name: string; hash: string; uses: number } | null;
  missing?: boolean;
  added: boolean;
  placed: number;
  values: { carried: { from: string; to: string; count: number }[]; dropped: { key: string; why: DropWhy; count: number }[] };
  sizes: { renamed: { from: string; to: string; count: number }[]; removed: { name: string; count: number }[] };
  outOfRange: { id: string; name: string; key: string; problem: string }[];
  notBuilding: { id: string; name: string; reason: string }[];
  resources: { conflicts: ResourceConflict[]; added: { class: string; name: string }[] };
  lossy: boolean;
  conflict?: 'changed' | 'deleted';
  projectName?: string | null;
}

export type DropWhy = 'removed' | 'gone' | 'derived' | 'type' | 'kind';

export interface ResourceConflict { key: string; class: string; name: string; differs: string[]; choice: ResourceChoice }
export type ResourceChoice = 'keep' | 'rename';

/** A line of the report: its phrase, the values of its places, and whether it says something is lost. */
export interface ReportLine { text: string; vars: Record<string, string | number>; lost?: boolean; id?: string }

const WHY: Record<DropWhy, string> = {
  removed: 'Dropped: {n} own value(s) of {key} (the parameter was removed).',
  gone: 'Dropped: {n} own value(s) of {key} (the part no longer has it).',
  derived: 'Dropped: {n} own value(s) of {key} (now worked out by a formula).',
  type: 'Dropped: {n} own value(s) of {key} (now a type parameter).',
  kind: 'Dropped: {n} own value(s) of {key} (they do not fit its new kind).',
};

/** The report's lines, in the order the window shows them. */
export function reportLines(r: LoadReport): ReportLine[] {
  const o: ReportLine[] = [];
  if (r.added) o.push({ text: 'A new part: no placed object changes.', vars: {} });
  else o.push({ text: '{n} placed object(s) updated, their ids kept.', vars: { n: r.placed } });
  for (const c of r.values.carried) o.push({ text: 'Renamed: {from} → {to} ({n} value(s) followed).', vars: { from: c.from, to: c.to, n: c.count } });
  for (const d of r.values.dropped) o.push({ text: WHY[d.why] ?? WHY.gone, vars: { n: d.count, key: d.key }, lost: true });
  for (const s of r.sizes.renamed) o.push({ text: 'Size renamed: {from} → {to} ({n} placed object(s) follow).', vars: { from: s.from, to: s.to, n: s.count } });
  for (const s of r.sizes.removed) o.push({ text: 'Size {name} removed: {n} placed object(s) go back to the defaults.', vars: { name: s.name, n: s.count }, lost: true });
  for (const x of r.outOfRange) o.push({ text: '{name}: {problem} Kept, not clamped.', vars: { name: x.name, problem: x.problem }, lost: true, id: x.id });
  for (const x of r.notBuilding) o.push({ text: '{name} does not build: {reason}', vars: { name: x.name, reason: x.reason }, lost: true, id: x.id });
  for (const x of r.resources.added) o.push({ text: 'Brought into the project: {name}.', vars: { name: x.name } });
  return o;
}

/** Whether the window shows the report before loading: something lost, a resource to decide, or the project's copy changed. */
export const needsReview = (r: LoadReport): boolean => !!r.conflict || r.lossy || r.resources.conflicts.length > 0;

/** The choices sent with Load for the resources in conflict: each as the user set it, else the engine's default (keep the project's). */
export const resourceChoices = (r: LoadReport, chosen: Record<string, ResourceChoice>): Record<string, ResourceChoice> =>
  Object.fromEntries(r.resources.conflicts.map((c) => [c.key, chosen[c.key] ?? c.choice]));

/** The one line the project's window keeps after the step. */
export function summaryLine(r: LoadReport): ReportLine {
  const lost = r.values.dropped.reduce((n, d) => n + d.count, 0) + r.sizes.removed.reduce((n, s) => n + s.count, 0);
  if (r.added) return { text: '„{name}” loaded into the project as a new part.', vars: { name: r.name } };
  if (lost > 0 || r.notBuilding.length > 0)
    return { text: '„{name}” loaded: {n} placed object(s) updated; {lost} value(s) or size(s) dropped, {bad} not building.', vars: { name: r.name, n: r.placed, lost, bad: r.notBuilding.length }, lost: true };
  return { text: '„{name}” loaded: {n} placed object(s) updated.', vars: { name: r.name, n: r.placed } };
}
