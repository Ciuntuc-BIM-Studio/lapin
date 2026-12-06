/** A crop chosen from the project's library, grouped (Vegetables, Herbs, Flowers, Field crops, Fruit), named in the interface's language. */

import { t, useLang } from '../../i18n';
import { cropName, GROUP_LABELS, groupCrops, type Crop } from './garden';

export function CropPicker({ crops, value, onChange, testId }: { crops: Crop[]; value: string; onChange: (key: string) => void; testId?: string }) {
  const lang = useLang((s) => s.lang);
  const known = crops.some((c) => c.key === value);
  return (
    <select className="garden-crop" value={value} data-testid={testId} onChange={(e) => onChange(e.target.value)}>
      {!known && <option value={value} data-no-i18n>{value}</option>}
      {groupCrops(crops, lang).map(([group, list]) => (
        <optgroup key={group} label={t(GROUP_LABELS[group])}>
          {list.map((c) => <option key={c.key} value={c.key} data-no-i18n>{cropName(c, lang)}{c.source === 'project' ? ' *' : ''}</option>)}
        </optgroup>
      ))}
    </select>
  );
}
