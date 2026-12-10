/**
 * Where a settings dialog keeps what it sets (docs/plan-ui-settings-inventory.md, step 0 of T3): on this computer for every
 * project, in the project, or in the project with exchange files to carry it elsewhere. Said once per dialog, by the dialog's id,
 * and shown by `ScopeNote` under it. Labels only: no setting moves.
 */

export type Scope = 'computer' | 'project' | 'projectExchange' | 'quality';

/** The sentences, one phrase each for the translations. */
export const SCOPE_NOTE: Record<Scope, string> = {
  computer: 'Kept on this computer, for every project.',
  project: 'Kept in this project.',
  projectExchange: 'Kept in this project; exchange files carry copies to other projects.',
  quality: 'Rendering is kept on this computer, Precision in this project.',
};

/** The small badge on a field that sits among others of another scope (Preferences: Diagram colours, the project's points). */
export const SAVED_IN_PROJECT = 'Saved in the project';

/** The settings dialogs by the id the store's `dialog` holds. Dialogs of both kinds (Hatch patterns: the project's and My patterns) or unchecked ones are left out. */
export const DIALOG_SCOPE: Record<string, Scope> = {
  // The user's own, on this computer.
  interface: 'computer', interfaceStyle: 'computer', quickTools: 'computer', myTools: 'computer', ribbonTools: 'computer', shortcuts: 'computer',
  tempDimProperties: 'computer', render: 'computer',
  // The project's.
  standards: 'projectExchange', dxfStandards: 'projectExchange', fieldAliases: 'projectExchange', mapTypes: 'projectExchange', typePacks: 'projectExchange',
  draftLayers: 'project', objectStyles: 'project', location: 'project', cutOrder: 'project', classLayers: 'project', viewStyles: 'project',
  materials: 'project', materialStandards: 'project', materialGraphicsSets: 'project', markRules: 'project', thermalSettings: 'project',
  profiles: 'project', profileLibraries: 'project', projectInfo: 'project', rules: 'project', classifications: 'project', projectFolder: 'project',
  links: 'project', versions: 'project', phases: 'project', 'planning.calendar': 'project',
  // One dialog, two places.
  displayQuality: 'quality',
};

/** The sentence under the dialog with this id; null when it says none (Preferences and Project settings have their own footers). */
export const scopeNote = (dialog: string | null): string | null => {
  const scope = dialog ? DIALOG_SCOPE[dialog] : undefined;
  return scope ? SCOPE_NOTE[scope] : null;
};
