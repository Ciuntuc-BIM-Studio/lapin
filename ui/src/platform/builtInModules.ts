/**
 * The product's own interface modules, as platform/modules.ts registers them when it is evaluated (at boot). A leaf, so the
 * SDK (platform/sdk.ts) reads them without importing `virtual:lapin-modules`: the extensions' loader imports the SDK before
 * boot, and importing the module list from there entered the import cycle of the modules and platform/modules.ts the wrong
 * way round ("Cannot access 'builtIn' before initialization") and would have made the module list before the plug-ins were in.
 */
import type { LapinModule } from './module';

let builtIn: readonly LapinModule[] = [];

/** Called once by platform/modules.ts with the product's modules. */
export function setBuiltInModules(list: readonly LapinModule[]): void { builtIn = list; }

/** The product's modules; none until boot has made the module list. */
export const builtInModules = (): readonly LapinModule[] => builtIn;
