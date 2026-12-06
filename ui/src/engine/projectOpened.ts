/**
 * Told when a diff the engine pushed opens another project (session.ts, opensAnotherProject): files.ts leaves the start screen
 * for it. A module of its own, so the engine session and the files flow share it without importing each other's mocks.
 */
export const projectOpenedHooks = new Set<() => void>();
