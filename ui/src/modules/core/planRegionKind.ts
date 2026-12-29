import type { NodeDto } from '../../engine/protocol';

/** A plan region is an IfcAnnotation of this predefined type (kept apart so regionScope need not import planRegions). */
export const PLAN_REGION = 'PLANREGION';

export const isPlanRegion = (n: NodeDto | undefined | null): boolean => n?.type === 'IfcAnnotation' && n.props.predefinedType === PLAN_REGION;
