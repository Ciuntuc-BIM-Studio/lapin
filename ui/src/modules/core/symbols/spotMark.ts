/**
 * A spot level's mark (forum topic 364, decision 1123): Lapin's own triangle (open, the default; filled; half black) or a
 * symbol (Lapin's or the user's, its {point.elevation} the level). Stored as the style's name or the symbol's id.
 */

export const SPOT_MARK_STYLES = ['open', 'filled', 'half'] as const;
export type SpotMarkStyle = (typeof SPOT_MARK_STYLES)[number];

export const SPOT_MARK_LABELS: Record<SpotMarkStyle, string> = {
  open: 'Open triangle',
  filled: 'Filled triangle',
  half: 'Half-filled triangle',
};

/** What the choice shows for a stored mark: none (inherited), one of Lapin's styles, or a symbol. */
export function spotMarkChoice(value: string | null | undefined): '' | SpotMarkStyle | 'symbol' {
  if (!value) return '';
  return (SPOT_MARK_STYLES as readonly string[]).includes(value) ? (value as SpotMarkStyle) : 'symbol';
}

/** The Polish practice (forum topic 364): an open triangle on finished surfaces, a filled one on structures. */
export const POLISH_SPOT_MARKS = { spotMarkFinish: 'open', spotMarkStructure: 'filled' } as const;
