/**
 * The project's notebook results as the document editor offers them (decision 3505): pure, for the Insert menu and a result
 * block's settings (`notebookResults.tsx`).
 */

import { resultSource } from '../docModel';

/** A result as `scripting.results` lists it. */
export interface ResultInfo { id: string; source: string; script: string; cell: string; at?: string | null; stale: boolean; why?: string[]; sessionOnly?: boolean; count?: number }

/** What a result block may show, by its items' kinds. */
export const RESULT_SHOWS = ['values', 'table', 'chart', 'view', 'md'] as const;
export const SHOW_LABELS: Record<(typeof RESULT_SHOWS)[number], string> = { values: 'Values', table: 'Tables', chart: 'Charts', view: 'Pictures of views', md: 'Markdown text' };

/** A result as the Insert menu offers it: its block's source, whether it can go into a document (the project keeps it), its words. */
export interface ResultChoice { source: string; notebook: string; script: string; id: string; cell: string; at: string | null; stale: boolean; available: boolean }

/** The project's results as the Insert menu lists them: by script, then result id; the session's own marked unavailable. */
export function resultChoices(results: readonly ResultInfo[]): ResultChoice[] {
  return [...results]
    .map((r) => ({
      source: resultSource(r.source, r.id), notebook: r.source, script: r.script, id: r.id, cell: r.cell, at: r.at ?? null,
      stale: r.stale, available: r.source.startsWith('project:') && !r.sessionOnly,
    }))
    .sort((a, b) => Number(b.available) - Number(a.available) || a.script.localeCompare(b.script) || a.id.localeCompare(b.id));
}

/** When a result was made, as a short local date and time. */
export function whenText(at: string | null | undefined): string {
  if (!at) return '';
  const d = new Date(at);
  return Number.isNaN(d.getTime()) ? '' : d.toLocaleString(undefined, { dateStyle: 'short', timeStyle: 'short' });
}
