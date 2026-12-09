/**
 * DIVIDE and MEASUREALONG (in-app report #258, decisions 2200–2202): marks along a drafted line, polyline, arc, circle, ellipse or
 * spline, as CAD's DIVIDE and MEASURE: at equal parts (a count) or every fixed distance from the end nearest the pick (a closed
 * shape from its start). A mark is a small circle (its centre snaps as a centre does; Size in paper mm), or a symbol placed there,
 * turned along the shape with Align. MEASURE and ME are the Measure tool's, so the distance command is MEASUREALONG (MEASUREOUT,
 * DIVIDEBY). The engine finds the points (`drafting.divide`), one undo step.
 */
import { execute } from '../../engine/session';
import { lengthText } from '../../engine/unitsStore';
import { useUi } from '../../app/store';
import { cadLog, registerCommand, useCad, type Step } from '../../viewport/cad/session';
import { tp } from '../../viewport/cad/prompts';
import { t } from '../../i18n';
import { xy } from '../../platform/vec';
import type { Vec2 } from '../../platform/module';

/** How the marks are made, kept while Lapin runs: a circle's size on paper (mm), or a symbol by its name, turned along or not. */
export const divideMarks = { sizeMm: 1, symbol: '' as string, align: false };

/** The arguments `drafting.divide` takes for the marks as they are set. */
export function markArgs(m: typeof divideMarks, layer: string): Record<string, unknown> {
  return m.symbol ? { symbol: m.symbol, align: m.align, layer } : { size: m.sizeMm, layer };
}

/** What the marks are, for the prompt. */
export function marksText(m: typeof divideMarks): string {
  return m.symbol ? tp('symbol {0}{1}', m.symbol, m.align ? `, ${t('aligned')}` : '') : tp('circles of {0} mm', String(m.sizeMm));
}

/** A count typed for DIVIDE: a whole number from 2 up (null: not one). */
export function partsCount(n: number): number | null {
  return Number.isInteger(n) && n >= 2 && n <= 32767 ? n : null;
}

function options(again: () => Step): Record<string, () => Step> {
  const symbol = (): Step => ({
    prompt: t('Symbol name for the marks (Enter: small circles)'), want: 'text',
    text: (s) => { divideMarks.symbol = s.trim(); return again(); },
    enter: () => { divideMarks.symbol = ''; return again(); },
  });
  const size = (): Step => ({
    prompt: tp('Size of a circle mark on paper, in mm <{0}>', String(divideMarks.sizeMm)), want: 'none',
    scalar: (n) => { if (n >= 0.1 && n <= 20) { divideMarks.sizeMm = n; divideMarks.symbol = ''; } else cadLog(t('A mark is 0.1 to 20 mm on paper.')); return again(); },
    enter: () => again(),
  });
  const align = () => { divideMarks.align = !divideMarks.align; return again(); };
  return { SYMBOL: symbol, SY: symbol, SIZE: size, SI: size, ALIGN: align, AL: align };
}

async function run(id: string, args: Record<string, unknown>): Promise<void> {
  const r = await execute('drafting.divide', { id, ...args, ...markArgs(divideMarks, useCad.getState().layer) }) as { ids?: string[] } | null;
  if (!r?.ids) return;
  useUi.setState({ selected: r.ids, selection: r.ids[r.ids.length - 1] ?? null });
  cadLog(r.ids.length === 1 ? t('1 mark placed.') : tp('{0} marks placed.', String(r.ids.length)));
}

/** DIVIDE (DIV): the shape, then into how many equal parts. */
function divide(): Step {
  const pick = (): Step => ({
    prompt: tp('Pick the line, polyline, arc, circle, ellipse or spline to divide ({0}) [Symbol/Size/Align]', marksText(divideMarks)), want: 'pick',
    keywords: options(() => pick()),
    pick: (hit) => {
      const parts = (): Step => ({
        prompt: t('Number of parts'), want: 'none',
        scalar: async (n) => {
          const count = partsCount(n);
          if (count == null) { cadLog(t('Divide into 2 parts or more, a whole number.')); return parts(); }
          await run(hit.id, { count });
          return null;
        },
        enter: () => null,
      });
      return parts();
    },
    enter: () => null,
  });
  return pick();
}

/** MEASUREALONG (MEASUREOUT, DIVIDEBY): the shape (the end nearest the pick is where it starts), then the length of each part. */
function measureAlong(): Step {
  const pick = (): Step => ({
    prompt: tp('Pick the shape to measure along, near the end to start from ({0}) [Symbol/Size/Align]', marksText(divideMarks)), want: 'pick',
    keywords: options(() => pick()),
    pick: (hit, at: Vec2) => {
      const length = (): Step => ({
        prompt: t('Length of each part'), want: 'none',
        value: async (d) => {
          if (!(d > 0)) { cadLog(t('The distance must be above 0.')); return length(); }
          await run(hit.id, { distance: d, from: xy(at) });
          cadLog(tp('Every {0}.', lengthText(d)));
          return null;
        },
        enter: () => null,
      });
      return length();
    },
    enter: () => null,
  });
  return pick();
}

registerCommand({ names: ['DIVIDE', 'DIV'], label: 'Divide', start: divide });
registerCommand({ names: ['MEASUREALONG', 'MEASUREOUT', 'DIVIDEBY'], label: 'Measure along', start: measureAlong });
