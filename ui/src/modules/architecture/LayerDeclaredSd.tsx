/** A type's layer's declared sd (issue #262): its water vapour diffusion-equivalent air layer thickness, over μ·d in the Glaser check; empty: μ·d. */
import { NumberField } from '../../shell/cells';

export const DECLARED_SD_TIP = 'A declared sd of this layer (m), the water vapour diffusion-equivalent air layer thickness of a product sold with one (a vapour control layer, a membrane): it wins over μ·d in the condensation check; empty: μ·d';

/** The largest sd a layer takes, as the engine's LayerSets.MaxDeclaredSd (m): one limit for the editors, commands and IFC import. */
export const MAX_DECLARED_SD = 5000;

/** The smallest sd a layer takes, as the engine's LayerSets.MinDeclaredSd (m): the field's own floor, so what it saves the engine takes. */
export const MIN_DECLARED_SD = 0.001;

export function LayerDeclaredSd({ value, onCommit }: { value: number | null; onCommit: (sd: number | null) => void }) {
  return <NumberField className="layer-sd" testId="layer-declared-sd" value={value} placeholder="μ·d" blank min={MIN_DECLARED_SD} max={MAX_DECLARED_SD} title={DECLARED_SD_TIP} onCommit={onCommit} />;
}
