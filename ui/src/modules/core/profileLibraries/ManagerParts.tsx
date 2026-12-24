/**
 * The profile manager (docs/plan-profile-manager.md, P1): one dialog over both profile stores, its two tabs the two dialogs
 * built before it — the section profiles of the libraries and the project's 2D profiles of decision 297 — so both menu
 * items open it, each on its tab. The usage flags are shown and set with the same chips in both.
 */

import { Star } from 'lucide-react';
import { useUi } from '../../../app/store';
import { USE_LABELS, USES, type ProfileUse } from './model';

export type ManagerTab = 'profileLibraries' | 'profiles';

/** The manager's tabs: each its dialog, the other's state kept by its own dialog. */
export function ProfileManagerTabs({ current }: { current: ManagerTab }) {
  const tabs: { id: ManagerTab; label: string; title: string }[] = [
    { id: 'profileLibraries', label: 'Section profiles', title: 'Cross-sections from the libraries: steel, aluminium, timber, joinery and facade members, outlines with holes' },
    { id: 'profiles', label: '2D profiles', title: "The project's 2D profiles: wall sweeps and reveals, strip footings, kerbs, channels, wall ends" },
  ];
  return (
    <div className="tabs-inline profile-manager-tabs" role="tablist" data-testid="profile-manager-tabs">
      {tabs.map((t) => (
        <button key={t.id} type="button" role="tab" aria-selected={t.id === current} className={t.id === current ? 'on' : ''} title={t.title}
          data-tab={t.id} onClick={() => { if (t.id !== current) useUi.setState({ dialog: t.id }); }}>{t.label}</button>
      ))}
    </div>
  );
}

/** A profile's usage flags as chips: each a toggle when `onChange` is given, else only those it has. */
export function UsesChips({ value, onChange, testId }: { value: readonly string[] | undefined; onChange?: (uses: string[]) => void; testId?: string }) {
  const has = new Set(value ?? []);
  const shown = onChange ? USES : USES.filter((u) => has.has(u));
  if (!shown.length) return <p className="muted small" data-testid={testId}>No flags: offered wherever its kind fits.</p>;
  return (
    <div className="row wrap profile-uses" data-testid={testId}>
      {shown.map((u: ProfileUse) => (
        <button key={u} type="button" className={`chip${has.has(u) ? ' on' : ''}`} aria-pressed={has.has(u)} disabled={!onChange} data-use={u}
          onClick={() => onChange?.(USES.filter((x) => (x === u ? !has.has(u) : has.has(x))))}>{USE_LABELS[u]}</button>
      ))}
    </div>
  );
}

/** A favourite's star. */
export function FavouriteStar({ on, onToggle }: { on: boolean; onToggle: () => void }) {
  return (
    <button type="button" className={`icon mini${on ? ' on' : ''}`} aria-pressed={on} title={on ? 'Take it out of your favourites' : 'Add it to your favourites (kept for you, in every project)'} aria-label={on ? 'Take it out of your favourites' : 'Add it to your favourites (kept for you, in every project)'}
      data-testid="profile-favourite" onClick={onToggle}><Star size={13} fill={on ? 'currentColor' : 'none'} /></button>
  );
}
