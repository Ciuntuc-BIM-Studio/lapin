/**
 * Follow Me's arguments (forum topic 381, decision 1177), kept apart from the tool so they are tested alone: the profile picked
 * (a face, a sketch) or a ready-made one (a project profile, else a steel section by name, turned by its angle), the path, and
 * the two options.
 */

export type FollowProfile = 'face' | 'sketch' | 'library';
export type FollowPath = 'pick' | 'edges' | 'draw';

interface Choices { profile: FollowProfile; library: string; section: string; rotation: number; upright: boolean; hidePath: boolean }

/** studio.followMe's arguments, or null when a ready-made profile is chosen but none is named. */
export function followMeArgs(s: Choices, picked: Record<string, unknown> | null, path: Record<string, unknown>): Record<string, unknown> | null {
  let profile: Record<string, unknown> | null;
  if (s.profile === 'library') {
    const section = s.section.trim();
    profile = s.library ? { profileId: s.library } : section ? { section } : null;
    if (profile && s.rotation) profile.rotation = s.rotation;
  } else profile = picked;
  if (!profile) return null;
  const args: Record<string, unknown> = { profile, path };
  if (s.upright) args.upright = true;
  if (s.hidePath) args.hidePath = true;
  return args;
}
