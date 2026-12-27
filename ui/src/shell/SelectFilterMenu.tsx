/**
 * The Select menu in the status bar (forum topic 643, app/selectFilter.ts): what a click, a selection window, Tab and
 * Select all may take. Its pill says "All" while the filter is the default one, and how many choices differ otherwise,
 * highlighted, its tooltip naming them, so a selection that seems not to work shows why.
 */

import { MousePointerClick } from 'lucide-react';
import { useUi } from '../app/store';
import { filterChanges, isDefaultFilter, resetSelectFilter, setSelectFilter, useSelectFilter, type SelectFilter } from '../app/selectFilter';
import { findTool } from '../platform/modules';
import { QuickPill } from './StatusQuick';
import { t } from '../i18n';

type Flag = 'bim' | 'drafting' | 'annotation' | 'linked' | 'pinned';

const KINDS: { key: Flag; label: string; hint: string }[] = [
  { key: 'bim', label: 'BIM elements', hint: 'Walls, floors, doors, rooms, furniture, structure, MEP: the model' },
  { key: 'drafting', label: 'CAD drafting', hint: 'Lines, polylines, arcs, circles, splines, hatches, regions, symbols and pictures drawn on a view' },
  { key: 'annotation', label: 'Annotations', hint: 'Texts, dimensions, tags, tables, section and elevation marks, grids, levels and reference planes' },
  { key: 'linked', label: 'Linked elements', hint: 'Linked files and their elements: picked to read them and tag them, never changed' },
  { key: 'pinned', label: 'Pinned elements', hint: 'Off, a pinned element cannot be selected at all' },
];

/** The faces and edges filter bar over the 3D view (Studio's), when the product has it. */
const BY_FACE = 'studio.selectFilter';

export function SelectFilterMenu() {
  const f = useSelectFilter();
  const changes = filterChanges(f);
  const plain = isDefaultFilter(f);
  const value = plain ? t('All') : `${t('Filtered')} (${changes.length})`;
  const title = plain
    ? `${t('Select')}: ${t('what a click or a selection window can pick')}`
    : `${t('Select')}: ${changes.map((c) => t(c)).join(' · ')}`;
  const byFace = findTool(BY_FACE);
  const toggle = (key: Flag) => setSelectFilter({ [key]: !f[key] } as Partial<SelectFilter>);
  return (
    <QuickPill id="select" icon={<MousePointerClick size={12} aria-hidden="true" />} label="Select" value={value} title={title} className={plain ? undefined : 'status-filtered'}>
      {(close) => (
        <>
          <div className="status-pop-head">{t('Select')}</div>
          {KINDS.map((k) => (
            <div className="status-pop-row" key={k.key} role="none">
              <button type="button" role="menuitemcheckbox" aria-checked={f[k.key]} data-qi data-select-filter={k.key} className={`sq-main${f[k.key] ? '' : ' off'}`} title={t(k.hint)}
                onClick={() => toggle(k.key)}>
                <span className="sq-tick" aria-hidden="true">{f[k.key] ? '✓' : ''}</span>{t(k.label)}
              </button>
            </div>
          ))}
          <div className="status-pop-head">{t('Groups')}</div>
          {(['whole', 'members'] as const).map((g) => (
            <div className="status-pop-row" key={g} role="none">
              <button type="button" role="menuitemradio" aria-checked={f.groups === g} data-qi data-select-groups={g} data-i18n-ctx="group" className={`sq-main${f.groups === g ? '' : ' off'}`}
                title={t(g === 'whole' ? 'A click on a member selects its whole group or array' : 'A click on a member selects that member, without Edit group')}
                onClick={() => setSelectFilter({ groups: g })}>
                <span className="sq-tick" aria-hidden="true">{f.groups === g ? '●' : ''}</span>{g === 'whole' ? t('Whole group') : t('Members', 'group')}
              </button>
            </div>
          ))}
          <div className="status-pop-foot">
            {byFace && <button type="button" role="menuitem" data-qi data-select-action="face" title={t('Faces, edges, vertices and boundaries in the 3D view')} onClick={() => { close(false); byFace.run?.(); }}>{t('By face…')}</button>}
            <button type="button" role="menuitem" data-qi data-select-action="quick" title={t('Select by rules: class, type, storey, material, parameters')} onClick={() => { close(false); useUi.setState({ dialog: 'quickSelect' }); }}>{t('Quick select…')}</button>
            {!plain && <button type="button" role="menuitem" data-qi data-select-action="reset" title={t('Everything can be picked again, groups whole')} onClick={() => resetSelectFilter()}>{t('Reset')}</button>}
          </div>
        </>
      )}
    </QuickPill>
  );
}
