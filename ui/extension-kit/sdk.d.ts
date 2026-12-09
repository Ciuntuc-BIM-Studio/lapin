/** The types of `@lapin/sdk` v1 (1.4) for a plug-in's TypeScript (the object is ui/src/platform/sdk.ts's `sdk`). */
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
  const sdk: Sdk;
  export default sdk;
}
