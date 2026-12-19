// The engine's garbage collector as the desktop app starts it (decision PLACEHOLDER-ENGINEGC; ENGINE_GC_ENV in
// desktop/src-tauri/src/lib.rs, which says why and what was measured): the workstation collector with a 64 MiB first
// generation (hexadecimal, as .NET reads it). `pnpm dev` and the scale guard start the engine with it, so they run what users
// run; an engine started without it keeps the server collector of its runtimeconfig. A collector the caller chose (either
// variable set) is kept whole.
export const ENGINE_GC_ENV = { DOTNET_gcServer: '0', DOTNET_GCgen0size: '4000000' };

/** The variables to start the engine with, over `env` (process.env by default). */
export const engineEnv = (env = process.env) =>
  Object.keys(ENGINE_GC_ENV).some((k) => env[k]) ? { ...env } : { ...env, ...ENGINE_GC_ENV };
