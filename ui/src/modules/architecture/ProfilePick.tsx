/** The Pick button of a profile row in the dialog frame: the project's profiles in the floating picker (the libraries stay in the row's search field). */

import { useMemo } from 'react';
import { PickButton } from '../../shell/FramePicker';
import { useSession } from '../../engine/session';
import { projectEntry } from '../core/profileLibraries/ProfilePickerField';
import type { ProfileJson } from '../core/profileLibraries/model';

export function ProfilePick({ value, onPick, onNew }: { value?: string | null; onPick: (profile: ProfileJson, library: string | null) => void; /** "New profile…" at the foot of the list: opens Profiles on its new-profile form. */ onNew?: () => void }) {
  const nodes = useSession((s) => s.nodes);
  const profiles = useMemo(() => projectEntry(nodes as never).library.profiles as (ProfileJson & { library?: string })[], [nodes]);
  const items = profiles.map((p, i) => ({ id: String(i), label: p.name, hint: p.library }));
  const pick = (id: string) => {
    const p = profiles[Number(id)];
    if (!p) return;
    const profile = { ...p } as ProfileJson & { library?: string };
    delete profile.library;
    onPick(profile, p.library ?? null);
  };
  const current = value ? String(profiles.findIndex((p) => p.name === value)) : null;
  return <PickButton label="Profiles" title="Pick a profile of the project…" current={current} items={items} onPick={pick} onNew={onNew} newLabel="New profile…" />;
}
