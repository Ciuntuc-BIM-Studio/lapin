/**
 * The File menu's actions, each with a stable id (file.save), in the menu's sections: what the menu draws and what a
 * module may replace (`replaces.fileActions`, docs/overrides.md) or add to its Import, Export and Collaborate submenus
 * (`fileActions`, decision 952). The keyboard's New, Open, Save and Save as run the
 * same actions, replaced or not.
 */

import type { FileAction, FileMenuSection, LapinModule, ModuleFileAction } from '../platform/module';
import { modules } from '../platform/modules';
import { resolveFileActions } from '../platform/replaces';
import { useUi } from '../app/store';
import { importDxf, importIfc, linkDxf, linkPointCloud, newProject, openProject, saveProject, importFragments, importBos, importSdnf, linkLapin, importMesh, importTrace, importProjectTypes, isDesktop } from '../engine/files';
import { openOptimize } from '../engine/ifcOptimize';
import { engineInBrowser } from '../engine/session';
import { sideloadOff } from '../platform/extensions/moduleKind';
import { hasModule } from '../platform/brand';
import { leave } from '../engine/share';
import { getLatest } from '../engine/remote';
import { cdeActive, useCde } from '../engine/cdeServer';
import { partWindowActions } from '../app/partWindows';

/** A submenu of the File menu (Import ▸, Export ▸): its name and its actions by id; `recent` lists the recent projects instead. */
export interface FileSub { sub: string; ids?: string[]; recent?: boolean }

/** A section of the menu: its heading (none for the first), its entries: an action's id, or a submenu. */
export interface FileSection { head?: string; ids: (string | FileSub)[] }

const dialog = (id: string) => () => useUi.setState({ dialog: id });

