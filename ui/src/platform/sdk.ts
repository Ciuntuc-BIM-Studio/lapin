/**
 * `@lapin/sdk` v1 (docs/plan-extension-modules.md §3.2): the curated façade an extension's interface plug-in uses, the
 * same object published as `globalThis.__lapin.sdk` (host.ts), to which the extension kit maps `import … from '@lapin/sdk'`.
 * A plug-in cannot import the app's files by path, as the modules compiled with it do, so what it may use is listed here
 * and versioned by SDK_VERSION: something added raises the Minor, something changed or gone raises the Major.
 * The names are kept equal with the kit's list (ui/extension-kit/shared.mjs, `SDK_EXPORTS`) by sdk.test.ts.
 *
 * Its first contents are what planning-plus imports (measured on its branches), plus `module(id)`: what an open module
 * exports for extensions (`LapinModule.exports`) and that export's `api` number. Call `module` inside the plug-in's
 * functions and components, not while it loads: the plug-ins load before the module list is complete.
 *
 * 1.1 (decision 952) adds what a connector to another service needs, measured on the Converge IFC extension: `call` (the
 * engine's own calls, failures thrown), `isDesktop`, `pickPath`, `projectTitle`, `notifyProblem`, the progress overlay
 * (`beginProgress`, `endProgress`), `openIfcImport` (a file on this computer into the Import IFC dialog) and the desktop's
 * secure store (`readSecret`, `writeSecret`, `deleteSecret`). A plug-in's File-menu entries are its module's `fileActions`.
 *
 * 1.2 (the garden extension, docs/plan-garden.md) adds the realistic view's detailed vegetation: `addPlantKind` (a kind of
 * plant grown by the plug-in, viewport/vegetation.ts) and `addPlantSource` (a class whose elements are drawn as plants, and the
 * engine query that places them, viewport/plantSources.ts). Each returns what takes it out again.
 *
 * 1.3 (the garden's greenhouses, decision 1137) adds `TypePreview` (modules/core/TypePreview.tsx): a type configurator's
 * preview drawn by the engine (`types.preview`, decision 529), Plan · Section · 3D, of a type class whose module registers an
 * `ITypePreview` (an extension's engine half may), so an extension's configurator shows its type as the model builds it.
 *
 * 1.4 adds `openProject` (a project file on this computer opened in the window the plug-in runs in, as File → Open does it: unsaved
 * work asked about first, the panes and views reset, the file among the recent ones), for an extension that fetches a project from
 * somewhere (the Converge IFC extension's original Lapin file).
 *
 * 1.5 (plant providers, docs/plan-plant-providers.md) adds `addPlantProvider` (viewport/plantProviders.ts): a library that draws
 * the realistic view's plants of the species it accepts with its own geometry and materials, asked in the background while
 * Lapin's own are drawn, instanced by species and seed, its materials compiled with Lapin's lighting and given plain stand-ins
 * for the path tracer; and `plantProfile` / `setPlantProfile` (Mobile, the default, or Game). Taking it out draws Lapin's own again.
 * Before its release it gained (S2) a provider's `generate` / `build` (its prototype as plain data grown in its own Web Worker,
 * viewport/plantData.ts, cached in IndexedDB) with `plantWorker` (the worker's requests and answers), `clearPlantCache` and
 * `plantProviderStats`; and (S5) `addPlantCatalogue` (viewport/plantCatalogues.ts): an extension's species in the planting library's
 * picker, a species chosen copied into the project with the catalogue's tag.
 *
 * 1.6 (docs/plan-3d-mouse.md, option C as a hook) adds navigation providers (viewport/navProviders.ts): `addNavigationProvider`
 * (a device Lapin does not read itself, through a library the extension brings, given the active pane's view: the 3D view's
 * camera as plain numbers to read and set, the model's and the selection's boxes, a hit test, the pointer and the pivot; a
 * plan's, section's, drafting view's or sheet's frame to pan and zoom), `claimNavigation` (while a
 * provider has the device, Lapin's own 3D mouse reading leaves it the motion and the buttons), `navigationActions` and
 * `runNavigationAction` (what the device's buttons can do: the 3D mouse's view actions and every command). Nothing in it knows
 * a device's maker.
 */

