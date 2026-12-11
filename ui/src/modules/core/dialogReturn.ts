/**
 * A way out of a type dialog and back (forum #45): there is one dialog slot, so "Open in Materials…" in Wall types
 * (or Floor types) would close the dialog and lose what was typed in it. The dialog hands its editor state over here,
 * Materials opens on the material, and its "Back to …" button opens the dialog again, which takes the state back.
 * A state nobody came back for (Materials closed instead) is dropped when Materials unmounts.
 */

import { useUi } from '../../app/store';

const stash = new Map<string, unknown>();
const backLabels = new Map<string, string>();

/** What Materials' back button says for the dialog `kind` it came from (the framed joinery dialog names its type's kind). */
export function backLabelFor(kind: string): string {
  return backLabels.get(kind) ?? (kind === 'slabTypes' ? 'Back to Floor types' : 'Back to Wall types');
}

/** Opens Manage → Materials on `material`'s 2D graphics tab, keeping `snapshot` of the editor for `kind` to come back to. */
export function openMaterialsFrom(kind: string, material: string, snapshot: unknown, backLabel?: string): void {
  stash.set(kind, snapshot);
  if (backLabel) backLabels.set(kind, backLabel); else backLabels.delete(kind);
  useUi.setState({ materialFocus: { name: material, tab: 'graphics' }, returnTo: kind, dialog: 'materials' });
}

/** The editor state a dialog left on its way to Materials, once (null when it was opened on its own). */
export function takeStash<T>(kind: string): T | null {
  // React's StrictMode renders a mounting dialog twice, the second time with refs of its own: both read the same state,
  // so what was taken stays readable for the rest of the tick (decision 2760: the state was lost in the dev build and the guide's run).
  const v = stash.has(kind) ? stash.get(kind) : justTaken.get(kind);
  if (stash.has(kind)) {
    stash.delete(kind);
    justTaken.set(kind, v);
    setTimeout(() => justTaken.delete(kind), 0);
  }
  return (v as T | undefined) ?? null;
}
const justTaken = new Map<string, unknown>();

/** Materials goes back to the dialog it came from. */
export function returnToDialog(): void {
  const to = useUi.getState().returnTo;
  if (to) useUi.setState({ returnTo: null, materialFocus: null, dialog: to });
}

/** Materials left (not back to the dialog): what was kept is dropped. */
export function dropStash(): void {
  const to = useUi.getState().returnTo;
  const dialog = useUi.getState().dialog;
  if (dialog === 'materials') return; // a remount of the dialog itself, not a way out
  // On to Material standards, which comes back to Materials (issue #171): what was kept waits; it drops it if it closes instead.
  if (dialog === 'materialStandards') return;
  if (to && dialog !== to) stash.delete(to);
  useUi.setState({ returnTo: null, materialFocus: null });
}

/**
 * A way into Profiles and back (T2, decision 2690): the framed Materials dialog lists the project's profiles in its rail, and
 * a click there opens Profiles on that profile. Profiles then offers "Back to Materials", which opens Materials on the material
 * it had, so the one dialog slot does not lose the place.
 */
export interface ProfilesTrip { from: 'materials' | 'joinery'; profile: string | null; material: string | null; /** The new-profile form, not a profile. */ fresh?: boolean; /** What the back button says (default: Back to Materials). */ label?: string }
let trip: ProfilesTrip | null = null;

/** Opens Profiles on `profile` (or on its first), remembering the material the dialog was on. */
export function openProfilesFrom(from: ProfilesTrip['from'], profile: string | null, material: string | null, opts?: { fresh?: boolean; label?: string; snapshot?: unknown }): void {
  trip = { from, profile, material, fresh: opts?.fresh, label: opts?.label };
  if (opts && 'snapshot' in opts) stash.set(from, opts.snapshot);
  useUi.setState({ dialog: 'profiles' });
}

/** The trip that brought Profiles open, once (null when it was opened on its own). */
export function takeProfilesTrip(): ProfilesTrip | null {
  return trip; // kept until Profiles goes back or closes: a development double render reads it twice
}

let comeBackTo: string | null = null;
/** The material Materials opens on after Profiles gave it back (once). */
export function takeMaterialBack(): string | null {
  const m = comeBackTo;
  comeBackTo = null;
  return m;
}

/** Profiles goes back to the dialog it came from, with the material it had. */
export function returnFromProfiles(t: ProfilesTrip): void {
  trip = null;
  comeBackTo = t.material;
  useUi.setState({ dialog: t.from });
}

/** Profiles closed instead of going back: what the dialog it came from kept is dropped (a remount of Profiles itself is not a way out). */
export function dropProfilesStash(t: ProfilesTrip | null): void {
  if (!t || useUi.getState().dialog === 'profiles') return;
  trip = null;
  if (useUi.getState().dialog !== t.from) stash.delete(t.from);
}
