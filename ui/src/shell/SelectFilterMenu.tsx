/**
 * The Select menu in the status bar (forum topic 643, app/selectFilter.ts): what a click, a selection window, Tab and
 * Select all may take. Its pill says "All" while the filter is the default one, and how many choices differ otherwise,
 * highlighted, its tooltip naming them, so a selection that seems not to work shows why.
 */

import { MousePointerClick } from 'lucide-react';
import { useUi } from '../app/store';
import { filterChanges, isDefaultFilter, resetSelectFilter, setSelectFilter, useSelectFilter, type SelectFilter, type SelectLevel } from '../app/selectFilter';
import { setDisplay, useDisplay } from '../app/display';
import { findTool } from '../platform/modules';
import { QuickPill } from './StatusQuick';
import { t } from '../i18n';

type Flag = 'bim' | 'drafting' | 'annotation' | 'linked' | 'pinned' | 'building';

const KINDS: { key: Flag; label: string; hint: string }[] = [
  { key: 'bim', label: 'BIM elements', hint: 'Walls, floors, doors, rooms, furniture, structure, MEP: the model' },
  { key: 'drafting', label: 'CAD drafting', hint: 'Lines, polylines, arcs, circles, splines, hatches, regions, symbols and pictures drawn on a view' },
  { key: 'annotation', label: 'Annotations', hint: 'Texts, dimensions, tags, tables, section and elevation marks, grids, levels and reference planes' },
  { key: 'linked', label: 'Linked elements', hint: 'Linked files and their elements: picked to read them and tag them, never changed' },
  { key: 'pinned', label: 'Pinned elements', hint: 'Off, a pinned element cannot be selected at all' },
  { key: 'building', label: 'Prefer building elements over background references', hint: 'On, a click takes a wall, a slab or a door before the terrain, an orthophoto, an underlay or a point cloud under it; Tab still reaches them' },
];

/** The selection levels (stage 2, Tekla-like), with drilling by clicks (View → Drill into assemblies) among them. */
const LEVELS: { id: string; level: SelectLevel; drill?: boolean; label: string; hint: string; ctx?: string }[] = [
  { id: 'top', level: 'top', label: 'Top: whole group', hint: 'A click on a member selects its whole group or array, as before' },
  { id: 'drill', level: 'top', drill: true, label: 'Step in by clicks', hint: 'The first click selects the whole at the top, each further click inside it one level deeper (Drill into assemblies)' },
  { id: '1', level: 1, label: 'Level 1', hint: 'One level below the top: a group in a group or an array, an assembly in a hall' },
  { id: '2', level: 2, label: 'Level 2', hint: 'Two levels below the top' },
  { id: '3', level: 3, label: 'Level 3', hint: 'Three levels below the top' },
  { id: 'element', level: 'element', label: 'Element', ctx: 'select', hint: 'The element itself: a group\'s member without Edit group, an assembly\'s part' },
  { id: 'part', level: 'part', label: 'Part', ctx: 'select', hint: 'In 3D, a part of an element: a connection\'s plate, bolt or anchor, a roof\'s timber member; read-only' },
];

/** The faces and edges filter bar over the 3D view (Studio's), when the product has it. */
const BY_FACE = 'studio.selectFilter';

export function SelectFilterMenu() {
  const f = useSelectFilter();
  const drill = useDisplay((d) => d.drillSelect);
  const changes = [...filterChanges(f), ...(drill ? ['Step in by clicks'] : [])];
  const plain = isDefaultFilter(f) && !drill;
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
          <div className="status-pop-head">{t('Selection level')}</div>
          {LEVELS.map((l) => {
            const on = l.drill ? drill : !drill && f.level === l.level;
            return (
              <div className="status-pop-row" key={l.id} role="none">
                <button type="button" role="menuitemradio" aria-checked={on} data-qi data-select-level={l.id} data-i18n-ctx={l.ctx} className={`sq-main${on ? '' : ' off'}`} title={t(l.hint)}
                  onClick={() => { if (l.drill) { setDisplay({ drillSelect: true }); setSelectFilter({ level: 'top' }); } else { setDisplay({ drillSelect: false }); setSelectFilter({ level: l.level }); } }}>
                  <span className="sq-tick" aria-hidden="true">{on ? '●' : ''}</span>{l.ctx ? t(l.label, l.ctx) : t(l.label)}
                </button>
              </div>
            );
          })}
          <div className="status-pop-note" data-testid="select-level-keys">{t('Alt+↓ and Alt+↑: one level down or up over what was clicked')}</div>
          <div className="status-pop-foot">
            {byFace && <button type="button" role="menuitem" data-qi data-select-action="face" title={t('Faces, edges, vertices and boundaries in the 3D view')} onClick={() => { close(false); byFace.run?.(); }}>{t('By face…')}</button>}
            <button type="button" role="menuitem" data-qi data-select-action="quick" title={t('Select by rules: class, type, storey, material, parameters')} onClick={() => { close(false); useUi.setState({ dialog: 'quickSelect' }); }}>{t('Quick select…')}</button>
            {!plain && <button type="button" role="menuitem" data-qi data-select-action="reset" title={t('Everything can be picked again, groups whole')} onClick={() => { resetSelectFilter(); setDisplay({ drillSelect: false }); }}>{t('Reset')}</button>}
          </div>
        </>
      )}
    </QuickPill>
  );
}
