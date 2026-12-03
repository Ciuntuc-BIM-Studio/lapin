/**
 * Where the realistic view's detailed vegetation (vegetation.ts) gets its plants: the classes whose elements are drawn as
 * plants and the engine query that says where each plant of them stands (`{ids}` → `{items: PlantingPlants[]}`). The
 * app's own is the planting (civil.plantInstances); an extension adds its own (SDK 1.2, `addPlantSource`: a garden's beds).
 * While the plants are drawn, the element's own body is unseen but still picked, except the parts its source keeps seen.
 */

export interface PlantSource {
  /** The classes whose elements' plants it gives (LapinPlanting). */
  classes: readonly string[];
  /** The engine query asked for them: `{ids}` → `{items: [{id, species, plants}]}` (vegetation.ts, PlantingPlants). */
  query: string;
  /** The parts of the element's body (their keys) left seen while its plants are drawn (a raised bed's soil). */
  keepParts?: (part: string) => boolean;
}

const SOURCES: PlantSource[] = [{ classes: ['LapinPlanting'], query: 'civil.plantInstances' }];

/** Adds a source of plants (an extension's); returns what takes it out again. A class another source has is refused. */
export function addPlantSource(source: PlantSource): () => void {
  if (!source || !Array.isArray(source.classes) || !source.classes.length || typeof source.query !== 'string' || !/^[\w-]+\.[\w.-]+$/.test(source.query)) {
    throw new Error('A plant source names its classes and its engine query ("module.query").');
  }
  for (const c of source.classes) if (plantSourceOf(c)) throw new Error(`The class ${c} has its plants from another source already.`);
  const own: PlantSource = { classes: [...source.classes], query: source.query, keepParts: source.keepParts };
  SOURCES.push(own);
  return () => { const i = SOURCES.indexOf(own); if (i >= 0) SOURCES.splice(i, 1); };
}

/** The source of a class's plants; undefined when its elements are not drawn as plants. */
export function plantSourceOf(type: string | undefined): PlantSource | undefined {
  return type ? SOURCES.find((s) => s.classes.includes(type)) : undefined;
}
