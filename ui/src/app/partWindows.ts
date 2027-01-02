/**
 * The Parts editor windows seen from the project's window (docs/plan-parts-editor-window.md §2.5, §4.1): opening a part document's
 * window (or bringing it forward), the chips of the open ones in the tabs' row, and the part documents a stopped engine left, which
 * the start screen offers to recover. Kept apart from the Studio module, whose window code (modules/studio/parts/partWindow.ts)
 * uses it, so the shell can show the open parts and recover them in any edition that has the Parts editor.
 */

import { create } from 'zustand';
import { engine } from '../engine/session';
import { isDesktop } from '../engine/files';
import { brand } from '../platform/brand';
import { t as tr } from '../i18n';
import { notify, useUi } from './store';
import { phrase } from '../shell/prompts';
import { summaryLine, type LoadReport } from './partLoadReport';
import { thisPartWindow } from '../engine/partDocument';

/** What `part.open`, `part.list` and the document's events say of a part document. */
export interface PartDocInfo { document: string; name: string; typeId: string; instanceId: string; storeyId: string; sourceTypeId?: string | null; changed?: boolean; existing?: boolean; recovered?: boolean;
  /** The .lapinpart on this computer the document is (opened from it or saved to it; stage P6), else null. */
  path?: string | null }

/** A part document's journal left by an engine that stopped (`part.recoverable`). */
export interface RecoverablePart { file: string; name: string | null; at: string; edits: number; lastEdit: string | null; sourceTypeId?: string | null; path?: string | null }

/** The URL search of a part document's window. */
export function partWindowSearch(info: Pick<PartDocInfo, 'document' | 'instanceId' | 'typeId' | 'storeyId'>): string {
  const q = new URLSearchParams({ document: info.document, instance: info.instanceId, type: info.typeId, storey: info.storeyId });
  return `?${q.toString()}`;
}

/** A part document's window label (desktop) or tab name (browser): one per document. */
export const partWindowLabel = (document: string): string => `part-${document.slice('part:'.length)}`;

/** The browser tabs this page opened, by label: brought forward again without reloading them. */
const tabs = new Map<string, Window>();

/** The window of a part document brought forward, or opened. */
export async function showPartWindow(info: PartDocInfo): Promise<boolean> {
  const label = partWindowLabel(info.document);
  const title = `${brand.name} · ${tr('Parts editor')} · ${info.name}`;
  if (isDesktop()) {
    const { WebviewWindow } = await import('@tauri-apps/api/webviewWindow');
    const open = await WebviewWindow.getByLabel(label);
    if (open) { await open.unminimize().catch(() => undefined); await open.setFocus(); return true; }
    const w = new WebviewWindow(label, { url: `index.html${partWindowSearch(info)}`, title, width: 1280, height: 860,
      // On macOS the app's windows share one tabbing identifier: Window → Merge All Windows makes the part a tab of the main window.
      tabbingIdentifier: 'lapin', dragDropEnabled: false });
    return await new Promise<boolean>((resolve) => {
      void w.once('tauri://created', () => resolve(true));
      void w.once('tauri://error', (e) => { notify(`The Parts editor window could not open: ${String(e.payload)}`); resolve(false); });
    });
  }
  // A browser on the local engine (pnpm dev, the guide): a tab of its own, named after the document. One this page opened is
  // brought forward as it is; otherwise the tab is opened on the document's address (straight away, so it never shows a blank page).
  const had = tabs.get(label);
  if (had && !had.closed) { had.focus(); return true; }
  const url = new URL(window.location.href);
  url.search = partWindowSearch(info);
  const tab = window.open(url.toString(), `lapin-${label}`);
  if (!tab) { notify('The Parts editor window could not open: allow this page to open windows.'); return false; }
  tabs.set(label, tab);
  tab.focus();
  return true;
}

/** What a Parts editor window does in the project's words (set by the window itself): Save (Ctrl+S, File → Save) saves the part. */
export const partWindowActions: { save?: () => Promise<unknown> } = {};

// ------------------------------------------------------------ the open part documents, seen from the project's window

/** The part documents open in the engine, as the project's window last heard (the chips in the tabs' row). */
export const useOpenParts = create<{ documents: PartDocInfo[] }>(() => ({ documents: [] }));

/** The open part documents asked of the engine again. */
export async function refreshOpenParts(): Promise<void> {
  if (thisPartWindow) return;
  try {
    const r = await engine.call<{ documents: PartDocInfo[] }>('part.list');
    useOpenParts.setState({ documents: r.documents ?? [] });
  } catch { useOpenParts.setState({ documents: [] }); }
}

let following = false;
/** The project's window follows the open part documents: told by the engine when one opens, closes, loads or saves, and on focus. */
export function followOpenParts(): void {
  if (following || thisPartWindow) return;
  following = true;
  engine.onEvent('part.documents', (d) => {
    const documents = (d as { documents?: PartDocInfo[] }).documents;
    if (Array.isArray(documents)) useOpenParts.setState({ documents });
  });
  // Load into project's report stays in the project's window after the step (docs/plan-parts-editor-window.md §5.4).
  engine.onEvent('part.loaded', (d) => {
    const line = summaryLine(d as LoadReport);
    useUi.setState({ notice: phrase(line.text, line.vars), noticeStays: !!line.lost });
  });
  window.addEventListener('focus', () => void refreshOpenParts());
  void refreshOpenParts();
}

/** A chip clicked: that part's window brought forward (opened again when it was closed without closing its document). */
export const focusPartWindow = (info: PartDocInfo): Promise<boolean> => showPartWindow(info);

// ------------------------------------------------------------ recovery (the start screen)

/** The part documents' journals left by an engine that stopped. */
export const listRecoverableParts = (): Promise<RecoverablePart[]> =>
  engine.call<{ journals: RecoverablePart[] }>('part.recoverable').then((r) => r.journals ?? []).catch(() => [] as RecoverablePart[]);

/** A part document brought back from its journal, in its own window again. */
export async function recoverPart(file: string): Promise<boolean> {
  let info: PartDocInfo;
  try { info = await engine.call<PartDocInfo>('part.open', { recover: file }); }
  catch (e) { notify(e instanceof Error ? e.message : String(e)); return false; }
  void refreshOpenParts();
  return showPartWindow(info);
}

/** A part document's journal thrown away. */
export const discardRecoverablePart = (file: string) => engine.call('part.discardRecovery', { file });
