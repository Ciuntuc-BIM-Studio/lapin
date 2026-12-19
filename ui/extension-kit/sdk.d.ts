/** The types of `@lapin/sdk` v1 (1.6) for a plug-in's TypeScript (the object is ui/src/platform/sdk.ts's `sdk`). */
declare module '@lapin/sdk' {
  type Sdk = import('../src/platform/sdk').LapinSdk;
  export type ModuleExports = import('../src/platform/sdk').ModuleExports;
  export const version: Sdk['version'];
  export const versionParts: Sdk['versionParts'];
  export const execute: Sdk['execute'];
  export const query: Sdk['query'];
  export const useSession: Sdk['useSession'];
  export const useUi: Sdk['useUi'];
  export const select: Sdk['select'];
  export const notify: Sdk['notify'];
  export const focusPane: Sdk['focusPane'];
  export const useLang: Sdk['useLang'];
  export const t: Sdk['t'];
  export const promptText: Sdk['promptText'];
  export const FieldPicker: Sdk['FieldPicker'];
  export const PendingDialog: Sdk['PendingDialog'];
  export const saveFile: Sdk['saveFile'];
  export const safeFileName: Sdk['safeFileName'];
  export const openImportTable: Sdk['openImportTable'];
  export const module: Sdk['module'];
  // 1.1
  export const call: Sdk['call'];
  export const isDesktop: Sdk['isDesktop'];
  export const pickPath: Sdk['pickPath'];
  export const projectTitle: Sdk['projectTitle'];
  export const notifyProblem: Sdk['notifyProblem'];
  export const beginProgress: Sdk['beginProgress'];
  export const endProgress: Sdk['endProgress'];
  export const openIfcImport: Sdk['openIfcImport'];
  export const readSecret: Sdk['readSecret'];
  export const writeSecret: Sdk['writeSecret'];
  export const deleteSecret: Sdk['deleteSecret'];
  // 1.2
  export const addPlantKind: Sdk['addPlantKind'];
  export const addPlantSource: Sdk['addPlantSource'];
  export type PlantKindDef = import('../src/viewport/vegetation').PlantKindDef;
  export type MeshData = import('../src/viewport/vegetation').MeshData;
  export type PlantSource = import('../src/viewport/plantSources').PlantSource;
  // 1.3
  export const TypePreview: Sdk['TypePreview'];
  // 1.4
  export const openProject: Sdk['openProject'];
  // 1.5
  export const addPlantProvider: Sdk['addPlantProvider'];
  export const plantProfile: Sdk['plantProfile'];
  export const setPlantProfile: Sdk['setPlantProfile'];
  export type PlantProvider = import('../src/viewport/plantProviders').PlantProvider;
  export type PlantRequest = import('../src/viewport/plantProviders').PlantRequest;
  export type PlantPrototype = import('../src/viewport/plantProviders').PlantPrototype;
  export type PlantLevel = import('../src/viewport/plantProviders').PlantLevel;
  export type PlantPart = import('../src/viewport/plantProviders').PlantPart;
  export type PlantProfile = import('../src/viewport/plantProviders').PlantProfile;
  export type PlantSpecies = import('../src/viewport/vegetation').PlantSpecies;
  export const plantWorker: Sdk['plantWorker'];
  export const clearPlantCache: Sdk['clearPlantCache'];
  export const plantProviderStats: Sdk['plantProviderStats'];
  export type PlantData = import('../src/viewport/plantData').PlantData;
  export type PlantLevelData = import('../src/viewport/plantData').PlantLevelData;
  export type PlantPartData = import('../src/viewport/plantData').PlantPartData;
  export type PlantGeometryData = import('../src/viewport/plantData').PlantGeometryData;
  export type PlantMaterialData = import('../src/viewport/plantData').PlantMaterialData;
  export type PlantTextureData = import('../src/viewport/plantData').PlantTextureData;
  export type HydratedPlant = import('../src/viewport/plantData').HydratedPlant;
  export type PlantWorkerRequest = import('../src/viewport/plantWorker').PlantWorkerRequest;
  export type PlantWorkerPool = import('../src/viewport/plantWorker').PlantWorkerPool;
  export const addPlantCatalogue: Sdk['addPlantCatalogue'];
  export type PlantCatalogue = import('../src/viewport/plantCatalogues').PlantCatalogue;
  export type CatalogueSpecies = import('../src/viewport/plantCatalogues').CatalogueSpecies;
  export type CatalogueQuery = import('../src/viewport/plantCatalogues').CatalogueQuery;
  // 1.6 (navigation hooks)
  export const addNavigationProvider: Sdk['addNavigationProvider'];
  export const claimNavigation: Sdk['claimNavigation'];
  export const navigationActions: Sdk['navigationActions'];
  export const runNavigationAction: Sdk['runNavigationAction'];
  export type NavigationProvider = import('../src/viewport/navProviders').NavigationProvider;
  export type ViewNavigator = import('../src/viewport/navProviders').ViewNavigator;
  export type NavView = import('../src/viewport/navProviders').NavView;
  export type NavViewChange = import('../src/viewport/navProviders').NavViewChange;
  export type FlatNavigator = import('../src/viewport/navProviders').FlatNavigator;
  export type FlatView = import('../src/viewport/navProviders').FlatView;
  export type AnyNavigator = import('../src/viewport/navProviders').AnyNavigator;
  export type NavigationAction = import('../src/viewport/navProviders').NavigationAction;
  export type Vec3 = import('../src/viewport/navProviders').Vec3;
  export type Box6 = import('../src/viewport/navProviders').Box6;
  // 1.6 (sculptural parts AI hooks)
  export const addDepthProvider: Sdk['addDepthProvider'];
  export const depthProviders: Sdk['depthProviders'];
  export const addImageTo3DProvider: Sdk['addImageTo3DProvider'];
  export const imageTo3DProviders: Sdk['imageTo3DProviders'];
  export type DepthProvider = import('../src/platform/sculpturalProviders').DepthProvider;
  export type DepthEstimateResult = import('../src/platform/sculpturalProviders').DepthEstimateResult;
  export type ImageTo3DProvider = import('../src/platform/sculpturalProviders').ImageTo3DProvider;
  const sdk: Sdk;
  export default sdk;
}
