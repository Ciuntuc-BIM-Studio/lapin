/** Kinds of the Library's „In the project” list a module adds beside the typed elements (Studio's parts): a chip and the list under it. */

import type { ComponentType } from 'react';

export interface CatalogExtraKind { id: string; label: string; Component: ComponentType }

const extra: CatalogExtraKind[] = [];

/** Registered once per id (a later registration of the same id is left out). */
export function registerCatalogKind(k: CatalogExtraKind): void {
  if (!extra.some((x) => x.id === k.id)) extra.push(k);
}

export const extraCatalogKinds = (): CatalogExtraKind[] => extra;
