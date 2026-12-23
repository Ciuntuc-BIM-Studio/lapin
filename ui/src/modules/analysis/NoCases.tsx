/** The picker's place in the results when the model has no load case: the hint and the button that adds the standard cases (the Loads dialog's words). */

import { Plus } from 'lucide-react';
import { useResults, addStandardCases } from './useResults';

export function NoCases() {
  const running = useResults((s) => s.running);
  return (
    <div className="analysis-nocases">
      <p className="muted small">No load cases yet: add the standard ones, or your own.</p>
      <button type="button" className="btn" disabled={running} data-testid="analysis-add-standard" onClick={() => void addStandardCases()}><Plus size={14} />Add standard cases</button>
    </div>
  );
}
