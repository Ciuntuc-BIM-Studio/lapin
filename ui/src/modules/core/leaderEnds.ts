/**
 * How a leader note's leader ends (forum topic 560, decision PLACEHOLDER-LEADEREND), as the engine keeps them (`leaderEnd`, on
 * a text style and on a note): a filled arrow (the default, as every note was drawn before), an open arrow, a dot, a tick or
 * nothing.
 */
export const LEADER_ENDS = ['arrow', 'open', 'dot', 'tick', 'none'] as const;
export type LeaderEnd = (typeof LEADER_ENDS)[number];
export const LEADER_END_LABELS: Record<LeaderEnd, string> = { arrow: 'filled arrow', open: 'open arrow', dot: 'dot', tick: 'tick', none: 'no end' };

