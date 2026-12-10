/**
 * Manage → Project settings…: an index over the project's settings dialogs (shell/projectSettingsIndex.ts). It keeps nothing of its
 * own; an entry closes this window and opens the dialog the tool opens. What is the user's own is in Preferences.
 */

import { useMemo, useState } from 'react';
import { useUi } from '../app/store';
import { useLang, translate } from '../i18n';
import { findTool } from '../platform/modules';
import { openStandards } from '../modules/core/standardsTab';
import { Dialog } from './Dialog';
import { PROJECT_GROUPS, entryKey, searchProject, type ProjectEntry } from './projectSettingsIndex';

/** An entry's name: its tool's label, else its own; null when its tool is not in this edition. */
export function entryLabel(e: ProjectEntry): string | null {
  if (e.tool) return findTool(e.tool)?.label ?? null;
  return e.label ?? null;
}

/** Opens what an entry stands for. */
export function openEntry(e: ProjectEntry): void {
  if (e.tool) { findTool(e.tool)?.run?.(); return; }
  if (e.standards) openStandards(e.standards);
}

export function ProjectSettingsDialog() {
  const lang = useLang((s) => s.lang);
  const [query, setQuery] = useState('');
  const hits = useMemo(() => searchProject(query, entryLabel, (t) => translate(t, lang) ?? t), [query, lang]);
  const close = () => useUi.setState({ dialog: null });
  const open = (e: ProjectEntry) => { useUi.setState({ dialog: null }); openEntry(e); };
  return (
    <Dialog title="Project settings" onClose={close} testId="project-settings" className="project-settings"
      footer={<><span className="muted small">Saved in the project file. Preferences stay on this computer.</span><span className="grow" />
        <button type="button" className="btn" data-field="project-settings-prefs" onClick={() => useUi.setState({ dialog: 'preferences' })}>Preferences…</button>
        <button type="button" className="btn primary" onClick={close}>Done</button></>}>
      <input type="search" className="prefs-search" autoFocus data-field="project-settings-search" aria-label="Search project settings" placeholder="Search project settings" value={query}
        onChange={(e) => setQuery(e.target.value)}
        onKeyDown={(e) => {
          if (e.key === 'Escape' && query) { e.stopPropagation(); e.nativeEvent.stopImmediatePropagation(); setQuery(''); }
          if (e.key === 'Enter' && hits[0]) open(hits[0]);
        }} />
      {hits.length === 0 && <p className="muted small" role="status">No project setting matches.</p>}
      {PROJECT_GROUPS.map((g) => {
        const here = hits.filter((e) => e.group === g);
        if (here.length === 0) return null;
        const sections = [...new Set(here.map((e) => e.section ?? ''))].sort((a, b) => (a === '' ? -1 : b === '' ? 1 : 0));
        const row = (e: ProjectEntry) => (
          <li key={entryKey(e)}>
            <button type="button" className="ps-entry" data-tool={e.tool ?? undefined} data-standards={e.standards} onClick={() => open(e)}>
              <span>{entryLabel(e)}</span>
              {e.note && <span className="muted small">{e.note}</span>}
            </button>
          </li>
        );
        return (
          <section key={g} className="ps-group" data-group={g}>
            <h4>{g}</h4>
            {sections.map((sec) => (
              <div key={sec} className={sec ? 'ps-section' : undefined} data-section={sec || undefined}>
                {sec && <h5 className="muted small">{sec}</h5>}
                <ul className="plain-list ps-list">{here.filter((e) => (e.section ?? '') === sec).map(row)}</ul>
              </div>
            ))}
          </section>
        );
      })}
    </Dialog>
  );
}
