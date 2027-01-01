import { installRecentErrors } from './shell/support';
import { installPageGuards } from './app/pageGuards';
import { installDialogDrag } from './shell/dialogDrag';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import { WindowBoundary } from './shell/PartBoundary';
import { connect, useSession } from './engine/session';
import { hideSplash, watchStartup } from './app/splash';
import { startNativeMenu } from './shell/nativeMenuSync';
import { guardWindowClose, openStartupFile } from './engine/files';
import './theme.css';
import { languageReady, startTranslator } from './i18n';
import { useUi } from './app/store';
import { paneFromUrl, syncWindows } from './app/windows';
import { checkForUpdates } from './app/updates';
import { startReplies } from './shell/replies';
import { startAutosave } from './app/autosave';
import { startUndoLimit } from './app/undoHistory';
import { isGuest, savedName } from './engine/share';
import { brand } from './platform/brand';
import { startFinished } from './app/safeMode';
import { thisPartWindow } from './engine/partDocument';

// The product's name in the window and its brand's accent (products/<id>.json), over the theme's.
document.title = brand.name;
if (brand.accent) {
  const style = document.createElement('style');
  style.textContent = `:root:not([data-theme]), [data-theme="paper"] { --accent: ${brand.accent.light}; } [data-theme="graphite"] { --accent: ${brand.accent.dark}; }`;
  document.head.appendChild(style);
}

// The Parts editor window (docs/plan-parts-editor-window.md §4.1): straight into its part document's workspace; the main window keeps
// the project's start file, save prompt, updates, replies, autosave, undo limit, native menu and shared state.
const partWindow = thisPartWindow != null;
// A detached view window (desktop): one pane, straight into the workspace, no save prompt (the main window has it).
const detached = paneFromUrl();
const secondary = !!detached || partWindow;
// (Studio, which has the Parts editor, starts the rest of the window when it loads: modules/studio/parts/partWindow.ts.)
if (partWindow) useUi.setState({ screen: 'workspace', view: '3d', ...(thisPartWindow?.storeyId ? { storeyId: thisPartWindow.storeyId } : {}) });
if (detached) useUi.setState({ screen: 'workspace', windowRole: 'view', panes: [detached], pane: 0, ...detached });
if (isGuest()) {
  // A guest of a shared session (docs/plan-multiplayer.md): straight into the host's project, once their name is known.
  if (savedName()) { useUi.setState({ screen: 'workspace' }); void connect(); } else useUi.setState({ screen: 'join' });
} else {
  void connect().then(() => { if (!secondary) void openStartupFile(); });
  if (!secondary) void guardWindowClose();
}
// A newer build of the desktop app, looked for once the app has settled.
if (!secondary) setTimeout(() => void checkForUpdates(), 8000);
// Replies to the user's reports, asked for only once they opted in (docs/decisions-pending.md 177).
if (!secondary && !isGuest()) startReplies();
// Autosave, when the preferences ask for it (decision 1304).
if (!secondary && !isGuest()) startAutosave();
// How many steps undo keeps, from the preferences (decision 3872); this computer's engine only.
if (!secondary && !isGuest()) startUndoLimit();
// On a Mac the menus go to the system's menu bar, unless the preferences say otherwise (decision 3945).
// A Parts editor window makes it too when it comes forward, so its Cmd+Z and Cmd+S are the part's (native_menu.rs).
if (!detached) startNativeMenu();
// The views' shared state (storey, selection, tool…) is the project's windows'; the part window's model is another.
if (!partWindow) void syncWindows();
// The interface in the language chosen (English, Romanian, Spanish, German, French, Danish, Italian, Polish, Portuguese, Lao,
// Simplified Chinese, Greek, Swedish, Thai, Russian, Ukrainian, Lithuanian, Japanese, Hebrew or Vietnamese), drawn once that language's file is here.
void languageReady.then(() => {
  // The splash goes once the engine has answered (app/splash.ts); a view window and the guests' join screen need no engine to show.
  if (detached || isGuest()) hideSplash(); else watchStartup(useSession);
  createRoot(document.getElementById('root')!).render(<StrictMode><WindowBoundary><App /></WindowBoundary></StrictMode>);
  startTranslator(document.getElementById('root')!);
  // The app shown for a while: this start finished, the next is a normal one (safe mode after two that did not: report 172).
  if (!secondary) setTimeout(startFinished, 10_000);
});

installRecentErrors();
// The page stays still under the views: the wheel and a pinch zoom the view, not the page.
installPageGuards();
installDialogDrag();
