# Dialogs: one frame, one footer, one field row

Tracks audit P1, P3 and P23 of `docs/audit-2026-12-24.md` (decisions 4563–4566). Update it when a dialog moves.

## The rules

- **Footer (P1).** Every dialog's footer is `DialogFooter` (`ui/src/shell/Dialog.tsx`), the only place that renders `.dialog-foot`;
  `shell/DialogFooter.test.tsx` fails on any other.
  - `mode="live"`: the changes apply as they are made, so a single **Close** (a primary button: Enter in a field closes it,
    `livePrimary={false}` where it must not).
  - `mode="commit"`: **Cancel** and a verb-named primary (Apply, Save, Import, Convert…), the primary last at the right; `extra`
    (Reset, Import…) and `note`/`error` are left of the spacer.
  - No mode: the children as they come, for a footer with a flow of its own (a wizard's Back / Next, a run bar with several
    actions). New dialogs should use a mode.
  - Enter in a one-line field presses the footer's primary (audit P2, `useDialogLayer`).
- **Frame (P3).** `DialogFrame` (`shell/DialogFrame.tsx`) is the default (`useDialogFrames.newFrame`, on unless the user unticked
  it in View → Interface…; an older build's stored "off" that the user never chose counts as the default). A dialog adopts the
  frame's `FrameGroup` / `FrameRow` (label, control, a fixed column for Pick, Edit and reset) instead of its own `dl`/grid.
- **Pin as panel (P23).** A dialog in `PINNABLE` (`app/pinned.ts`) shows `PinButton` in its head (`Dialog` with `resizable` and
  `pin`, `DialogFrame` with `pin`, or the button by hand); pinned, it is a tab of the Properties dock (`shell/PinnedPanel.tsx`),
  live. Pinned now: **Visibility / Graphics**, **Materials**. Add an id to `PINNABLE` and a `PinButton` to the head to pin another;
  its own state must apply as it is made (no Cancel).

## On the frame or the shared field row

- `modules/architecture/FieldScheduleDialog.tsx`
- `modules/architecture/FieldTemplatesDialog.tsx`
- `modules/archicad/LibraryPartsDialog.tsx`
- `modules/architecture/JoineryDialog.tsx`
- `modules/architecture/RoofDialog.tsx`
- `modules/architecture/SlabTypesDialog.tsx`
- `modules/architecture/StairTypesDialog.tsx`
- `modules/architecture/WallTypesDialog.tsx`
- `modules/core/HatchPatternsDialog.tsx`
- `modules/core/LibraryChoices.tsx`
- `modules/core/MaterialsDialog.tsx`
- `modules/core/ProfilesDialog.tsx`
- `modules/core/symbols/SymbolsDialog.tsx`
- `modules/core/VisibilityDialog.tsx`
- `modules/cost/SchedulesDialog.tsx`
- `modules/drafting/DimensionRulesDialog.tsx`
- `modules/furniture/FurnitureLibraryDialog.tsx`
- `modules/furniture/FurnitureTypesDialog.tsx`
- `modules/mep/MepSection.tsx`
- `modules/structure/StructureTypesDialog.tsx`
- `modules/wood/FrameDialog.tsx`
- `shell/FieldRow.tsx`
- `shell/props/PropRow.tsx`

Door and window configurator, wall, floor (slab), stair, structure and furniture types, roofs, the libraries (hatches, profiles,
symbols, line types) and **Materials** (with its R382 fixes: the name / category / "Draws as" row wraps without squeezing its
boxes, a map's label sits level with its picture) were already on the frame; the frame being the default is what P3 changes for
them. **Dimension rules** moved onto `FrameRow` in the first pass; **Visibility / Graphics** and the schedule dialogs in the second (below).

## Not yet on the frame (footer migrated, fields still their own grid)

The frame on or off (View → Interface…) chooses between the two shapes of a migrated dialog; one body serves both.

- **Visibility / Graphics** (`modules/core/VisibilityDialog.tsx`): `DialogFrame` with `pin="visibility"` (the head's Pin as panel, so the pinned dock tab is the same component), no rail or preview; the body (graphics set row, tabs, tables) in the centre, the footer a live `DialogFooter`. The Level of development, Hidden lines and "Only this view's own annotations" rows are `FrameRow`s; the category tables stay tables (they are grids of many columns, not label and control).
- **Schedules** (`modules/cost/SchedulesDialog.tsx`, `modules/architecture/FieldScheduleDialog.tsx`, `modules/architecture/FieldTemplatesDialog.tsx`): `DialogFrame` (a small frame for the list and the templates). In the field schedule's editor the source (Rows) and the totals / grouping tick boxes are `FrameRow`s; the lists of group, column, sort and subtotal fields stay their own rows. The schedule's side settings (`viewport/ScheduleSettings.tsx`) are a panel of the schedule's view, not a dialog, and are not on the frame.
- `DialogFrame` got `testId` (the old dialog's `data-testid`, so scenes and tests find it), `backdropCloses` (a click on the backdrop closes it, as the old dialogs did) and `rawTitle` (a schedule's own name is never translated).

## Not yet on the frame (footer migrated, fields still their own grid)

- `App.tsx`
- `help/AskDialog.tsx`
- `modules/analysis/LoadsDialog.tsx`
- `modules/analysis/ResultsDialog.tsx`
- `modules/archicad/ArchicadReceiveDialog.tsx`
- `modules/archicad/ArchicadSendDialog.tsx`
- `modules/architecture/AreaSchemesDialog.tsx`
- `modules/architecture/BalconyDialog.tsx`
- `modules/architecture/Ceilings.tsx`
- `modules/architecture/Closures.tsx`
- `modules/architecture/CurtainCellsDialog.tsx`
- `modules/architecture/CurtainGridDialog.tsx`
- `modules/architecture/CurtainMembersDialog.tsx`
- `modules/architecture/CurtainSystems.tsx`
- `modules/architecture/CurtainWallDialog.tsx`
- `modules/architecture/Egress.tsx`
- `modules/architecture/EnergyExportDialog.tsx`
- `modules/architecture/JoineryData.tsx`
- `modules/architecture/JoineryStylesDialog.tsx`
- `modules/architecture/OpeningDialog.tsx`
- `modules/architecture/RoofCutoutDialog.tsx`
- `modules/architecture/RoomColorsDialog.tsx`
- `modules/architecture/RoomFinishes.tsx`
- `modules/architecture/RoomTagDialog.tsx`
- `modules/architecture/Skirtings.tsx`
- `modules/architecture/SlabEdgeFinishDialog.tsx`
- `modules/architecture/Sunshades.tsx`
- `modules/architecture/TypeFiles.tsx`
- `modules/architecture/UnderStairDialog.tsx`
- `modules/architecture/WallFromSolidsDialog.tsx`
- `modules/architecture/WallProfileDialog.tsx`
- `modules/architecture/gates/GateTypesDialog.tsx`
- `modules/architecture/shell/StylesDialog.tsx`
- `modules/civil/BrushDialog.tsx`
- `modules/civil/CorridorDialog.tsx`
- `modules/civil/EntourageKindsDialog.tsx`
- `modules/civil/HardscapeTypesDialog.tsx`
- `modules/civil/MapImportDialog.tsx`
- `modules/civil/PlantCatalogueDialog.tsx`
- `modules/civil/PortalDialog.tsx`
- `modules/civil/TerrainPointsDialog.tsx`
- `modules/civil/TunnelDialog.tsx`
- `modules/clash/ClashDialog.tsx`
- `modules/core/BrowserSetsDialog.tsx`
- `modules/core/CdeAdmin.tsx`
- `modules/core/ClassLayersDialog.tsx`
- `modules/core/ComponentsDialog.tsx`
- `modules/core/CopyToStoreysDialog.tsx`
- `modules/core/CutOrderDialog.tsx`
- `modules/core/DisplayQualityDialog.tsx`
- `modules/core/DxfStandardsDialog.tsx`
- `modules/core/ElementGraphicsDialog.tsx`
- `modules/core/ExchangeExportDialog.tsx`
- `modules/core/ExportHtmlDialog.tsx`
- `modules/core/ExportMeshDialog.tsx`
- `modules/core/ExportSelectionDialog.tsx`
- `modules/core/FieldAliasesDialog.tsx`
- `modules/core/FindByIdDialog.tsx`
- `modules/core/ImportIfcDialog.tsx`
- `modules/core/InsetPickDialog.tsx`
- `modules/core/JgExportDialog.tsx`
- `modules/core/LevelsDialog.tsx`
- `modules/core/LinksDialog.tsx`
- `modules/core/LocationDialog.tsx`
- `modules/core/MapTypesDialog.tsx`
- `modules/core/MarkRulesDialog.tsx`
- `modules/core/MaterialGraphicsSetsDialog.tsx`
- `modules/core/MaterialStandardsDialog.tsx`
- `modules/core/MoveToStoreyDialog.tsx`
- `modules/core/NewLevelsDialog.tsx`
- `modules/core/ObjectStylesDialog.tsx`
- `modules/core/PendingDialog.tsx`
- `modules/core/PlanStoreys.tsx`
- `modules/core/ProjectTypesDialog.tsx`
- `modules/core/PurgePlanesDialog.tsx`
- `modules/core/QuickSelectDialog.tsx`
- `modules/core/RemoteDialog.tsx`
- `modules/core/RenderDialog.tsx`
- `modules/core/RenderMovieDialog.tsx`
- `modules/core/RenderQueueDialog.tsx`
- `modules/core/SaveHatchDialog.tsx`
- `modules/core/SectionsDialog.tsx`
- `modules/core/SendToBlenderDialog.tsx`
- `modules/core/SendToRendererDialog.tsx`
- `modules/core/ShopDrawingDialog.tsx`
- `modules/core/StandardsDialog.tsx`
- `modules/core/SunDialog.tsx`
- `modules/core/TempDimPropertiesDialog.tsx`
- `modules/core/ThermalSettingsDialog.tsx`
- `modules/core/TypePacksDialog.tsx`
- `modules/core/VersionsDialog.tsx`
- `modules/core/ViewRangeDialog.tsx`
- `modules/core/ViewSettings.tsx`
- `modules/core/cde/CheckDialog.tsx`
- `modules/core/cde/IssueDialog.tsx`
- `modules/core/cde/ProjectFolderDialog.tsx`
- `modules/core/cde/pdfRemarks/RemarksDialog.tsx`
- `modules/core/classifications/ClassificationsDialog.tsx`
- `modules/core/coordination/CoordinationDialog.tsx`
- `modules/core/documents/DocumentsDialog.tsx`
- `modules/core/documents/ProjectInfoForm.tsx`
- `modules/core/documents/SaveTemplateButton.tsx`
- `modules/core/documents/TemplatesDialog.tsx`
- `modules/core/ids/IdsPanel.tsx`
- `modules/core/profileLibraries/ProfileLibrariesDialog.tsx`
- `modules/core/publish/PublishDialog.tsx`
- `modules/core/references/ReferencesDialog.tsx`
- `modules/core/remarks/RemarkListsDialog.tsx`
- `modules/core/remarks/RemarksDialog.tsx`
- `modules/core/rules/RulesDialog.tsx`
- `modules/core/symbols/SaveSymbolDialog.tsx`
- `modules/core/symbols/SymbolEditor.tsx`
- `modules/core/tables/ImportTableDialog.tsx`
- `modules/core/titleBlocks/TitleBlockDesigner.tsx`
- `modules/core/titleBlocks/TitleBlocksDialog.tsx`
- `modules/cost/MapArticlesDialog.tsx`
- `modules/cost/PriceListsDialog.tsx`
- `modules/daylight/DaylightDialog.tsx`
- `modules/drafting/GridDialog.tsx`
- `modules/drafting/ImportDxfDialog.tsx`
- `modules/drafting/ImportTraceDialog.tsx`
- `modules/drafting/LayersDialog.tsx`
- `modules/drafting/RenumberAxesDialog.tsx`
- `modules/drafting/TagByCategoryDialog.tsx`
- `modules/drafting/convert/ConvertDialog.tsx`
- `modules/drafting/convert/ConvertLayersDialog.tsx`
- `modules/drafting/table/TableEditor.tsx`
- `modules/earth/EarthDialog.tsx`
- `modules/furniture/UserModelsDialog.tsx`
- `modules/garden/CropLibraryDialog.tsx`
- `modules/garden/GreenhouseTypesDialog.tsx`
- `modules/mep/ConvertRunsDialog.tsx`
- `modules/mep/DeviceTypesDialog.tsx`
- `modules/mep/SymbolSetsDialog.tsx`
- `modules/mep/SystemsDialog.tsx`
- `modules/mep/circuits.tsx`
- `modules/mep/electrical.tsx`
- `modules/mep/fans/FanTypesDialog.tsx`
- `modules/mep/heating.tsx`
- `modules/mep/plumbing.tsx`
- `modules/mep/ventilation.tsx`
- `modules/options/CompareOptionsDialog.tsx`
- `modules/options/MoveToOptionDialog.tsx`
- `modules/options/OptionsDialog.tsx`
- `modules/phases/PhasesDialog.tsx`
- `modules/planning/AssignDialog.tsx`
- `modules/planning/CalendarDialog.tsx`
- `modules/planning/GenerateDialog.tsx`
- `modules/planning/ResourcesDialog.tsx`
- `modules/planning/SimulationDialogs.tsx`
- `modules/rebar/BarShapesDialog.tsx`
- `modules/rebar/BendingScheduleDialog.tsx`
- `modules/rebar/RebarDialogs.tsx`
- `modules/roofpanels/PanelLayoutDialog.tsx`
- `modules/roofpanels/ProfilesDialog.tsx`
- `modules/scan/DetectPanel.tsx`
- `modules/scan/ScanDialog.tsx`
- `modules/scripting/AskDialog.tsx`
- `modules/sitework/FormworkDialog.tsx`
- `modules/sitework/ScaffoldDialog.tsx`
- `modules/speckle/SpeckleReceiveDialog.tsx`
- `modules/speckle/SpeckleSendDialog.tsx`
- `modules/steel/HallDialog.tsx`
- `modules/steel/SdnfReportDialog.tsx`
- `modules/steel/SteelTypesDialog.tsx`
- `modules/structure/TypeTableImport.tsx`
- `modules/studio/BimifyDialog.tsx`
- `modules/studio/SavePartDialog.tsx`
- `modules/studio/domes/DomeDialog.tsx`
- `modules/studio/families/FamilyTools.tsx`
- `modules/studio/parts/PartsDialog.tsx`
- `modules/transport/ElevatorDialog.tsx`
- `platform/ImportPreview.tsx`
- `platform/lazyPart.tsx`
- `shell/CommandPalette.tsx`
- `shell/ConnectAgentDialog.tsx`
- `shell/ExtensionsDialog.tsx`
- `shell/FieldsInspector.tsx`
- `shell/HelpMenu.tsx`
- `shell/InterfaceDialog.tsx`
- `shell/InterfaceStyleDialog.tsx`
- `shell/MessagesDialog.tsx`
- `shell/MyToolsDialog.tsx`
- `shell/OptimizeIfcDialog.tsx`
- `shell/PlaceCatalog.tsx`
- `shell/PlaceOnSheetDialog.tsx`
- `shell/PreferencesDialog.tsx`
- `shell/ProjectSettingsDialog.tsx`
- `shell/ProjectTemplatesDialog.tsx`
- `shell/QuadEditorDialog.tsx`
- `shell/QuickToolsDialog.tsx`
- `shell/RibbonToolsDialog.tsx`
- `shell/Sharing.tsx`
- `shell/ShortcutsDialog.tsx`
- `shell/SideloadDialog.tsx`
