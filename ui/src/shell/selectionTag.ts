/**
 * What the selection toolbar's tag says (forum topic 661): the class of what is selected and how many when they are all alike
 * ("Door · 2"), else only how many ("2 elements", the classes in its tooltip), never the first one's class standing for the lot.
 */

export interface SelectionTag { kind: 'one' | 'same' | 'mixed'; count: number; /** The class label of one, or of many alike; the classes of a mixed selection, in order. */ labels: string[] }

/** The tag of a selection whose elements are of these classes (their labels, in selection order). */
export function selectionTag(labels: readonly string[]): SelectionTag {
  const count = labels.length;
  const distinct = [...new Set(labels)];
  return { kind: count <= 1 ? 'one' : distinct.length === 1 ? 'same' : 'mixed', count, labels: distinct };
}
