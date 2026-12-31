/**
 * An engine error as a person reads it (audit P16a): the engine's messages name things by their GlobalId and IFC class
 * ("There is no IfcBuildingStorey 0TrwQ…"). The text shown puts the element's own name where its id stood (or says it is no
 * longer in the model) and the class in words ("building storey"); the engine's own text stays under "Details".
 */

import type { NodeDto } from './protocol';

/** An IFC GlobalId: 22 characters of base 64 (0-9, A-Z, a-z, _ and $), at least one digit or mixed case so a long word is not taken for one. */
const ID = /(?<![0-9A-Za-z_$])[0-9A-Za-z_$]{22}(?![0-9A-Za-z_$])/g;
const looksLikeId = (s: string) => /[0-9_$]/.test(s) || (/[a-z]/.test(s) && /[A-Z]/.test(s));

/** "IfcBuildingStorey" as "building storey". */
export function classWords(ifcClass: string): string {
  const w = ifcClass.replace(/^Ifc/, '').replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/([A-Z]+)([A-Z][a-z])/g, '$1 $2').toLowerCase();
  return w || ifcClass;
}

/** The message with ids replaced by names and `Ifc…` classes by words; `details` is the raw text when anything changed, else null. */
export function humanizeError(message: string, nodes: ReadonlyMap<string, Pick<NodeDto, 'name' | 'type'>>, say: (phrase: string) => string = (p) => p): { text: string; details: string | null } {
  let text = message;
  const words = (c: string) => say(classWords(c));
  const gone = say('that is not in the model any more');
  // "no IfcBuildingStorey 0Trw…": the class and the id as one thing.
  text = text.replace(new RegExp(`\\b(Ifc[A-Za-z0-9]+) (${ID.source})`, 'g'), (m, cls: string, id: string) => {
    if (!looksLikeId(id)) return m;
    const n = nodes.get(id);
    return n ? `${words(cls)} “${n.name || words(n.type)}”` : `${words(cls)} ${gone}`;
  });
  text = text.replace(new RegExp(`\\b([Nn]o|[Uu]nknown) (${ID.source})`, 'g'), (m, w: string, id: string) =>
    looksLikeId(id) && !nodes.has(id) ? `${w} ${say('such element')}` : m);
  text = text.replace(ID, (id) => {
    if (!looksLikeId(id)) return id;
    const n = nodes.get(id);
    return n ? `“${n.name || words(n.type)}”` : say('an element that is not in the model any more');
  });
  text = text.replace(/\bIfc[A-Z][A-Za-z0-9]*\b/g, (c) => words(c));
  return { text, details: text === message ? null : message };
}
