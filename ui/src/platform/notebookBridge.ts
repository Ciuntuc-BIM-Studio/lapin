/**
 * What a document asks of the notebook (docs/plan-python-notebook-2.md §1.6, decision 3505), without the documents depending on
 * the `scripting` module: the module, when the product has it, registers how a notebook's cell is opened and run; a document's
 * result block offers Update only then. A document never runs Python by itself: Update opens the notebook and runs the cell
 * there, with the trust prompt as for any project script.
 */

/** A notebook's cell to open and run: the notebook's key (`project:<script>`) and the cell that writes the result. */
export interface NotebookCellRef { source: string; cell: string }

type Runner = (ref: NotebookCellRef) => Promise<void> | void;

let runner: Runner | null = null;

/** The scripting module's way of opening a notebook and running one of its cells (null: no notebook in this product). */
export function setNotebookRunner(r: Runner | null): void {
  runner = r;
}

/** Whether this product has a notebook to run a result's cell in. */
export const hasNotebook = (): boolean => runner != null;

/** Open the notebook and run the cell: false when the product has no notebook. */
export async function runNotebookCell(ref: NotebookCellRef): Promise<boolean> {
  if (!runner) return false;
  await runner(ref);
  return true;
}