import { builtInModules } from './builtInModules';
import { engine, execute, query, useSession } from '../engine/session';
import { LONG_TIMEOUT_MS } from '../engine/client';
import { focusPane, notify, notifyProblem, select, useUi } from '../app/store';
import { t, useLang } from '../i18n';
import { promptText } from '../shell/prompts';
import { FieldPicker } from '../shell/FieldPicker';
import { PendingDialog } from '../modules/core/PendingDialog';
import { isDesktop, openProject as openProjectFile, pickPath, projectTitle, saveFile, safeFileName } from '../engine/files';
import { begin, end, surveyIfc, type ImportMode } from '../engine/ifcImport';
import { isGuest } from '../engine/share';
import { openImportTable } from '../modules/core/tables/tables';
import { extensionModules } from './extensions/plugins';
import { SDK_VERSION, SDK_VERSION_TEXT } from './sdkVersion';
import { secretKeyOf } from './sdkSecrets';
import { addPlantKind } from '../viewport/vegetation';
import { addPlantSource } from '../viewport/plantSources';
import { addPlantProvider, plantProfile, plantProviderStats, setPlantProfile } from '../viewport/plantProviders';
import { plantWorker } from '../viewport/plantWorker';
import { clearPlantCache } from '../viewport/plantCache';
import { addPlantCatalogue } from '../viewport/plantCatalogues';
import { addDepthProvider, depthProviders, addImageTo3DProvider, imageTo3DProviders } from './sculpturalProviders';
import { TypePreview } from '../modules/core/TypePreview';
import { addNavigationProvider, claimNavigation, navigationActions, runNavigationAction } from '../viewport/navProviders';

/** What an open module offers extensions: its `exports` and their `api` number (null: the module is not in this edition). */
export interface ModuleExports { id: string; api: number; exports: Readonly<Record<string, unknown>> }

/** An open module's exports for extensions, or null when this edition does not have the module (asked once the app has started: not while a plug-in loads). */
export function module(id: string): ModuleExports | null {
  const m = [...builtInModules(), ...extensionModules()].find((x) => x.id === id);
  return m ? { id: m.id, api: m.api ?? 1, exports: Object.freeze({ ...(m.exports ?? {}) }) } : null;
}

/**
 * SDK 1.4: the project file at `path` (a `.lapin` on this computer) opened in this window, exactly as File → Open opens it: the
 * user is asked first when the open project has unsaved changes, the views start afresh, the file joins the recent ones, an old
 * project's or an absent module's notice is shown. Desktop only (the browser has no paths), the host's only (a guest of a shared
 * session is refused), and only a file File → Open offers (.lapin, .html, .htm). True when it opened; false when
 * the user kept the open project or it could not be opened (the reason is shown as a notice).
 */
export function openProject(path: string): Promise<boolean> {
  if (!isDesktop()) return Promise.reject(new Error('Opening a project by its path is for the desktop app.'));
  // A guest of a shared session never changes which project the host has open (File → Open is hidden from them, and the
  // engine refuses project.open from the network): said here, before the unsaved-work question.
  if (isGuest()) return Promise.reject(new Error('Only the host can open a project.'));
  if (typeof path !== 'string' || !path.trim()) return Promise.reject(new Error('Which project file?'));
  // Only what File → Open offers (a .lapin, or a Lapin page), so a plug-in cannot hand the engine any other file.
  if (!/\.(lapin|html?)$/i.test(path.trim())) return Promise.reject(new Error(`Not a Lapin project file: ${path}`));
  return openProjectFile(path.trim());
}

