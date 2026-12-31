/**
 * Words from other programs for Lapin's commands (audit P10, docs/plan-unified-modelling.md): a user from Revit, Archicad,
 * AutoCAD or SketchUp types the word they know in Commands… (Ctrl+K) and finds the command by its Lapin name, the row saying
 * "Revit: grid" so the Lapin word is learnt too. Only aliases: no command, shortcut or typed word is renamed, and the
 * command line's own words stay in `viewport/cad/vocabulary.json`. One row is `program | word | command id`.
 */

export type AliasProgram = 'Revit' | 'Archicad' | 'AutoCAD' | 'SketchUp' | 'Vectorworks';

export interface CommandAlias { program: AliasProgram; word: string; id: string }

const ROWS = `
Revit | grid | drafting.axis
Revit | grid lines | drafting.grid
Revit | level | manage.levels
Revit | levels | manage.levels
Revit | storey | manage.levels
Revit | story | manage.levels
Revit | family | architecture.buildingElementTypes
Revit | families | architecture.buildingElementTypes
Revit | type properties | architecture.buildingElementTypes
Revit | system family | architecture.wallTypes
Revit | slab | architecture.slab
Revit | toposurface | civil.terrainOutline
Revit | topography | civil.terrainOutline
Revit | mullion | architecture.curtainWall
Revit | curtain grid | architecture.curtainWall
Revit | model line | cad.line
Revit | detail line | cad.line
Revit | detail component | cad.symbol
Revit | filled region | cad.hatch
Revit | masking region | cad.wipeout
Revit | text note | drafting.text
Revit | keynote | cad.tag
Revit | tag all | drafting.tagByCategory
Revit | tag by category | drafting.tagByCategory
Revit | aligned dimension | drafting.dimension
Revit | spot elevation | civil.spot
Revit | spot slope | civil.slopeTag
Revit | visibility graphics | view.graphicsVg
Revit | visibility/graphics | view.graphicsVg
Revit | vv | view.graphicsVg
Revit | vg | view.graphicsVg
Revit | graphic overrides | view.graphicsVg
Revit | temporary hide | view.hide
Revit | temporary isolate | view.isolate
Revit | reveal hidden | view.unhide
Revit | unhide all | view.unhide
Revit | crop region | drafting.viewBoundary
Revit | crop view | drafting.viewBoundary
Revit | revision cloud | cad.revcloud
Revit | linked model | manage.links
Revit | link revit | manage.links
Revit | link ifc | manage.links
Revit | link cad | manage.links
Revit | import cad | drafting.importDxf
Revit | join geometry | architecture.join
Revit | cut geometry | modify.solidSubtract
Revit | trim extend to corner | modify.trimExtend
Revit | lock | modify.pin
Revit | match type properties | modify.match
Revit | assembly | modify.component
Revit | area plan | architecture.area
Revit | room separator | architecture.roomDivider
Revit | color scheme | architecture.areaSchemes
Revit | color fill legend | architecture.colorLegend
Revit | shaft opening | architecture.opening
Revit | wall opening | architecture.opening
Revit | structural column | structure.column
Revit | structural framing | structure.beam
Revit | structural floor | structure.floor
Revit | foundation | structure.padsUnderColumns
Revit | elevation | view.elevations
Revit | building elevation | view.elevations
Revit | interior elevation | view.freeElevation
Revit | section view | view.section
Revit | drafting view | view.drafting
Revit | default 3d view | view.3d
Revit | walkthrough | view.renderMovie
Revit | view range | view.range
Revit | view template | view.settings
Revit | view filters | manage.viewFilters
Revit | print | manage.publish
Revit | export dwg | manage.dxfProfiles
Revit | project information | manage.projectSettings
Revit | project units | manage.projectSettings
Revit | worksets | manage.links
Revit | split face | modify.split
Revit | paint | architecture.finishPainter
Revit | wall sweep | architecture.wallSweep
Revit | reveal | architecture.wallReveal
Archicad | zone | architecture.room
Archicad | zones | architecture.room
Archicad | zone stamp | architecture.roomTag
Archicad | story settings | manage.levels
Archicad | stories | manage.levels
Archicad | morph | studio.extrude
Archicad | mesh | civil.terrainOutline
Archicad | fill | cad.hatch
Archicad | worksheet | view.drafting
Archicad | detail | view.callout
Archicad | drawing | app.placeOnSheet
Archicad | layout | sheet
Archicad | solid element operations | modify.solidOps
Archicad | seo | modify.solidOps
Archicad | trace and reference | app.trace
Archicad | graphic override | view.graphicsVg
Archicad | publisher | manage.publish
Archicad | hotlink | manage.links
Archicad | grid element | drafting.axis
Archicad | grid system | drafting.grid
Archicad | label | cad.tag
Archicad | level dimension | civil.spot
Archicad | skylight | architecture.window
Archicad | beam | structure.beam
Archicad | marquee | view.marquee
Archicad | eyedropper | app.eyedropper
Archicad | magic wand | modify.similar
Archicad | pet palette | view.methodPalette
Archicad | info box | view.methodPalette
Archicad | tool settings | view.methodPalette
Archicad | attribute manager | manage.hatchPatterns
Archicad | surface | manage.materialGraphicsSets
AutoCAD | pl | cad.pline
AutoCAD | rec | cad.rect
AutoCAD | rectang | cad.rect
AutoCAD | block | cad.symbol
AutoCAD | insert | cad.symbol
AutoCAD | wblock | cad.saveSymbol
AutoCAD | make block | cad.symbol
AutoCAD | xref | manage.links
AutoCAD | external reference | manage.links
AutoCAD | attach | manage.links
AutoCAD | layer | cad.layerVis
AutoCAD | layers | cad.layerVis
AutoCAD | dimlinear | drafting.dimension
AutoCAD | dimaligned | drafting.dimension
AutoCAD | mtext | drafting.text
AutoCAD | dtext | drafting.text
AutoCAD | mleader | drafting.leaderNote
AutoCAD | qleader | drafting.leaderNote
AutoCAD | boundary | architecture.roomOutline
AutoCAD | dist | measure
AutoCAD | distance | measure
AutoCAD | matchprop | modify.match
AutoCAD | match properties | modify.match
AutoCAD | viewport | view.inset
AutoCAD | plot | manage.publish
AutoCAD | audit | manage.check
AutoCAD | break | modify.split
AutoCAD | measure | cad.divide
AutoCAD | pedit | cad.join
AutoCAD | donut | cad.circle
AutoCAD | revcloud | cad.revcloud
AutoCAD | erase | modify.delete
AutoCAD | dxf import | drafting.importDxf
AutoCAD | dwgattach | drafting.importDxf
AutoCAD | dwg import | drafting.importDxf
AutoCAD | open dwg | drafting.importDxf
AutoCAD | undo history | app.undoHistory
SketchUp | push pull | studio.pushPull
SketchUp | pushpull | studio.pushPull
SketchUp | tape measure | studio.sketch.tape
SketchUp | paint bucket | architecture.finishPainter
SketchUp | components | modify.component
SketchUp | section plane | view.section
SketchUp | intersect faces | modify.solidIntersect
SketchUp | solid tools | modify.solidOps
SketchUp | outer shell | modify.solidUnion
SketchUp | tags | view.layers
SketchUp | styles | view.style
SketchUp | shadows | view.sun
SketchUp | scenes | app.bookmarkSave.1
SketchUp | sandbox | civil.contourTerrain
SketchUp | from contours | civil.contourTerrain
SketchUp | 2 point arc | cad.arc
SketchUp | rotated rectangle | cad.rect
SketchUp | eraser | modify.delete
SketchUp | orbit | view.orbitSelection
SketchUp | zoom extents | app.zoomFit
SketchUp | zoom window | app.zoomRegion
SketchUp | previous | app.zoomPrevious
SketchUp | explode | cad.explode
SketchUp | make group | modify.group
SketchUp | make component | modify.component
Vectorworks | design layer | manage.levels
Vectorworks | design layers | manage.levels
Vectorworks | sheet layer | sheet
Vectorworks | viewport | app.placeOnSheet
Vectorworks | symbol | cad.symbol
Vectorworks | class | cad.layerVis
Vectorworks | classes | cad.layerVis
Vectorworks | extrude | studio.extrude
Vectorworks | push pull | studio.pushPull
Vectorworks | clip cube | view.sectionBox
Vectorworks | hybrid symbol | modify.component
Vectorworks | fillet | cad.fillet
Vectorworks | offset | cad.offset
`;

