/**
 * Manage → Design options… (docs/plan-design-options.md, O3): the project's option sets, each with its options in order, the
 * primary, the option being edited, rename, add, duplicate and delete; Compare options (O4) and Accept (O6: a version saved
 * first, then the chosen option becomes the main model). Each change is one engine command, one undo step.
 */

import { useState } from 'react';
import { BarChart3, Check, Copy, Pencil, Plus, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { writeVersions } from '../../engine/files';
import { confirmAction } from '../../shell/prompts';
import { acceptQuestion, deletable, useCompareSet, useOptionSets, versionBeforeAccepting, type OptionSetDto } from './model';

export function OptionsDialog() {
  const s = useOptionSets();
  const error = useSession((st) => st.error);
  const [name, setName] = useState('');
  const close = () => useUi.setState({ dialog: null });
  const remove = async (setId: string, optionId: string) => {
    const set = s.sets.find((x) => x.id === setId);
    const option = set?.options.find((o) => o.id === optionId);
    if (!set || !option) return;
    const d = deletable(set, option);
    if (d.ask && !(await confirmAction(d.ask, d.vars))) return;
    void execute('options.deleteOption', { optionId });
  };
  // Accept (and Delete set, which accepts the primary): asked first, a version saved so the other options stay one Restore away.
  const accept = async (set: OptionSetDto, optionId: string | null, command: 'options.accept' | 'options.deleteSet') => {
    const q = acceptQuestion(set, optionId);
    if (!(await confirmAction(q.ask, q.vars))) return;
    try {
      if (!(await writeVersions('project.saveVersion', { name: versionBeforeAccepting(set), note: '' }))) return;
    } catch (e) {
      notify(e instanceof Error ? e.message : String(e));
      return;
    }
    void execute(command, command === 'options.accept' ? { setId: set.id, ...(optionId ? { optionId } : {}) } : { setId: set.id });
  };
  const compare = (setId: string) => { useCompareSet.setState({ setId }); useUi.setState({ dialog: 'compareOptions' }); };
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Design options">
      <div className="dialog" data-testid="options-dialog">
        <header className="dialog-head">
          <span className="panel-title">Design options</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          {!s.sets.length && <p className="muted">No option sets yet. A set holds alternatives of one part of the design (a kitchen layout, a massing): only one of them is built.</p>}
          <label className="field-line"><span className="eyebrow">Editing</span>
            <select data-field="active-option" value={s.active ?? ''} onChange={(e) => void execute('options.setActive', { optionId: e.target.value || null })}>
              <option value="">Main model</option>
              {s.sets.map((set) => (
                <optgroup key={set.id} label={set.name} data-no-i18n>
                  {set.options.map((o) => <option key={o.id} value={o.id} data-no-i18n>{o.name}</option>)}
                </optgroup>
              ))}
            </select>
          </label>
          {s.sets.map((set) => (
            <section key={set.id} className="options-set" data-set={set.name}>
              <div className="row">
                <input className="options-set-name" key={set.id + set.name} defaultValue={set.name} aria-label="Set name"
                  onBlur={(e) => e.target.value.trim() && e.target.value !== set.name && void execute('options.renameSet', { setId: set.id, name: e.target.value.trim() })} />
                <button type="button" className="icon mini" data-testid="options-compare-open" title="Compare options" aria-label="Compare options" onClick={() => compare(set.id)}><BarChart3 size={12} /></button>
                <button type="button" className="icon mini" title="Delete set: its primary is accepted, the other options' elements are deleted" aria-label="Delete set: its primary is accepted, the other options' elements are deleted" onClick={() => void accept(set, null, 'options.deleteSet')}><Trash2 size={12} /></button>
              </div>
              <table className="standards-table">
                <thead><tr><th>Primary</th><th>Option</th><th>Elements</th><th /></tr></thead>
                <tbody>
                  {set.options.map((o) => (
                    <tr key={o.id} data-option={o.name}>
                      <td><input type="radio" name={`primary-${set.id}`} checked={set.primary === o.id} title="Make primary" onChange={() => void execute('options.setPrimary', { optionId: o.id })} /></td>
                      <td><input key={o.id + o.name} defaultValue={o.name} aria-label="Option name"
                        onBlur={(e) => e.target.value.trim() && e.target.value !== o.name && void execute('options.renameOption', { optionId: o.id, name: e.target.value.trim() })} /></td>
                      <td data-no-i18n>{o.count}</td>
                      <td className="row-tools">
                        <button type="button" className="icon mini" title="Edit this option" aria-label="Edit this option" onClick={() => void execute('options.setActive', { optionId: o.id })}><Pencil size={12} /></button>
                        <button type="button" className="icon mini" data-testid="options-accept" title="Accept this option: it becomes the main model" aria-label="Accept this option: it becomes the main model" onClick={() => void accept(set, o.id, 'options.accept')}><Check size={12} /></button>
                        <button type="button" className="icon mini" title="Duplicate option" aria-label="Duplicate option" onClick={() => void execute('options.duplicate', { optionId: o.id })}><Copy size={12} /></button>
                        <button type="button" className="icon mini" title="Delete option" aria-label="Delete option" disabled={!deletable(set, o).ok} onClick={() => void remove(set.id, o.id)}><Trash2 size={12} /></button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              <button type="button" className="btn" onClick={() => void execute('options.addOption', { setId: set.id })}><Plus size={14} />Add option</button>
            </section>
          ))}
          <div className="row">
            <input value={name} placeholder="New set" aria-label="New set" onChange={(e) => setName(e.target.value)} />
            <button type="button" className="btn" data-testid="options-new-set" onClick={() => void execute('options.createSet', name.trim() ? { name: name.trim() } : {}).then(() => { if (!useSession.getState().error) setName(''); })}><Plus size={14} />New option set</button>
          </div>
          {error && <p className="error-text" role="alert">{error}</p>}
        </div>
      </div>
    </div>
  );
}
