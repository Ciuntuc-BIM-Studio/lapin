/**
 * The project browser's segments (docs/plan-ui-consolidation.md, T6 part 3; forum topic 439): Model, Views, Layouts,
 * Publish and Other filter what the Project tab already shows, after Archicad's navigator. "All" is the whole tree and the
 * default; nothing is moved or renamed, only hidden from the other segments.
 */

export const SEGMENTS = ['all', 'model', 'views', 'layouts', 'publish', 'other'] as const;
export type Segment = (typeof SEGMENTS)[number];

/** The labels (each an English phrase the translator knows). */
export const SEGMENT_LABEL: Record<Segment, string> = { all: 'All', model: 'Model', views: 'Views', layouts: 'Layouts', publish: 'Publish', other: 'Other' };

/** What each segment holds, for its tooltip. */
export const SEGMENT_HINT: Record<Segment, string> = {
  all: 'The whole project browser',
  model: 'The levels and the site',
  views: 'Plans, sections, elevations, details and 3D views',
  layouts: 'Sheets and schedules',
  publish: 'Printing and issuing the project',
  other: 'Documents and what the other segments do not take',
};

export const SEGMENT_KEY = 'lapin.browser.segment';

/** The segment a drawing kind (a view, a sheet, a schedule) belongs to; a kind not known falls into Other. */
export function segmentOfKind(kind: string): Exclude<Segment, 'all'> {
  switch (kind) {
    case 'plan': case 'section': case 'elevation': case 'plane': case 'drafting': case '3d': case 'profile': return 'views';
    case 'sheet': case 'schedule': return 'layouts';
    case 'site': return 'model';
    default: return 'other';
  }
}

/** Whether a segment shows a drawing kind: All shows every kind. */
export const segmentShowsKind = (segment: Segment, kind: string): boolean => segment === 'all' || segmentOfKind(kind) === segment;

/** The tree's own sections that are not drawings: the levels and the site are the Model's, the references the Views', the documents Other's. */
export type Section = 'levels' | 'site' | 'sets' | 'references' | 'documents' | 'publish';
const SECTION_SEGMENT: Record<Section, Exclude<Segment, 'all'> | 'sets'> = { levels: 'model', site: 'model', sets: 'sets', references: 'views', documents: 'other', publish: 'publish' };

/** Whether a segment shows one of the tree's sections; the sets (the groups of views and sheets) are shown by Views and Layouts, each with its own kinds. */
export function segmentShowsSection(segment: Segment, section: Section): boolean {
  if (segment === 'all') return section !== 'publish';
  const home = SECTION_SEGMENT[section];
  return home === 'sets' ? segment === 'views' || segment === 'layouts' : home === segment;
}

export function readSegment(storage: Pick<Storage, 'getItem'> | null | undefined): Segment {
  try {
    const v = storage?.getItem(SEGMENT_KEY);
    return (SEGMENTS as readonly string[]).includes(v ?? '') ? (v as Segment) : 'all';
  } catch { return 'all'; }
}

export function writeSegment(storage: Pick<Storage, 'setItem'> | null | undefined, segment: Segment): void {
  try { storage?.setItem(SEGMENT_KEY, segment); } catch { /* a convenience only */ }
}

/** The arrow keys of the radio group: the next or previous segment, wrapping; Home and End go to the ends. */
export function segmentAfterKey(current: Segment, key: string): Segment | null {
  const i = SEGMENTS.indexOf(current);
  switch (key) {
    case 'ArrowRight': case 'ArrowDown': return SEGMENTS[(i + 1) % SEGMENTS.length];
    case 'ArrowLeft': case 'ArrowUp': return SEGMENTS[(i + SEGMENTS.length - 1) % SEGMENTS.length];
    case 'Home': return SEGMENTS[0];
    case 'End': return SEGMENTS[SEGMENTS.length - 1];
    default: return null;
  }
}
