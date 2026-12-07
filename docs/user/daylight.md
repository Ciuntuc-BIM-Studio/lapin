---
title: Daylight studies
order: 58.5
summary: Sun hours, the daylight factor and the illuminance on your rooms and on faces you pick, worked out by Lapin's engine, drawn on plans and sheets, shown in 3D, listed per room and exported as CSV. Indicative design figures.
---

**View → Daylight studies** works out how much sun and daylight your rooms get. A study lays a grid of cells over each room's working plane (0.70 m over the floor by default) and over the faces of elements you pick (a terrain, a façade, a roof), then casts rays from every cell against the model: walls, floors, roofs, the window frames, your neighbours' buildings, the terrain. Glass lets light through at its visible transmittance.

The figures are **indicative design figures**, good for comparing options early: a geometric sky and sun, one bounce outside and an average reflection inside each room. They are not a compliance simulation (Radiance and similar tools model the light in detail).

![A daylight factor study and its rooms](shots/daylight-dialog.webp)

## Making a study

Pick a preset under **New study…**; each fills in what it computes, the day and a target, all of which you can change:

- **Order MS 119/2014, art. 3**: at least 1½ hours of sun in the habitable rooms on the winter solstice;
- **SR EN 17037, sunlight exposure (minimum)**: 1.5 hours on a day between 1 February and 21 March;
- **Daylight factor of 2 %** over half of each room;
- **SR EN 17037, illuminance (minimum)**: 300 lx over half the room for half the daylight hours, on a clear day.

These values are the presets' starting points, marked indicative: the rules that apply to your project, and their exact method of measurement, are yours to check and set.

Then choose:

- **Computes**: **Sun hours** (hours of direct sun), **Daylight factor** (% of the outdoor light under an overcast sky) or **Illuminance** (lux under a clear sky, with the sun).
- **Rooms**: every room of the project, every room of a storey, or the rooms selected. **Faces of → Use the selection** adds the faces of the selected elements (turned up or sideways; faces turned down are left out).
- **Day** and **Hours** (sun hours and illuminance), with a step of 5, 10 or 15 minutes; each sample sits in the middle of its step. Sun hours can also take a range of days (**to**, **every** n days): each cell then shows the mean hours a day.
- **Grid**: 100, 250, 500 or 1000 mm. A grid starts at the project's origin, so the grids of neighbouring rooms line up. A study takes at most 80,000 cells.
- **Glass blocks the sun** (sun hours): off by default, so the sun reaches a room through its windows.
- **Rays** per cell (128, 256 or 512) and the room's **Reflectances** (ceiling 0.7, walls 0.5, floor 0.2 by default) for the daylight factor and the illuminance.
- **Target**: a cell passes when it reaches the value (an illuminance cell, for the share of the daylight hours you set); a room passes when the share of its area you set passes (0: anywhere in the room).

The sun is the project's: Manage → **Location** sets the place, and its time zone and summer time follow it (without a place, Bucharest).

## Running it

**Run** computes the study. A large study takes a while: the progress shows, and **Cancel** stops it without changing anything. The results stay in the project; nothing runs again by itself. When the model or the study changes, the dialog says the results are **out of date**: run it again.

For each room the table gives the **mean**, **minimum** and **maximum**, the **uniformity** (minimum ÷ mean), the share of its area that reaches the target and whether it passes. Under a daylight factor or illuminance study each room also shows its glazing (W), the glass's transmittance (τ), its mean reflectance (R) and its internally reflected component (IRC).

**Show in 3D** colours the cells in the 3D view, with the legend in its corner: Ladybug's ten colours from blue to red (sun hours 0–7 h, daylight factor 0–5 %, illuminance 0–2000 lx), or green and red when the study has a target.

![The daylight factor in 3D, the roof hidden](shots/daylight-3d.webp)

## On plans, sheets and schedules

A study is drawn on the plans of its rooms' storey, on each room's floor, with its legend and each room's mean beside it; since the engine draws it, a plan placed on a sheet prints it too, in the PDF as well. Untick **The map on its rooms' plans** to leave a study off the plans; the plans show the study run last.

![Sun hours on the winter solstice, on the plan](shots/daylight-plan.webp)

The **Daylight by room** schedule lists each room of the study run last (or of the study named in the schedule): the same figures as the dialog. **CSV** writes every cell: its number, room or element, coordinates, normal, value and, with a target, whether it passes.

## How it is worked out

- **Sun hours**: for each time sample, one ray from the cell towards the sun (up to 1500 m), counted when the sun is above the horizon, not grazing the cell's face and not blocked.
- **Daylight factor**: the cell's rays spread over its half of the sky (cosine-weighted) under the CIE standard overcast sky, whose brightness grows from the horizon to the zenith as (1 + 2 sin α) / 3. A ray that reaches the sky adds its patch's brightness; one that reaches the ground below the horizon adds the ground's light (reflectance 0.2); one that meets an outside surface adds its light (reflectance 0.2). Glass on the way multiplies by its visible transmittance. Rays that end inside the cell's own room are left to the **internally reflected component** worked out for the whole room by the BRE split-flux formula: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), with W the glazed area, A all the room's surfaces, R their mean reflectance, Rfw that of the floor and the walls' lower half, Rcw that of the ceiling and the walls' upper half, and τ the glazing's transmittance.
- **Illuminance**: the same rays under the CIE clear sky of each time sample, scaled to the clear-sky diffuse light, plus the direct sun through glass and the sun reflected off the room's floor (by the same split-flux rule). A cell's value is its mean over the daylight hours.

A material's **visible light transmittance** is its glass's own figure: in **Materials**, set **Light transmittance (VLT)** from the maker's data. Without one, Lapin takes it from the material's look (clear glass: 0.70).
