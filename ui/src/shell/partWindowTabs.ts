/**
 * The ribbon of a Parts editor window (docs/plan-parts-editor-window.md §4.1): the part's tabs only, the project's absent (not greyed):
 * Draft and Studio (sketches, solids, the part's own tools), the tabs whose tools make a part's members (Architecture's walls and
 * floors, Interior's furniture, Structure's frames), Annotate (dimensions), View and Manage (materials, settings). Site, MEP, the
 * steel, timber and rebar tabs, Construction and Render are the project's. My tools and the contextual tabs stay. The workspace does
 * not choose them there: a workspace without Studio would leave the part without its tools.
 */
export const PART_WINDOW_TABS: readonly string[] = ['draft', 'studio', 'architecture', 'interior', 'structure', 'annotate', 'view', 'manage'];

/** The workspace's tabs as a window shows them: all of them in the project's windows, the part's only in a part window. */
export function tabsForWindow<T extends { id: string }>(tabs: readonly T[], partWindow: boolean): T[] {
  return partWindow ? tabs.filter((t) => PART_WINDOW_TABS.includes(t.id)) : [...tabs];
}
