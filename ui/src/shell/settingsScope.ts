/**
 * Where a settings dialog keeps what it sets (docs/plan-ui-settings-inventory.md, step 0 of T3): on this computer for every
 * project, in the project, or in the project with exchange files to carry it elsewhere. Said once per dialog, by the dialog's id,
 * and shown by `ScopeNote` under it. Labels only: no setting moves.
 */

export type Scope = 'computer' | 'project' | 'projectExchange' | 'view3d' | 'render';

/** The sentences, one phrase each for the translations. */
export const SCOPE_NOTE: Record<Scope, string> = {
  computer: 'Kept on this computer, for every project.',
  project: 'Kept in this project.',
  projectExchange: 'Kept in this project; exchange files carry copies to other projects.',
  view3d: 'The sun is kept with the 3D view in this project, the sky and landscape in the project.',
  render: 'The preset is kept with the 3D view in this project; when a picture is done and denoising stay on this computer.',
};

/** The small badge on a field that sits among others of another scope (Preferences: Diagram colours, the project's points). */
export const SAVED_IN_PROJECT = 'Saved in the project';

/**
 * Settings shown on a view's own bar rather than in a dialog, kept with that view in the project (decision 2591, T3 step 4a; before,
 * on this computer): a plan's underlay colour and opacity, and its true north up. Their tooltips say so.
 */
export const VIEW_KEPT: Record<string, string> = {
  underlayColour: 'Underlay colour (saved with the view)',
  underlayOpacity: 'Underlay opacity (saved with the view)',
  trueNorthOn: 'True north up (saved with the view): click for project north',
  trueNorthOff: 'Project north up (saved with the view): click to turn the plan to true north',
};

/** The Sun panel's line naming the 3D view whose sun it shows (T3 step 4b, decision 2630). */
export const SUN_KEPT = 'Saved with the 3D view:';

/**
 * The Render dialog's two kinds of fields (T3 step 4b, decision 2632): the preset is the 3D view's, when a picture is done and
 * denoising the computer's (its graphics card). Their group headings say so.
 */
export const RENDER_KEPT = {
  preset: 'Saved with the 3D view',
  computer: 'Kept on this computer',
};

/** The settings dialogs by the id the store's `dialog` holds. Dialogs of both kinds (Hatch patterns: the project's and My patterns) or unchecked ones are left out. */
export const DIALOG_SCOPE: Record<string, Scope> = {
  // The user's own, on this computer.
  interface: 'computer', interfaceStyle: 'computer', quickTools: 'computer', myTools: 'computer', ribbonTools: 'computer', shortcuts: 'computer',
  tempDimProperties: 'computer', displayQuality: 'computer',
  // The project's.
  standards: 'projectExchange', dxfStandards: 'projectExchange', fieldAliases: 'projectExchange', mapTypes: 'projectExchange', typePacks: 'projectExchange',
  draftLayers: 'project', objectStyles: 'project', location: 'project', cutOrder: 'project', classLayers: 'project', viewStyles: 'project',
  materials: 'project', materialStandards: 'project', materialGraphicsSets: 'project', markRules: 'project', thermalSettings: 'project', surveyCodes: 'project',
  profiles: 'project', profileLibraries: 'project', projectInfo: 'project', rules: 'project', classifications: 'project', projectFolder: 'project',
  links: 'project', versions: 'project', phases: 'project', designOptions: 'project', 'planning.calendar': 'project', displayPrecision: 'project', sunDefaults: 'project',
  // One dialog, two places (T3 step 4b): the 3D view's and the project's, or the 3D view's and this computer's.
  sun: 'view3d', render: 'render',
};

/** The sentence under the dialog with this id; null when it says none (Preferences and Project settings have their own footers). */
export const scopeNote = (dialog: string | null): string | null => {
  const scope = dialog ? DIALOG_SCOPE[dialog] : undefined;
  return scope ? SCOPE_NOTE[scope] : null;
};

/** The line a dialog says when Manage → Project settings… also lists it (T3 steps 5 and 6): the note at the old place, where its ribbon button may be gone. */
export const IN_PROJECT_SETTINGS = 'Also listed in Manage → Project settings…';

/** The dialogs Project settings lists, by the id the store's `dialog` holds. */
export const LISTED_IN_PROJECT_SETTINGS: ReadonlySet<string> = new Set([
  'standards', 'dxfStandards', 'fieldAliases', 'mapTypes', 'typePacks', 'classLayers', 'cutOrder', 'objectStyles', 'markRules', 'thermalSettings', 'surveyCodes',
  'rules', 'classifications', 'projectFolder', 'documentTemplates', 'titleBlocks', 'links', 'versions', 'references', 'viewStyles', 'profiles', 'profileLibraries',
]);

/** The second sentence under the dialog with this id; null when Project settings does not list it. */
export const projectSettingsNote = (dialog: string | null): string | null => (dialog && LISTED_IN_PROJECT_SETTINGS.has(dialog) ? IN_PROJECT_SETTINGS : null);
