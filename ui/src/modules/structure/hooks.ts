/**
 * What other modules add to the structure module's interface: extra fields in the
 * Structure types dialog for a column, beam or pile type being edited (the rebar
 * module's stirrups, column bars and pile cages). Filled in at import time; empty without them.
 */

import type { ComponentType } from 'react';
import type { NodeDto } from '../../engine/protocol';

export interface StructureHooks {
  /** Rendered under a column's, beam's or pile's fields while that type is edited (each says nothing for a kind it is not for). */
  typeExtras: ComponentType<{ type: NodeDto; kind: string }>[];
}

export const structureHooks: StructureHooks = { typeExtras: [] };
