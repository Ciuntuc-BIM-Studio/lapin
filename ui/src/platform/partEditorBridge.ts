/**
 * The Parts editor opened from another module (the shell's *Edit body*, decision 3752) without that module depending on
 * `studio`: Studio, when the product has it, registers how a part (its type's id) is opened in its edit mode.
 */

type Opener = (typeId: string) => Promise<string | null>;

let opener: Opener | null = null;

/** Studio's way of opening a part in the Parts editor (null: no Studio in this product). */
export function setPartEditor(o: Opener | null): void {
  opener = o;
}

/** Whether this product has a Parts editor. */
export const hasPartEditor = (): boolean => opener != null;

/** Open the part in the Parts editor: the placed part it is edited on, or null when it could not be opened or there is no editor. */
export async function openPartEditor(typeId: string): Promise<string | null> {
  return opener ? opener(typeId) : null;
}
