/** Move to option… (the right-click menu, docs/plan-design-options.md O3): the selection into one option, or the main model. */

import { useState } from 'react';
import { X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { optionable, useOptionSets } from './model';

export function MoveToOptionDialog() {
  const s = useOptionSets();
  const selected = useUi((st) => st.selected);
  const nodes = useSession((st) => st.nodes);
  const error = useSession((st) => st.error);
  const [option, setOption] = useState(() => s.active ?? s.sets[0]?.primary ?? '');
  const close = () => useUi.setState({ dialog: null });
  const ids = optionable(nodes, selected);
  const move = () => void execute('options.assign', { ids, optionId: option || null }).then(() => { if (!useSession.getState().error) close(); });
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Move to option">
      <div className="dialog">
        <header className="dialog-head">
          <span className="panel-title">Move to option</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <label className="field-line"><span className="eyebrow">Into</span>
            <select data-field="move-to-option" value={option} onChange={(e) => setOption(e.target.value)}>
              <option value="">Main model</option>
              {s.sets.map((set) => (
                <optgroup key={set.id} label={set.name} data-no-i18n>
                  {set.options.map((o) => <option key={o.id} value={o.id} data-no-i18n>{o.name}</option>)}
                </optgroup>
              ))}
            </select>
          </label>
          {error && <p className="error-text" role="alert">{error}</p>}
          <div className="row"><span className="grow" />
            <button type="button" className="btn" onClick={close}>Cancel</button>
            <button type="button" className="btn primary" disabled={!ids.length} onClick={move}>Move</button>
          </div>
        </div>
      </div>
    </div>
  );
}
