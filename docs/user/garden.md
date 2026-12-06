---
title: Garden and small farm (experimental)
order: 52.2
summary: Experimental. Garden beds, crop rows and field plots sown with crops common in Romania, polytunnels and simple greenhouses over them, counted and drawn in plan and in 3D. Indicative values, free and non-commercial.
---

> **Experimental.** A first stage of a larger plan (calendar, sun and soil, neighbours, water, yield): its values and behaviour will change. Every crop and greenhouse value is **indicative**: check it for your place, variety and supplier, and change it. A greenhouse here is **not a structural design**: check its frame, anchoring and covering for your site's wind and snow. Offered free and without commercial purpose.

The **Garden** group of the **Site** tab draws a garden or a small farm on the site: beds, rows and fields sown with crops, and polytunnels and greenhouses over them. Lapin counts the plants, the areas and the first harvest, and the greenhouses' hoops, film, panels and stakes, on every ask, from what is drawn.

![A garden: beds in zones, a row of tomatoes, a field of maize and a polytunnel filled with beds](shots/garden-plan.webp)

## Beds, rows and fields

- **Garden bed** (GD): its outline, sown in rows across it with the crop chosen.
- **Crop row** (GW): a path, one crop along it, one or more rows side by side.
- **Field plot** (GF): an outline sown with a field crop (maize, potatoes, wheat).

While a tool is on, Properties shows the crop it sows. A bed is sown in rows along its longest edge, or in the direction you give (**Rows' direction**), half a spacing in from its edges, with as many plants as fit at the crop's spacing in the row and between rows.

A bed may be split into **zones** side by side: each zone a crop, its share of the bed's width, and its own spacing or its crop's. **Raised by** lifts a raised bed, its soil drawn under the plants. **Planting date** gives the first harvest (the date plus the crop's days). **Seed** is the bed's placement variant: the same seed always grows the bed the same way, another one moves the plants a little, never their count.

![A bed's zones, its plants and its first harvest](shots/garden-bed-properties.webp)

The plants stand on the terrain (see [The site and its data](site.md)), else on the storey. Drag the grips on a bed's outline to change it; each change is one undo step.

## What is counted

Nothing is stored: the plants and area of each crop, the rows and their length, and the first harvest are worked out whenever they are asked for. They show in Properties, in the quantities (`Lapin_GardenQuantities`), and in the **Garden schedule** (Construction → Schedules…): a row per bed and crop, with the totals.

## The crop library

**Crop library** lists about seventy-four crops common in Romania: vegetables (maize, potatoes, tomatoes, peppers, cucumbers, beans, onions, garlic, cabbages, carrots, parsley, dill, lettuce, courgettes, pumpkins, sunflowers…), field crops, herbs, flowers (marigolds, pot marigolds, zinnias, petunias, roses, tulips, lavender…) and strawberries, each with its English, Romanian and Latin names, its family, height, spread, spacing, days to harvest, sun, frost and soil pH.

![The crop library](shots/garden-crop-library.webp)

The values are Lapin's own indicative table, rounded from general horticultural practice. Change a crop and **Save to this project**: the project keeps its own copy, which its beds then use; **Back to Lapin's values** brings Lapin's back. Add crops of your own, and **Export…** or **Import…** the project's crops as a file to take them to another project.

## Polytunnels and greenhouses

**Greenhouse** (GH) draws a polytunnel or a greenhouse of the type chosen: two points along one long side, then a third on the side it stands (its width). A lean-to's back is the side drawn. While the tool is on, Properties shows the type it draws and the engine's preview of it.

Four kinds: a polytunnel with a round arch (a semicircle, or a semi-ellipse when its rise is not half its width), a polytunnel with a gothic (pointed) arch, a gable greenhouse and a lean-to. **Greenhouse types** opens the configurator: Lapin's six types (a 6 × 20 m tunnel at 1.5 m, a 4 × 10 m elliptical one, an 8 × 30 m gothic one, a 3 × 4 m polycarbonate greenhouse, a 3.2 × 6 m glass and timber one, a 2 × 4 m lean-to) and the project's own, with the engine's preview in plan, section and 3D.

![The greenhouse configurator](shots/garden-greenhouse-types.webp)

A type gives the width, length and height, the legs or side walls, the hoop or frame spacing, the profiles (round or rectangular tube, timber), purlins and braced bays, the covering (polyethylene film in one or two layers, polycarbonate sheets or glass panes), the doors in each end, roll-up sides and vents, and the anchoring (ground stakes, a base rail on stakes, a concrete strip footing). The greenhouse drawn keeps its own length and width; its grips move its ends and sides, and **Rotate** or its **Rotation** turn it.

A bed whose middle is under a greenhouse is **protected**. **Fill with beds** lays beds along the greenhouse with paths between, in one step.

![A polytunnel's quantities](shots/garden-greenhouse-properties.webp)

What a greenhouse measures, indicative: its hoops or frames, the members by role and profile with their length and weight, the film (its width over the arch with the burial, the roll to order, its area with the overlaps and ends) or the panels each face is cut into and the sheets they come from, the doors, vents and stakes, the covered area, the air volume and the beds under it. In Properties, in `Lapin_GreenhouseQuantities`, and in the **Greenhouse schedule** and **Greenhouse members**.

## In 3D

The plants are drawn one by one, else as row strips, else as a block per zone for a large field. In the realistic view, vegetable rows, maize and flowers grow as detailed plants. A greenhouse shows its frames, its doors and vents, and its covering seen through.

![The garden in 3D](shots/garden-3d.webp)

## In IFC

A bed is an `IfcGeographicElement` (VEGETATION), as plantings are. A greenhouse is an `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) of its members, coverings or plates, doors, windows (vents), ground anchors and footing; each part keeps its GlobalId when the greenhouse's values change.

## The Garden extension

The garden was first offered as the extension *Garden and small farm (experimental)*. Lapin now has it built in: projects made with the extension open unchanged, and the extension, if installed, is left off at start (**Extensions** says why). Uninstall it there.
