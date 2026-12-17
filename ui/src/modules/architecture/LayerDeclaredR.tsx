/** A type's layer's declared thermal resistance R (PR #247, issue #124): over d/λ in the U-value; empty: d/λ. */
import { NumberField } from '../../shell/cells';

export const DECLARED_R_TIP = 'A declared thermal resistance R of this layer (m²K/W), for a product sold with one at its thickness (a board, a membrane): it wins over d/λ in the U-value; empty: d/λ';

/** The largest R a layer takes, as the engine's LayerSets.MaxDeclaredResistance (m²K/W): one limit for the editors, commands and IFC import. */
export const MAX_DECLARED_R = 50;

export function LayerDeclaredR({ value, onCommit }: { value: number | null; onCommit: (r: number | null) => void }) {
  return <NumberField className="layer-r" testId="layer-thermal-resistance" value={value} placeholder="d/λ" blank min={0.001} max={MAX_DECLARED_R} title={DECLARED_R_TIP} onCommit={onCommit} />;
}