/** Every File action as Lapin has it. */
export function baseFileActions(): FileAction[] {
  return [
    { id: 'file.new', label: 'New project', keys: 'app.new', run: () => newProject() },
    { id: 'file.open', label: 'Open…', keys: 'app.open', run: () => openProject() },
    // In a Parts editor window, Save (Ctrl+S) is the part's: kept in the library (docs/plan-parts-editor-window.md §2.4).
    { id: 'file.save', label: 'Save', keys: 'app.save', run: () => partWindowActions.save ? partWindowActions.save() : saveProject() },
    { id: 'file.saveAs', label: 'Save as…', keys: 'app.saveAs', run: () => saveProject(true) },
    { id: 'file.saveVersion', label: 'Save version…', run: dialog('versions') },
    // Project templates (issues #9 and #20, decision 470): the project's set-up kept on this computer, new projects started from it.
    { id: 'file.newFromTemplate', label: 'New from template…', run: dialog('projectTemplates') },
    { id: 'file.saveTemplate', label: 'Save as template…', run: dialog('saveTemplate') },
    // Another project's types, chosen, with their materials (issue #74): the source only read.
    { id: 'file.importProjectTypes', label: 'Import types from a project…', run: () => importProjectTypes() },
    { id: 'file.importIfc', label: 'Import IFC…', run: () => importIfc() },
    { id: 'file.importFragments', label: 'Import Fragments…', run: () => importFragments() },
    { id: 'file.importBos', label: 'Import BIM Open Schema…', run: () => importBos() },
    // SDNF, the steel detailing neutral file (docs/sdnf.md): where the product has the steel module.
    { id: 'file.importSdnf', label: 'Import SDNF…', menu: 'import-sdnf', shown: () => hasModule('steel'), run: () => importSdnf() },
    { id: 'file.linkIfc', label: 'Link IFC…', run: () => importIfc('link') },
    { id: 'file.linkLapin', label: 'Link Lapin project…', run: () => linkLapin() },
    { id: 'file.exportExchange', label: 'Export IFC, Fragments or BOS…', run: dialog('exportExchange') },
    // WBLOCK's dialog (in-app report #238, decision 1212): only the objects selected, as IFC or DXF; WBLOCK on the command line asks the same.
    { id: 'file.exportSelection', label: 'Export selected objects…', run: dialog('exportSelection') },
    // The analytical model for JG Structures' structural analysis (docs/jg-structures.md).
    { id: 'file.exportJg', label: 'Export JG Structures (JSON)…', run: dialog('exportJg') },
    // The rooms as a thermal model for OpenStudio and EnergyPlus (GitHub issue #25, docs/energy-export.md): where the product has rooms.
    { id: 'file.exportEnergy', label: 'Energy model…', menu: 'export-energy', shown: () => hasModule('architecture'), run: dialog('exportEnergy') },
    // A file cleaned and lightened into a copy, no project needed (docs/ifc-optimize.md).
    { id: 'file.optimizeIfc', label: 'Optimize IFC…', menu: 'optimize-ifc', run: () => openOptimize() },
    // A scan linked (LAS, LAZ, E57, PLY, XYZ, PTS, CSV; docs/point-clouds.md), kept outside the project.
    { id: 'file.linkPointCloud', label: 'Link point cloud…', run: () => linkPointCloud() },
    // A DXF linked, read-only, kept outside the project (forum topic 434, decision 2400): drawn and snapped to, imported later if wanted.
    // A DWG too (DWG 2004 to 2018, read by Lapin's DWG reader into the same drawing): the same dialog and options.
    { id: 'file.linkDxf', label: 'Link DXF or DWG…', run: () => linkDxf() },
    { id: 'file.importDxf', label: 'Import DXF or DWG…', run: () => importDxf() },
    { id: 'file.importTrace', label: 'Import PDF or image…', run: () => importTrace() },
    { id: 'file.importMesh', label: 'Import mesh (OBJ, STL, glTF, PLY, DAE)…', run: () => importMesh() },
    // Manage → Publish…: the sheets and views printed or sent out (also on the top bar's quick-access group).
    { id: 'file.publish', label: 'Publish…', run: dialog('publish') },
    { id: 'file.exportMesh', label: 'Export 3D (glTF, USD, DAE)…', run: dialog('exportMesh') },
    // Send to renderer (docs/plan-render-bridge.md R3): a live file Twinmotion or D5 reloads; desktop only (the browser has no file to keep).
    { id: 'file.sendToRenderer', label: 'Send to renderer…', menu: 'send-to-renderer', shown: () => !engineInBrowser, run: dialog('sendToRenderer') },
    // Send to Blender (forum topic 319): the model written into a folder the Lapin LiveSync add-on reloads; desktop only (the browser has no folder to write).
    { id: 'file.sendToBlender', label: 'Send to Blender…', menu: 'send-to-blender', shown: () => !engineInBrowser, run: dialog('sendToBlender') },
    // The project as one .html that any browser opens, and that Lapin opens again (decision 482, docs/html-export.md).
    { id: 'file.exportHtml', label: 'Lapin for the browser (.html)…', menu: 'export-html', run: dialog('exportHtml') },
    // Speckle (docs/plan-speckle.md, S1): the model sent to a Speckle server; desktop only, where the product has the module.
    { id: 'file.speckleSend', label: 'Speckle: Send…', menu: 'speckle-send', shown: () => hasModule('speckle') && !engineInBrowser, run: dialog('speckleSend') },
    // S2: a version of a Speckle model received as references.
    { id: 'file.speckleReceive', label: 'Speckle: Receive…', menu: 'speckle-receive', shown: () => hasModule('speckle') && !engineInBrowser, run: dialog('speckleReceive') },
    // Archicad (docs/plan-archicad.md, A1): the model of a running Archicad (Tapir) received, and its IFC sent to the project's Atrium server.
    { id: 'file.archicadReceive', label: 'Archicad: Receive…', menu: 'archicad-receive', shown: () => hasModule('archicad') && !engineInBrowser, run: dialog('archicadReceive') },
    // A2: only what changed in Archicad since the last receive, in place (the module's "dialog" runs it and closes: no window of its own).
    { id: 'file.archicadUpdate', label: 'Get latest from Archicad', menu: 'archicad-update', shown: () => hasModule('archicad') && !engineInBrowser, run: dialog('archicadUpdate') },
    // AC4 (decision 1061): Archicad library parts (.gsm) read without Archicad and made the project's types; no Archicad needed, so in Import.
    { id: 'file.archicadLibraryParts', label: 'Archicad library part…', menu: 'archicad-library-parts', shown: () => hasModule('archicad') && !engineInBrowser, run: () => { void import('../modules/archicad/libraryParts').then((m) => m.pickLibraryParts()); } },
    { id: 'file.archicadSend', label: 'Archicad: Send to Atrium…', menu: 'archicad-send', shown: () => hasModule('archicad') && !engineInBrowser, run: dialog('archicadSend') },
    // The MCP bridge's commands for an AI agent (docs/mcp.md): the same dialog as Help → Connect an AI agent…; desktop only, where the bridge script is bundled.
    { id: 'file.connectAgent', label: 'Connect an AI agent…', menu: 'connect-agent', shown: () => isDesktop(), run: dialog('connectAgent') },
    // Lapin Extensions (docs/plan-extensions.md): content packs from the catalogue, into Lapin's own libraries.
    { id: 'file.extensions', label: 'Extensions…', menu: 'extensions', run: dialog('extensions') },
    // A package or folder from the user's own disk, installed after the dialog says what it holds (decision 3512).
    { id: 'file.installExtension', label: 'Install extension from file…', menu: 'install-extension', shown: () => !engineInBrowser && !sideloadOff(), run: () => { void import('../platform/extensions/sideload').then((m) => m.installFromFile()); } },
    // Server and collaboration (docs/remote.md): the project's history and its remote, a server or a folder.
    // In the browser they reach the CDE server the page is served by (its engine's remote is asynchronous, the same client as the
    // desktop's: Atrium docs/plan-cde-web.md, W2; same origin, so no other server); without one they stay in the desktop app.
    { id: 'file.collaborate', label: 'Collaborate…', shown: () => !engineInBrowser || cdeActive(), run: dialog('remote') },
    { id: 'file.saveServer', label: 'Save to server…', shown: () => !engineInBrowser || cdeActive(), run: dialog('remoteSave') },
    { id: 'file.getLatest', label: 'Get latest from server', shown: () => !engineInBrowser || cdeActive(), run: () => getLatest() },
    { id: 'file.cdeProjects', label: 'Server projects…', menu: 'cde-projects', shown: () => cdeActive(), run: () => { useCde.setState({ offline: false }); useUi.setState({ screen: 'start' }); } },
    { id: 'file.openServer', label: 'Open from server…', shown: () => isDesktop(), run: dialog('remoteClone') },
    { id: 'file.share', label: 'Share session…', shown: () => !engineInBrowser, run: dialog('share') },
    { id: 'file.join', label: 'Join session…', run: dialog('join') },
    { id: 'file.preferences', label: 'Preferences…', keys: 'app.preferences', run: dialog('preferences') },
    { id: 'file.startScreen', label: 'Start screen', run: () => useUi.setState({ screen: 'start' }) },
    { id: 'file.leave', label: 'Leave session', run: () => leave() },
    // The desktop app closed from its menu (GitHub #342: only its window's × closed it), asking about unsaved work as the × does.
    { id: 'file.exit', label: 'Exit', menu: 'exit', shown: () => isDesktop(), run: () => { void import('@tauri-apps/api/window').then((w) => w.getCurrentWindow().close()); } },
  ];
}

