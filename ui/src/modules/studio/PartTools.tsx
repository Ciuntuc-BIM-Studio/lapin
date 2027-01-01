/**
 * The Parts editor's tools, in the order Inventor has them (docs/plan-parts-editor.md §4): Sketch; Extrude, Revolve, Sweep, Loft
 * (each a small form), Free form (a body shaped by its cage), Sphere and Torus (round bodies without a sketch); Fillet, Chamfer, Push/pull, Shell, Mirror, Array (the 3D tools Studio has, which make steps of the part while
 * it is edited); Parameters. A strip of buttons at the top of the browser, the form of the tool picked under it.
 */

import { useState } from 'react';
import { ArrowUpDown, Box, CircleDot, Cpu, FlipHorizontal2, Grid3x3, Image, Layers2, Mountain, Octagon, PackageOpen, PenTool, RefreshCcw, ScanLine, Scissors, Spline, SquareRoundCorner, Torus, Waves, Waypoints, Wind } from 'lucide-react';
import type { LucideIcon } from 'lucide-react';
import { notify } from '../../app/store';
import { activate, findTool } from '../../platform/modules';
import { useUi } from '../../app/store';
import { AddBodyForm } from './PartBodyForm';
import { AddFreeForm } from './PartFreeForm';
import { AddRoundForm } from './PartRoundForm';
import type { RoundShape } from './roundBodyModel';
import { AddSketch } from './PartSketchTree';
import { SculpturalForm, type SculpturalPick } from './PartSculpturalForms';
import type { SolidOp } from './partsEditorModel';
import type { PartTree } from './partTreeModel';
import { panelTools } from './panelTools';

type Pick = 'sketch' | 'free' | 'sphere' | 'torus' | SolidOp | SculpturalPick;

interface ToolButton { id: string; label: string; icon: LucideIcon; kind: 'sketch' | 'solid' | 'free' | 'round' | 'sculpt' | 'tool'; op?: SolidOp; round?: RoundShape; sculpt?: SculpturalPick; tool?: string }

/** The tools of the strip in Inventor's order, separated into the groups the bar draws apart. */
export const PART_TOOLS: ToolButton[][] = [
  [{ id: 'sketch', label: 'Sketch', icon: PenTool, kind: 'sketch' }],
  [
    { id: 'extrude', label: 'Extrude', icon: Box, kind: 'solid', op: 'extrude' }, { id: 'revolve', label: 'Revolve', icon: RefreshCcw, kind: 'solid', op: 'revolve' },
    { id: 'sweep', label: 'Sweep', icon: Waypoints, kind: 'solid', op: 'sweep' }, { id: 'loft', label: 'Loft', icon: Layers2, kind: 'solid', op: 'loft' },
    { id: 'free', label: 'Free form', icon: Spline, kind: 'free' },
    // Round bodies without a sketch (the Christmas model's gap 3): a bulb, a bauble, a wreath.
    { id: 'sphere', label: 'Sphere', icon: CircleDot, kind: 'round', round: 'sphere' }, { id: 'torus', label: 'Torus', icon: Torus, kind: 'round', round: 'torus' },
  ],
  [
    { id: 'fillet', label: 'Fillet', icon: SquareRoundCorner, kind: 'tool', tool: 'studio.fillet' }, { id: 'chamfer', label: 'Chamfer', icon: Octagon, kind: 'tool', tool: 'studio.chamfer' },
    { id: 'pushPull', label: 'Push/Pull', icon: ArrowUpDown, kind: 'tool', tool: 'studio.pushPull' }, { id: 'shell', label: 'Shell', icon: PackageOpen, kind: 'tool', tool: 'studio.shell' },
    { id: 'mirror', label: 'Mirror', icon: FlipHorizontal2, kind: 'tool', tool: 'studio.mirror3d' }, { id: 'array', label: 'Array', icon: Grid3x3, kind: 'tool', tool: 'studio.array' },
  ],
  // Panels from the driving body (decisions 3182, 3183).
  panelTools.map((t) => ({ id: t.id.replace('studio.', ''), label: t.label, icon: t.icon as LucideIcon, kind: 'tool' as const, tool: t.id })),
  // Sculptural & CNC tools (docs/plan-parts-sculptural.md S1–S8).
  [
    { id: 'braid', label: 'Braid', icon: Waves, kind: 'sculpt', sculpt: 'braid' },
    { id: 'carve', label: 'Carve', icon: Scissors, kind: 'sculpt', sculpt: 'carve' },
    { id: 'relief', label: 'Relief', icon: Mountain, kind: 'sculpt', sculpt: 'relief' },
    { id: 'deform', label: 'Deform', icon: Wind, kind: 'sculpt', sculpt: 'deform' },
    { id: 'flow', label: 'Flow', icon: ScanLine, kind: 'sculpt', sculpt: 'flow' },
    { id: 'trace', label: 'Trace', icon: Image, kind: 'sculpt', sculpt: 'trace' },
    { id: 'cnc', label: 'CNC', icon: Cpu, kind: 'sculpt', sculpt: 'cnc' },
  ],
];

export function PartTools({ tree }: { tree: PartTree }) {
  const [open, setOpen] = useState<Pick | null>(null);
  const toolOn = useUi((s) => s.tool);
  const press = (b: ToolButton) => {
    if (b.kind === 'sketch') setOpen((o) => (o === 'sketch' ? null : 'sketch'));
    else if (b.kind === 'free') setOpen((o) => (o === 'free' ? null : 'free'));
    else if (b.kind === 'round') setOpen((o) => (o === b.round ? null : b.round!));
    else if (b.kind === 'sculpt') setOpen((o) => (o === b.sculpt ? null : b.sculpt!));
    else if (b.kind === 'solid') setOpen((o) => (o === b.op ? null : b.op!));
    else {
      const tool = findTool(b.tool!);
      if (!tool) { notify('That tool is not in this edition.'); return; }
      setOpen(null);
      activate(tool);
    }
  };
  return (
    <div className="part-tools" data-testid="part-tools">
      <div className="part-tool-strip" role="toolbar" aria-label="Parts editor tools">
        {PART_TOOLS.map((group, i) => (
          <span className="part-tool-group" key={i}>
            {group.map((b) => {
              const on = b.kind === 'sketch' ? open === 'sketch' : b.kind === 'free' ? open === 'free' : b.kind === 'round' ? open === b.round : b.kind === 'sculpt' ? open === b.sculpt : b.kind === 'solid' ? open === b.op : toolOn === b.tool;
              return (
                <button type="button" key={b.id} className={`icon part-tool${on ? ' on' : ''}`} data-part-tool={b.id} aria-pressed={on} aria-label={b.label} title={b.label} onClick={() => press(b)}><b.icon size={17} /><span>{b.label}</span></button>
              );
            })}
          </span>
        ))}
      </div>
      {open && (
        <div className="part-tool-form">
          {open === 'sketch' ? <AddSketch partId={tree.id} planes={tree.partPlanes} onDone={() => setOpen(null)} /> : open === 'free' ? <AddFreeForm tree={tree} onDone={() => setOpen(null)} /> : (open === 'sphere' || open === 'torus') ? <AddRoundForm key={open} tree={tree} shape={open} onDone={() => setOpen(null)} /> : (open === 'braid' || open === 'carve' || open === 'relief' || open === 'deform' || open === 'flow' || open === 'trace' || open === 'cnc') ? <SculpturalForm key={open} tree={tree} kind={open} onDone={() => setOpen(null)} /> : <AddBodyForm key={open} tree={tree} op={open} onDone={() => setOpen(null)} />}
        </div>
      )}
    </div>
  );
}
