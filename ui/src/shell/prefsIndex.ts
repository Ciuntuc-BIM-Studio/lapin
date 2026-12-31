/**
 * Preferences' pages and the search over them (T3 of docs/plan-ui-consolidation.md, step 1). The pages group what the user sets
 * for themselves (kept on this computer); the ids of the older nine pages (general, grid, coords, display, colours, profiles,
 * libraries, python, sharing) keep working: a link or a guide scene that names one lands on the page that now holds it.
 * Every entry of `PREFS_INDEX` names a place on a page (`data-pref="<id>"` in PreferencesDialog.tsx); a search matches an entry's
 * label and its keywords, in English and in the language shown, and a click goes to the page and brings that place into view.
 */

export type Page = 'general' | 'display' | 'interface' | 'mouse' | 'keys' | 'grid' | 'libraries' | 'python';

/** The pages in order. `id`s are the ones the guide's scenes click (`data-field=prefs-<id>`): general, display, grid, libraries and python kept theirs. */
export const PAGES: { id: Page; label: string }[] = [
  { id: 'general', label: 'Language and new projects' },
  { id: 'display', label: 'Appearance' },
  { id: 'interface', label: 'Interface' },
  { id: 'mouse', label: 'Mouse and navigation' },
  { id: 'keys', label: 'Keyboard and commands' },
  { id: 'grid', label: 'Drawing' },
  { id: 'libraries', label: 'Libraries and sharing' },
  { id: 'python', label: 'Advanced' },
];

/** The page an older id (or a link from elsewhere in the app) now means. */
const LEGACY: Record<string, Page> = { coords: 'grid', colours: 'display', profiles: 'general', sharing: 'libraries' };
export function pageOf(id: string | null | undefined): Page | null {
  if (!id) return null;
  if (PAGES.some((p) => p.id === id)) return id as Page;
  return LEGACY[id] ?? null;
}

export interface PrefsEntry {
  /** The `data-pref` the place carries on its page. */
  id: string;
  page: Page;
  /** The place's name as the page shows it (an existing phrase, so the translations have it). */
  label: string;
  /** Other words someone looks it up by (English; the label's translation is searched too). */
  keywords?: string;
}

