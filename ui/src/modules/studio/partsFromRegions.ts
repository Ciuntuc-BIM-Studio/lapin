/**
 * Make parts from regions (docs/plan-sketch-regions-parts.md §3, stage R3): regions of a plan's lines picked by the one rule
 * (regionPicks.ts), gathered in groups with G, then what they make: a part each (EACH), one part with a body each (ONE), a part per
 * group (GROUPS), or bodies added to the part selected (INTO); PUBlish makes the plan's driving dimensions the parts' parameters.
 * The parts stay linked to the lines: moving them rebuilds the parts. Unlink from master and Re-pick regions work on the placed
 * part selected. Each one command, one undo step.
 */

import { notify, useUi } from '../../app/store';
import { t as tr } from '../../i18n';
import { execute, useSession } from '../../engine/session';
import { formatLength, unitName } from '../../engine/unitsStore';
import { cadLog, type Step } from '../../viewport/cad/session';
import { regionsStep } from './extrudeRegions';
import { clearRegionPicks, regionPickArgs, useRegionPicks, type RegionPick } from './regionPicks';

export type PartsHow = 'each' | 'one' | 'groups' | 'into';

/** The groups of picks (by index) from the boundaries G set: each run of picks between two boundaries; empty runs dropped. */
export function groupsOf(count: number, breaks: readonly number[]): number[][] {
  const cuts = [...new Set(breaks.filter((b) => b > 0 && b < count))].sort((a, b) => a - b);
  const out: number[][] = [];
  let from = 0;
  for (const c of [...cuts, count]) {
    if (c > from) out.push(Array.from({ length: c - from }, (_, i) => from + i));
    from = c;
  }
  return out;
}

/** The arguments of studio.partsFromRegions. */
export function partsArgs(picks: readonly RegionPick[], o: { how: PartsHow; depth: number; breaks: readonly number[]; into: string | null; publish: boolean }): Record<string, unknown> {
  const a: Record<string, unknown> = { picks: regionPickArgs(picks), depth: o.depth, how: o.how };
  if (o.how === 'groups') a.groups = groupsOf(picks.length, o.breaks);
  if (o.how === 'into' && o.into) a.partId = o.into;
  if (o.publish) a.publish = 'all';
  return a;
}

const placedPart = (): string | null => {
  const sel = useUi.getState().selection;
  const n = sel ? useSession.getState().nodes.get(sel) : undefined;
  return n?.props.operation === 'part' ? n.id : null;
};

/** MPR: the regions, then what they make and the depth. */
export function partsFromRegionsCommand(): Step {
  const breaks: number[] = [];
  const into = placedPart();
  return regionsStep({
    target: null,
    back: () => { clearRegionPicks(); return null; },
    more: {
      keywords: { G: (again) => { breaks.push(useRegionPicks.getState().picks.length); cadLog(tr('Group {n} started: the next picks go into it.').replace('{n}', String(breaks.length + 1))); return again(); } },
      prompt: () => `; G: new group${breaks.length ? ` (${breaks.length + 1})` : ''}`,
    },
    then: (picks: RegionPick[]) => {
      let how: PartsHow = breaks.length ? 'groups' : 'each';
      let publish = false;
      const run = async (depth: number): Promise<null> => {
        clearRegionPicks();
        const r = await execute('studio.partsFromRegions', partsArgs(picks, { how, depth, breaks, into, publish })) as { parts?: { id: string; instance?: string }[] } | null;
        const parts = r?.parts ?? [];
        if (!parts.length) return null;
        const placed = parts.map((p) => p.instance).filter((x): x is string => !!x);
        if (placed.length) useUi.setState({ selected: placed, selection: placed[0] ?? null });
        notify(how === 'into' ? 'Added to the part: it follows the plan\'s lines.' : parts.length > 1 ? tr('{n} parts made: they follow the plan\'s lines.').replace('{n}', String(parts.length)) : 'The part is made: it follows the plan\'s lines.');
        return null;
      };
      const set = (h: PartsHow) => () => { how = h; return step(); };
      const step = (): Step => ({
        prompt: `Depth (${unitName()}) [EACH: a part each${how === 'each' ? ' ✓' : ''}/ONE: one part, a body each${how === 'one' ? ' ✓' : ''}/GROUPS${how === 'groups' ? ' ✓' : ''}${into ? `/INTO the part selected${how === 'into' ? ' ✓' : ''}` : ''}; PUBlish its dimensions${publish ? ' ✓' : ''}] <${formatLength(0.1)}>`,
        want: 'none',
        keywords: {
          EACH: set('each'), ONE: set('one'), GROUPS: set('groups'), ...(into ? { INTO: set('into') } : {}),
          PUB: () => { publish = !publish; return step(); }, PUBLISH: () => { publish = !publish; return step(); },
        },
        value: (d) => run(d), enter: () => run(0.1),
        escape: () => clearRegionPicks(),
      });
      return step();
    },
  });
}

/** Unlink from master: the placed part selected lets go of its plan's lines. */
export async function unlinkFromMaster(): Promise<void> {
  const id = placedPart();
  if (!id) { notify('Select a placed part that follows a plan\'s lines.'); return; }
  const r = await execute('studio.unlinkPartMaster', { partId: id });
  if (r) notify('The part no longer follows the plan\'s lines: its sketch is its own.');
}

/** REPICK: the selected part's regions picked again on its plan (the body whose region was lost, or the first). */
export function repickCommand(): Step | null {
  const id = placedPart();
  if (!id) { cadLog('Select a placed part that follows a plan\'s lines.'); return null; }
  return regionsStep({
    target: null,
    back: () => { clearRegionPicks(); return null; },
    then: (picks: RegionPick[]) => {
      clearRegionPicks();
      void execute('studio.repickPartRegions', { partId: id, picks: regionPickArgs(picks) }).then((r) => { if (r) notify('The regions are picked again: the part follows them.'); });
      return null;
    },
  });
}
