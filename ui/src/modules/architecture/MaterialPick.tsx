/** The Pick button of a material row in the dialog frame: the project's materials in the floating picker, "New material…" at its foot (the same creation as MaterialPicker's). */

import { promptText } from '../../shell/prompts';
import { PickButton } from '../../shell/FramePicker';
import { execute, useSession } from '../../engine/session';
import { ofClass } from '../../engine/model';

export function MaterialPick({ value, onChange }: { value: string; onChange: (name: string) => void }) {
  const model = useSession();
  const materials = ofClass(model, 'IfcMaterial').sort((a, b) => a.name.localeCompare(b.name));
  const make = async () => {
    const name = (await promptText('The new material\'s name'))?.trim();
    if (!name) return;
    if (!materials.some((m) => m.name === name)) await execute('material.create', { name });
    onChange(name);
  };
  return <PickButton label="Materials" title="Pick a material…" current={value} items={materials.map((m) => ({ id: m.name, label: m.name }))} onPick={onChange} onNew={() => void make()} newLabel="New material…" />;
}
