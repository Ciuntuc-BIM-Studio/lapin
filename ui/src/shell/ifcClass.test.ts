import { describe, expect, it } from 'vitest';
import { classChange, classIsOwn, isChosen, predefinedOptions, type IfcClassInfo } from './ifcClass';

const box: IfcClassInfo = {
  native: 'IfcJunctionBox', isType: false, own: null,
  classes: [
    { class: 'IfcJunctionBox', hasPredefined: true, predefined: ['DATA', 'POWER'] },
    { class: 'IfcOutlet', hasPredefined: true, predefined: ['DATAOUTLET', 'POWEROUTLET'] },
    { class: 'IfcBurner', hasPredefined: true, predefined: [] },
  ],
  effective: { class: 'IfcJunctionBox', predefinedType: 'POWER' },
};

describe('the IFC class of an MEP element', () => {
  it('offers its class\'s predefined types, then USERDEFINED and NOTDEFINED', () => {
    expect(predefinedOptions(box, 'IfcOutlet')).toEqual(['DATAOUTLET', 'POWEROUTLET', 'USERDEFINED', 'NOTDEFINED']);
    expect(predefinedOptions(box, 'IfcBurner')).toEqual(['USERDEFINED', 'NOTDEFINED']);
    expect(predefinedOptions({ ...box, classes: [{ class: 'IfcX', hasPredefined: false, predefined: [] }] }, 'IfcX')).toEqual([]);
  });

  it('keeps a predefined type the new class has, else NOTDEFINED; back to its own class both go', () => {
    expect(classChange(box, 'IfcOutlet')).toEqual({ class: 'IfcOutlet', predefinedType: 'NOTDEFINED' });
    const data = { ...box, effective: { class: 'IfcOutlet', predefinedType: 'DATAOUTLET' } };
    expect(classChange({ ...data, classes: [...box.classes, { class: 'IfcCommunicationsAppliance', hasPredefined: true, predefined: ['DATAOUTLET'] }] }, 'IfcCommunicationsAppliance'))
      .toEqual({ class: 'IfcCommunicationsAppliance', predefinedType: 'DATAOUTLET' });
    expect(classChange(data, 'IfcJunctionBox')).toEqual({ class: '', predefinedType: '' });
  });

  it('leaves a typed element\'s class to its type and tells a choice from its own', () => {
    expect(classIsOwn(box)).toBe(true);
    expect(classIsOwn({ ...box, type: { id: 't', name: 'Flush box', class: 'IfcOutlet' } })).toBe(false);
    expect(classIsOwn({ ...box, isType: true })).toBe(true);
    expect(isChosen(box)).toBe(false);
    expect(isChosen({ ...box, own: { predefinedType: 'DATA' } })).toBe(true);
  });
});
