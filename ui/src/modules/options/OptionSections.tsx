/**
 * Design options in the Properties panel (docs/plan-design-options.md, O3): a view's Design options table (per set, Automatic
 * or one option, as Revit's Visibility/Graphics tab), and an element's option (a door shows its wall's).
 */

import type { NodeDto } from '../../engine/protocol';
import { execute } from '../../engine/session';
import { selectionWith } from '../../shell/params';
import { ALL_OPTIONS, findOption, optionable, scheduleChoice, useOptionSets, viewChoice } from './model';
import { useSession } from '../../engine/session';

/** A view's choice per set. */
export function ViewOptionsSection({ node }: { node: NodeDto }) {
  const s = useOptionSets();
  if (!s.sets.length) return null;
  return (
    <dl className="fields" data-testid="view-design-options">
      {s.sets.map((set) => (
        <div key={set.id} style={{ display: 'contents' }}>
          <dt data-no-i18n>{set.name}</dt>
          <dd><select data-set={set.name} value={viewChoice(node, set)} onChange={(e) => void execute('options.viewOption', { id: node.id, setId: set.id, optionId: e.target.value || null })}>
            <option value="">Automatic (primary)</option>
            {set.options.map((o) => <option key={o.id} value={o.id} data-no-i18n>{o.name}</option>)}
          </select></dd>
        </div>
      ))}
    </dl>
  );
}

/** A schedule's choice per set (O4): Automatic (the primary), one option, or every option (then grouped by the field `option`). */
export function ScheduleOptionsSection({ node }: { node: NodeDto }) {
  const s = useOptionSets();
  if (!s.sets.length) return null;
  return (
    <dl className="fields" data-testid="schedule-design-options">
      {s.sets.map((set) => (
        <div key={set.id} style={{ display: 'contents' }}>
          <dt data-no-i18n>{set.name}</dt>
          <dd><select data-set={set.name} value={scheduleChoice(node, set)} onChange={(e) => void execute('options.viewOption', { id: node.id, setId: set.id, optionId: e.target.value || null })}>
            <option value="">Automatic (primary)</option>
            {set.options.map((o) => <option key={o.id} value={o.id} data-no-i18n>{o.name}</option>)}
            <option value={ALL_OPTIONS}>Every option</option>
          </select></dd>
        </div>
      ))}
    </dl>
  );
}

/** The option of the selected elements: the main model or one option; changed for every one selected that can be in one. */
export function ElementOptionSection({ node }: { node: NodeDto }) {
  const s = useOptionSets();
  const nodes = useSession((st) => st.nodes);
  if (!s.sets.length || !node.storeyId) return null;
  const own = typeof node.props.optionId === 'string' ? node.props.optionId : '';
  const found = findOption(s, own);
  const assign = (optionId: string | null) => void execute('options.assign', { ids: optionable(nodes, selectionWith(node, (n) => !!n.storeyId)), optionId });
  return (
    <dl className="fields">
      <dt>Design option</dt>
      <dd><select data-field="design-option" value={found ? own : ''} onChange={(e) => assign(e.target.value || null)}>
        <option value="">Main model</option>
        {s.sets.map((set) => (
          <optgroup key={set.id} label={set.name} data-no-i18n>
            {set.options.map((o) => <option key={o.id} value={o.id} data-no-i18n>{o.name}</option>)}
          </optgroup>
        ))}
      </select></dd>
    </dl>
  );
}