/**
 * The menu of the computer's own user: the project's files at the top, then Import, Export and Collaborate as submenus
 * (forum topic 257); Undo and Redo are on the top bar and on their keys. The model exchanged (docs/fragments.md,
 * Exchange): IFC and Fragments, chosen alike both ways.
 */
export const HOST_SECTIONS: FileSection[] = [
  { ids: ['file.new', 'file.newFromTemplate', 'file.open', { sub: 'Open recent', recent: true }, 'file.save', 'file.saveAs', 'file.saveVersion', 'file.saveTemplate'] },
  {
    ids: [
      { sub: 'Import', ids: ['file.importProjectTypes', 'file.importIfc', 'file.importFragments', 'file.importBos', 'file.importSdnf', 'file.linkIfc', 'file.linkLapin', 'file.linkPointCloud', 'file.linkDxf', 'file.importDxf', 'file.importTrace', 'file.importMesh', 'file.archicadLibraryParts'] },
      { sub: 'Export', ids: ['file.exportExchange', 'file.exportSelection', 'file.exportJg', 'file.exportEnergy', 'file.exportMesh', 'file.sendToRenderer', 'file.sendToBlender', 'file.exportHtml', 'file.publish'] },
      { sub: 'Collaborate', ids: ['file.speckleSend', 'file.speckleReceive', 'file.archicadReceive', 'file.archicadUpdate', 'file.archicadSend', 'file.cdeProjects', 'file.collaborate', 'file.saveServer', 'file.getLatest', 'file.openServer', 'file.share', 'file.join'] },
    ],
  },
  { ids: ['file.optimizeIfc', 'file.extensions', 'file.connectAgent'] },
  // Preferences (Developer extras among them) where the guide and the Script panel's hint send people: File → Preferences….
  { ids: ['file.preferences', 'file.startScreen'] },
  { ids: ['file.exit'] },
];

