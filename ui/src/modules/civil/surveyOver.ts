/**
 * A survey over an older terrain (issue #293, step 4): a terrain of its own that wins inside its outline, the older one kept
 * whole under it and bent to meet it in a band round it. What the import asks, and what the properties show.
 */

import type { NodeDto } from '../../engine/protocol';
import { choiceField, lengthField, type Field } from '../../shell/AskBox';
import { phrase } from '../../shell/prompts';

/** The band the engine takes when none is given (m), and what it accepts. */
export const BAND = { usual: 5, min: 0.5, max: 500 };

/** The project's terrains, but one. */
export const terrainsBut = (nodes: Iterable<NodeDto>, id?: string): NodeDto[] =>
  [...nodes].filter((n) => n.type === 'IfcGeographicElement' && n.props.predefinedType === 'TERRAIN' && n.id !== id);

const strings = (v: unknown): string[] => (Array.isArray(v) ? v.filter((x): x is string => typeof x === 'string') : []);

/** The terrains one wins over that are still there. */
export const overOf = (node: NodeDto, terrains: NodeDto[]): NodeDto[] => terrains.filter((t) => strings(node.props.surveyOver).includes(t.id));

/** The surveys that win over a terrain. */
export const surveysOver = (node: NodeDto, terrains: NodeDto[]): NodeDto[] => terrains.filter((t) => strings(t.props.surveyOver).includes(node.id));

/** The one shown as the survey's older terrain: the lowest, which wins over none of the others named. */
export const baseOf = (node: NodeDto, terrains: NodeDto[]): NodeDto | undefined => {
  const over = overOf(node, terrains);
  return over.find((t) => !over.some((x) => strings(t.props.surveyOver).includes(x.id))) ?? over[0];
};

/** The terrains one can be put over: not those that already win over it. */
export const canLieOver = (node: NodeDto, terrains: NodeDto[]): NodeDto[] => terrains.filter((t) => !strings(t.props.surveyOver).includes(node.id));

/** What the import asks when the project has terrains: over which one, or on its own. The oldest ground first. */
export const overFields = (terrains: NodeDto[]): Field[] => {
  const under = [...terrains].sort((a, b) => strings(a.props.surveyOver).length - strings(b.props.surveyOver).length);
  return [
    choiceField('over', phrase('Wins over'), under[0]?.id ?? '', [
      ...under.map((t) => ({ value: t.id, label: t.name })),
      { value: '', label: phrase('A terrain of its own') },
    ]),
    { ...lengthField('band', phrase('Blend band'), BAND.usual), show: (v) => v.over !== '' },
  ];
};

/** The answers as the import takes them. */
export const overArgs = (picked: Record<string, string | number>): { over?: string; band?: number } => {
  if (!picked.over) return {};
  const band = Number(picked.band);
  return { over: String(picked.over), ...(Number.isFinite(band) ? { band } : {}) };
};

export const bandOk = (picked: Record<string, string | number>): boolean => !picked.over || (Number(picked.band) >= BAND.min && Number(picked.band) <= BAND.max);
