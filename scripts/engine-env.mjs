import { randomBytes } from 'node:crypto';

// The engine's garbage collector as the desktop app starts it (decision 3983; ENGINE_GC_ENV in
// desktop/src-tauri/src/lib.rs, which says why and what was measured): the workstation collector with a 64 MiB first
// generation (hexadecimal, as .NET reads it). `pnpm dev` and the scale guard start the engine with it, so they run what users
// run; an engine started without it keeps the server collector of its runtimeconfig. A collector the caller chose (either
// variable set) is kept whole.
export const ENGINE_GC_ENV = { DOTNET_gcServer: '0', DOTNET_GCgen0size: '4000000' };

/** The variables to start the engine with, over `env` (process.env by default). */
export const engineEnv = (env = process.env) =>
  Object.keys(ENGINE_GC_ENV).some((k) => env[k]) ? { ...env } : { ...env, ...ENGINE_GC_ENV };

/**
 * A development run's window token (decision 4800): given to the engine (LAPIN_WINDOW_TOKEN) and put in the UI's address of the
 * engine, so the page it serves is the window, the one connection that may trust a script or install an extension. A dev run's
 * page shows it to any program that asks Vite; an installed app's engine makes its own and tells only its shell.
 */
export const newWindowToken = () => randomBytes(32).toString('hex');

/** The engine's address for the windows of a development run. */
export const windowUrl = (port, token) => `ws://127.0.0.1:${port}/ws?window=${token}`;