/** The submenu of HOST_SECTIONS each FileMenuSection names. */
const SUBMENU: Record<FileMenuSection, string> = { import: 'Import', export: 'Export', collaborate: 'Collaborate' };

/**
 * The File-menu entries the modules add (`LapinModule.fileActions`, decision 952), in load order: one whose id the menu or
 * an earlier module has already, or whose section is not a submenu, is left out (an extension never breaks the menu).
 */
export function moduleFileActions(mods: readonly LapinModule[], base: readonly FileAction[] = baseFileActions()): ModuleFileAction[] {
  const ids = new Set(base.map((a) => a.id));
  const out: ModuleFileAction[] = [];
  for (const m of mods)
    for (const a of Array.isArray(m.fileActions) ? m.fileActions : []) {
      if (!a || typeof a.id !== 'string' || typeof a.label !== 'string' || typeof a.run !== 'function' || !(a.section in SUBMENU) || ids.has(a.id)) continue;
      ids.add(a.id);
      out.push(a);
    }
  return out;
}

/** The host's menu with the modules' entries put at the end of their submenus. */
export function hostSections(added: readonly ModuleFileAction[] = moduleFileActions(modules)): FileSection[] {
  if (added.length === 0) return HOST_SECTIONS;
  return HOST_SECTIONS.map((sec) => ({
    ...sec,
    ids: sec.ids.map((e) => {
      if (typeof e === 'string' || e.recent) return e;
      const more = added.filter((a) => SUBMENU[a.section] === e.sub).map((a) => a.id);
      return more.length ? { ...e, ids: [...(e.ids ?? []), ...more] } : e;
    }),
  }));
}

/** A guest works in the host's project: the host opens and saves it; a guest exports what they need, or leaves. */
export const GUEST_SECTIONS: FileSection[] = [{ ids: ['file.exportExchange', 'file.exportJg', 'file.exportEnergy', 'file.exportMesh', 'file.exportHtml', 'file.leave'] }];

let actions: Map<string, FileAction> | null = null;

/** The File actions as this product has them, with the modules' own entries, made once. */
export function fileActions(): Map<string, FileAction> {
  if (actions) return actions;
  const base = baseFileActions();
  return actions = resolveFileActions([...base, ...moduleFileActions(modules, base)], modules);
}

/** A File action run by its id (the keyboard's Save is file.save). */
export const runFileAction = (id: string): unknown => fileActions().get(id)?.run();