export const PREFS_INDEX: PrefsEntry[] = [
  { id: 'language', page: 'general', label: 'Language', keywords: 'translation interface text' },
  { id: 'new-projects', page: 'general', label: 'New projects', keywords: 'template start from material standard project templates' },
  { id: 'new-standards', page: 'general', label: 'Standards a new project offers', keywords: 'profile profiles sections EN AISC picker' },
  { id: 'saving', page: 'general', label: 'Saving', keywords: 'autosave recovery journal crash' },
  { id: 'undo-steps', page: 'general', label: 'Undo', keywords: 'undo redo history steps limit memory' },
  { id: 'level-review', page: 'general', label: 'Level changes', keywords: 'storey elevation height review confirm preview 3D halftone' },

  { id: 'theme', page: 'display', label: 'Theme', keywords: 'light dark classic contrast colours paper graphite' },
  { id: 'viewport', page: 'display', label: 'Viewport', keywords: 'background drawing areas panels white' },
  { id: 'display-quality', page: 'display', label: 'Display quality…', keywords: 'rendering resolution effects precision realistic' },
  { id: 'diagram', page: 'display', label: 'Diagram colours', keywords: 'pastel categories project palette' },
  { id: 'selection', page: 'display', label: 'Selection and preselection', keywords: 'highlight colour hover' },
  { id: 'edit-outline', page: 'display', label: 'Outline being edited', keywords: 'line colour thickness weight edge terrain' },
  { id: 'swatches', page: 'display', label: 'Colour swatches', keywords: 'palette recent colours' },

  { id: 'interface', page: 'interface', label: 'Interface', keywords: 'ribbon workspace preset panels rails quick tools my tools style' },
  { id: 'native-menu', page: 'interface', label: 'Use the macOS menu bar for the menus', keywords: 'menu bar mac native file edit' },
  { id: 'open-props', page: 'interface', label: 'Open Properties when something is selected or a tool starts', keywords: 'properties panel unfold' },
  { id: 'flow', page: 'interface', label: 'Flow extras', keywords: 'viewcube toolbar health tips keycaps ghost preview x-ray scrub' },
  { id: 'sounds', page: 'interface', label: 'Tactile feedback sounds (snap, place, undo)', keywords: 'sound audio click' },
  { id: 'role-hotbars', page: 'interface', label: 'Quick tools chosen for the workspace', keywords: 'hotbar role slots' },

  { id: 'nav-style', page: 'mouse', label: 'Mouse navigation', keywords: 'orbit pan zoom revit autocad archicad sketchup blender rhino' },
  { id: 'orbit-speed', page: 'mouse', label: 'Orbit speed', keywords: 'turn rotate slower close up' },
  { id: 'zoom-cursor', page: 'mouse', label: 'The wheel zooms to the cursor in 3D', keywords: 'zoom to cursor wheel' },
  { id: 'orbit-selection', page: 'mouse', label: 'Orbit round the selection in 3D', keywords: 'orbit around selection' },
  { id: 'drag-move', page: 'mouse', label: 'Hold a selected element for a moment, then drag it to move it in 3D', keywords: 'drag move' },
  { id: 'gizmo-3d', page: 'mouse', label: 'Gizmo in 3D', keywords: 'gizmo move rotate scale arrows rings studio axes x y z' },
  { id: 'drill', page: 'mouse', label: 'Clicks drill into assemblies', keywords: 'drill select group assembly' },
  { id: 'sketchup-keys', page: 'mouse', label: 'SketchUp’s one-letter keys in 3D', keywords: 'keys letters sketchup' },
  { id: 'double-click', page: 'mouse', label: 'A double click on an element opens its edit mode', keywords: 'edit sketch configurator' },
  { id: 'dimension-value-click', page: 'mouse', label: "A click on a dimension's value edits it; with an element selected at one of its ends, that element moves", keywords: 'dimension value type move' },
  { id: 'quad', page: 'mouse', label: 'Quad', keywords: 'context panel cursor properties commands right click levels hover editor learn frequent most used' },
  { id: 'cursor', page: 'mouse', label: 'Cursor', keywords: 'crosshair pointer hand arrow cross line' },
  { id: 'nudge', page: 'mouse', label: 'Nudge', keywords: 'arrow keys move selection step' },

  { id: 'letters', page: 'keys', label: 'Letter shortcuts (Revit-style)', keywords: 'keyboard command line alias WA' },
  { id: 'click-out', page: 'keys', label: 'A click outside an input box accepts it', keywords: 'enter value accept' },
  { id: 'shortcuts', page: 'keys', label: 'Keyboard shortcuts…', keywords: 'keys bindings aliases export' },

  { id: 'grid', page: 'grid', label: 'Grid', keywords: 'adaptive fixed step heavier line every snap to the grid major line' },
  { id: 'grid-show', page: 'grid', label: 'Grid in plans and 3D (F7)', keywords: 'show grid display' },
  { id: 'thin-lines', page: 'grid', label: 'Thin lines (TL)', keywords: 'line weight pen width' },
  { id: 'drafts-3d', page: 'grid', label: 'Drafts in 3D', keywords: 'drafted lines shapes' },
  { id: 'dxf-3d', page: 'grid', label: 'DXF in 3D', keywords: 'dxf drawing plane' },
  { id: 'snaps', page: 'grid', label: 'Object snaps', keywords: 'osnap endpoint midpoint centre tangent divisions distance from an end' },
  { id: 'snap-markers', page: 'grid', label: 'Snap markers', keywords: 'text size colour bold outline marker line callout' },
  { id: 'method-palette', page: 'grid', label: 'Drawing methods palette', keywords: 'line arcs rectangle icons tool methods' },
  { id: 'polar', page: 'grid', label: 'Polar tracking', keywords: 'angle 45 degrees line' },
  { id: 'temp-dims', page: 'grid', label: 'Temporary dimensions', keywords: 'measure from core faces axis reference line doors windows' },
  { id: 'coords', page: 'grid', label: 'Coordinates at the cursor', keywords: 'internal project survey ucs status line' },
  { id: 'points', page: 'grid', label: 'The project\'s points', keywords: 'origin base point survey point location' },
  { id: 'elevations', page: 'grid', label: 'Elevations at points', keywords: 'terrain levels altitude' },
  { id: 'ucs', page: 'grid', label: 'UCS', keywords: 'user coordinate system world axes' },

  { id: 'firm-folders', page: 'libraries', label: 'Firm folders', keywords: 'library libraries shared network symbols types line types hatches price lists' },
  { id: 'relay', page: 'libraries', label: 'Your own relay', keywords: 'share session server wss' },
  { id: 'lan', page: 'libraries', label: 'On this local network', keywords: 'port sharing' },

  { id: 'developer', page: 'python', label: 'Developer extras', keywords: 'script panel python console' },
  { id: 'python', page: 'python', label: 'Python', keywords: 'interpreter conda environment' },
  { id: 'editor', page: 'python', label: 'External editor', keywords: 'code text editor' },
];

const fold = (s: string) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();

/**
 * The entries a query asks for: every word of it (any order, any case, accents ignored) found in an entry's label, its keywords or
 * its page's name, in English or, through `translate`, in the language shown. Empty query: none.
 */
export function searchPrefs(query: string, translate: (s: string) => string = (s) => s, entries: PrefsEntry[] = PREFS_INDEX): PrefsEntry[] {
  const words = fold(query).split(/\s+/).filter(Boolean);
  if (words.length === 0) return [];
  const pageName = (id: Page) => PAGES.find((p) => p.id === id)!.label;
  return entries.filter((e) => {
    const hay = fold([e.label, translate(e.label), e.keywords ?? '', pageName(e.page), translate(pageName(e.page))].join(' '));
    return words.every((w) => hay.includes(w));
  });
}