/**
 * SDK 1.1: one call to the engine as the app makes it (`doc.query`, `project.exportIfc`, `cancel.long`…), its failure thrown
 * with the engine's reason rather than swallowed as `query` does; `long`: waited for up to ten minutes (a file sent or
 * fetched), not the usual thirty seconds.
 */
export function call<T = unknown>(method: string, params: Record<string, unknown> = {}, options: { long?: boolean } = {}): Promise<T> {
  return engine.call<T>(method, params, options.long ? { timeoutMs: LONG_TIMEOUT_MS } : undefined);
}

/** SDK 1.1: the progress overlay the IFC import shows (a title, a stage, Cancel when `cancel` is given), for a long call. */
export const beginProgress = (title: string, stage: string, cancel?: () => void): void => begin(title, stage, cancel);
export const endProgress = (): void => end();

/**
 * SDK 1.1: an IFC file on this computer handed to Lapin's own Import IFC dialog (looked at first, then the user chooses how it
 * comes in: recognised, as references or linked; `mode` the choice it opens on, `auto` by default).
 */
export const openIfcImport = (file: { name: string; path: string }, mode: ImportMode = 'auto'): Promise<void> => surveyIfc({ name: file.name, path: file.path }, mode);

type Invoke = <T>(cmd: string, args?: Record<string, unknown>) => Promise<T>;
async function shell(): Promise<Invoke | null> {
  if (!isDesktop()) return null;
  return (await import('@tauri-apps/api/core')).invoke as Invoke;
}

/**
 * SDK 1.1: a secret (an access token) kept in the system's secure store (Keychain, Credential Manager, Secret Service) by the
 * desktop app, never in a file: under `ext:<key>`, where `key` starts with the plug-in's module id and a colon
 * (`convergeifc:https://cde.example.com`). Outside the desktop app nothing is kept: `readSecret` gives null, `writeSecret`
 * false. A key of another shape is refused (it throws), by the shell too (desktop/src-tauri `secret_key_allowed`).
 */
export async function readSecret(key: string): Promise<string | null> {
  const k = secretKeyOf(key);
  const invoke = await shell();
  if (!invoke) return null;
  try { return await invoke<string | null>('secret_read', { key: k }); } catch { return null; }
}

/** SDK 1.1: keeps a secret (see readSecret); true when kept, false outside the desktop app; a store that refuses throws. */
export async function writeSecret(key: string, value: string): Promise<boolean> {
  const k = secretKeyOf(key);
  const invoke = await shell();
  if (!invoke) return false;
  await invoke('secret_write', { key: k, value });
  return true;
}

/** SDK 1.1: forgets a secret (see readSecret); a store that refuses throws. */
export async function deleteSecret(key: string): Promise<void> {
  const k = secretKeyOf(key);
  const invoke = await shell();
  if (invoke) await invoke('secret_delete', { key: k });
}

export const sdk = {
  version: SDK_VERSION_TEXT,
  versionParts: SDK_VERSION,
  execute, query, useSession,
  useUi, select, notify, focusPane,
  useLang, t,
  promptText,
  FieldPicker, PendingDialog,
  saveFile, safeFileName,
  openImportTable,
  module,
  // 1.1
  call, isDesktop, pickPath, projectTitle, notifyProblem,
  beginProgress, endProgress, openIfcImport,
  readSecret, writeSecret, deleteSecret,
  // 1.2
  addPlantKind, addPlantSource,
  // 1.3
  TypePreview,
  // 1.4
  openProject,
  // 1.5
  addPlantProvider, plantProfile, setPlantProfile,
  plantWorker, clearPlantCache, plantProviderStats, addPlantCatalogue,
  // 1.6 (navigation hooks)
  addNavigationProvider, claimNavigation, navigationActions, runNavigationAction,
  // 1.6 (sculptural parts AI hooks)
  addDepthProvider, depthProviders, addImageTo3DProvider, imageTo3DProviders,
};

export type LapinSdk = typeof sdk;