export const COMMAND_ALIASES: readonly CommandAlias[] = ROWS.trim().split('\n').map((line) => {
  const [program, word, id] = line.split('|').map((x) => x.trim());
  return { program: program as AliasProgram, word, id };
});

/** The aliases of a command: its other programs' words. */
export function aliasesOf(id: string): CommandAlias[] { return COMMAND_ALIASES.filter((a) => a.id === id); }

/**
 * The alias a query found a command by, when the command's own name did not carry the words: "Revit · grid". Null when the
 * name (or category) already matched, or no alias of the command holds every word.
 */
export function matchedAlias(id: string, words: readonly string[], nameMatched: boolean, usedTo: AliasProgram | null = null): CommandAlias | null {
  if (nameMatched || !words.length) return null;
  const found = aliasesOf(id).filter((a) => words.every((w) => a.word.toLowerCase().includes(w)));
  return found.find((a) => a.program === usedTo) ?? found[0] ?? null;
}

/** The program a user said they are used to (audit P37, Preferences' `usedTo`), as the aliases name it. */
export const ALIAS_PROGRAM: Record<string, AliasProgram> = { revit: 'Revit', archicad: 'Archicad', autocad: 'AutoCAD', sketchup: 'SketchUp', vectorworks: 'Vectorworks' };

/** Whether some alias of the command, in that program, holds every word: the palette ranks such a command first. */
export function programAliasMatches(id: string, words: readonly string[], program: AliasProgram | null): boolean {
  return !!program && words.length > 0 && aliasesOf(id).some((a) => a.program === program && words.every((w) => a.word.toLowerCase().includes(w)));
}
