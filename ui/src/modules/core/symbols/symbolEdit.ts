/**
 * Editing the symbol a placed symbol is of, from the drawing (in-app idea #291): a double click on it, or Edit symbol… in its
 * right-click menu, opens it in the Symbol Editor. Lapin's own symbols are read only, so the project gets a copy first, the
 * placed symbol (and only it) takes the copy, and the editor opens on that, as the catalogue's "Edit a copy…" does.
 */

import { notify, useUi } from '../../../app/store';
import { t as tr } from '../../../i18n';
import { freeName } from '../titleBlocks/titleBlockModel';
import { createSymbol, getSymbol, listSymbols, setSymbol } from './symbols';
import { symbolsDialog } from './symbolModel';

/** The editor on a symbol of the project (the Symbols dialog, opened on its editor). */
function openEditor(symbolId: string): void {
  symbolsDialog.open = symbolId;
  symbolsDialog.edit = true;
  useUi.setState({ dialog: 'symbols' });
}

/** Opens the symbol of the placed symbol `instanceId` in the editor; a built-in one is copied into the project first. */
export async function editPlacedSymbol(instanceId: string, symbolId: string): Promise<void> {
  const sym = await getSymbol(symbolId);
  if (!sym) { notify('This symbol is not in the project any more.'); return; }
  if (!sym.builtin) { openEditor(symbolId); return; }
  const taken = (await listSymbols(true)).items.map((i) => i.name);
  const made = await createSymbol({ from: symbolId, name: freeName(`${sym.name} (${tr('copy')})`, taken) });
  if (!made?.id) return;
  await setSymbol([instanceId], { symbolId: made.id });
  notify("Lapin's own symbols are read only: this one now uses a copy in the project, opened in the symbol editor.");
  openEditor(made.id);
}
