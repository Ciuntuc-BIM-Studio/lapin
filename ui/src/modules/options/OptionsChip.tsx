/**
 * The status bar's design option chip (docs/plan-design-options.md, O3): while the project has option sets, what is being
 * edited — the main model, or an option (new elements go into it, the views on Automatic show it). A click opens Manage →
 * Design options…; the cross beside an option goes back to the main model.
 */

import { Layers, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute } from '../../engine/session';
import { chipText, useOptionSets } from './model';

export function OptionsChip() {
  const s = useOptionSets();
  const text = chipText(s);
  if (!text) return null;
  return (
    <span className={`status-link${text.editing ? ' status-warn' : ''}`} data-testid="options-chip">
      <button type="button" className="status-link" title="Design options: what new elements go into" onClick={() => useUi.setState({ dialog: 'designOptions' })}>
        <Layers size={11} /> {text.raw ? <span data-no-i18n>{text.label}</span> : <span>{text.label}</span>}
      </button>
      {text.editing && <button type="button" className="icon mini" title="Back to the main model" aria-label="Back to the main model" onClick={() => void execute('options.setActive', { optionId: null })}><X size={10} /></button>}
    </span>
  );
}
