/**
 * The DXF export profile a publish set or a CDE issue writes its DXFs with (forum topic 361, decision 1520): Lapin's and the
 * project's, as the engine lists them; `classic` (the first) writes the DXF Lapin always wrote.
 */

import { useEffect, useState } from 'react';
import { CLASSIC, dxfProfiles, type DxfProfileDto } from './dxfProfiles';

export function DxfProfileSelect({ value, onChange, field }: { value: string | undefined; onChange: (id: string) => void; field: string }) {
  const [profiles, setProfiles] = useState<DxfProfileDto[]>([]);
  useEffect(() => { let live = true; void dxfProfiles().then((p) => { if (live) setProfiles(p); }); return () => { live = false; }; }, []);
  if (profiles.length === 0) return null;
  return (
    <label className="row small indent"><span>DXF profile</span>
      <select className="cell" value={value || CLASSIC} data-field={field} onChange={(e) => onChange(e.target.value)}>
        {profiles.map((p) => <option key={p.id} value={p.id} data-no-i18n={p.builtIn ? undefined : ''}>{p.name}</option>)}
      </select>
    </label>
  );
}
