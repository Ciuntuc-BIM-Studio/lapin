/** The planting More species… adds to (PlantCatalogueDialog.tsx, loaded when first opened), and opening it. */

import { create } from 'zustand';
import { useUi } from '../../app/store';

export const PLANT_CATALOGUE_DIALOG = 'plantCatalogue';

export const usePlantPicker = create<{ planting: string | null }>(() => ({ planting: null }));

export function openPlantCatalogue(planting: string): void {
  usePlantPicker.setState({ planting });
  useUi.setState({ dialog: PLANT_CATALOGUE_DIALOG });
}
