/**
 * A drafting view holds drawing only (forum topic 619 post 8, decision 5121): its tools draw on the view itself (`ctx.viewId`),
 * while a tool that builds a model element (a wall, a column, a floor) puts it on the active level, which would stand on the Ground
 * floor and show in 3D and on its plan. So a tool completed in a drafting view is given no level, and a command that asks for one
 * is refused with a notice.
 */

export const DRAFTING_VIEW_ONLY_DRAWING = 'A drafting view holds drawing only. Open a plan to place building elements; here use the Draft and Annotate tools.';

/** Whether a command's arguments ask for a level, which a drafting view has none to give (its `storeyId` is empty). */
export function asksForLevel(args: Record<string, unknown> | undefined): boolean {
  return !!args && ('storeyId' in args || 'storey' in args) && !args.storeyId && !args.storey;
}

/** A tool's `execute` for a drafting view: refuses what asks for a level, passes the rest through. */
export function draftingExecute(execute: (command: string, args?: Record<string, unknown>) => Promise<unknown>, refuse: (notice: string) => void) {
  return async (command: string, args?: Record<string, unknown>): Promise<unknown> => {
    if (asksForLevel(args)) { refuse(DRAFTING_VIEW_ONLY_DRAWING); return null; }
    return execute(command, args);
  };
}
