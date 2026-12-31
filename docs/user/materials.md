---
title: Materials, textures and hatches
order: 90
summary: Set each material's colour, hatches and joints, put your own image on it, and bring your own .pat hatch patterns.
---

**Manage → Materials** lists the project's materials. Pick one to change it. Drag the dialog's bottom right corner to make it larger: the list of materials grows with it and the fields on the right reflow. **Material standards…** at its top opens the standards; their **Back to Materials** brings you back on the same material.

![The Materials dialog](shots/materials-dialog.webp)

To tune a material while watching the plan, press **Pin as panel** beside the dialog's cross: Materials becomes a tab of the Properties dock, with every change applied as you make it (**Open as a dialog** takes it back).

## 3D appearance: how a material renders

The **3D appearance** tab sets how the material looks in 3D and in the renderers you export to. The **2D graphics** tab sets its hatches, fills, lines and pens; see [Material graphics](material-graphics.md).

![A material's appearance, with its live preview](shots/material-appearance.webp)

- **Colour** and **Texture**: a drawn texture (brick, wood planks, tiles…) or your own image. The arrow beside the colour opens the swatches: recent colours, the project's palette and your own, with **Add the colours of the materials in use** (see [Colour swatches](interface.md#colour-swatches)). **W** and **H** set how large one tile lies on the model, in metres; **Rotation** turns it; **Texture projection** sets how it is laid on (see [Texture projection and alignment](#texture-projection-and-alignment)).
- **Roughness**: 0 is a mirror, 1 is chalk. **Metalness**: 1 for bare metal (anodised aluminium, steel, chrome), 0 for anything painted or powder-coated, wood and stone.
- **Transparency**: how much shows through. At 100 % the faces are not seen in the 3D, nor their edges (an air gap between two leaves of brick). **Glass (transmission)** and **IOR** (1.52 for glass) make glass refract in a renderer.
- **Glows** gives off light, like a lamp's diffuser.

The sphere shows the result at once. What you do not set comes from the name: a material called *glass* is clear, *steel* is metallic, *parquet* and *laminate* are wood planks. **Appearance from the name** takes your values off again.

## Texture projection and alignment

A texture is laid on the faces by a **projection**, the same in the 3D view and in every 3D export (GLB, glTF, USDZ, DAE, FBX, OBJ), so a render shows what the 3D view shows.

- **Box mapping** (what every material had, and still the default): each face takes the texture from its nearest side: a floor from above, a wall from the front or the side.
- **Planar**: one plane for the whole element. On a wall it runs along the wall's axis and up, whatever the wall's direction, so a wall at 45° shows its boards straight; its ends and top stretch.
- **Cylindrical**: round a vertical axis, for round columns and curved walls (round the wall's own centre). The texture keeps its size in metres on both faces of a curved wall; the top and bottom are laid flat.
- **Spherical**: round the element's middle, for domes and balls.

Set a material's projection in Manage → **Materials** → **3D appearance** → **Texture projection**. A wall can lay each of its layers its own way: select the wall, and in its **Layers** click the brush beside a layer. There you set the layer's **Texture projection** (empty: the material's), its **Texture origin**, **along (u)** the wall from its start and **up (v)** from the layer's base, as the hatch origin is set in the 2D graphics, and its **Texture rotation**, added to the material's. The tiles or the cladding then start whole at that point, on every selected wall at once (one step to undo). The arrow beside the rotation brings back the material's.

![A wall layer's texture: its projection, origin and rotation](shots/layer-texture.webp)

## From the library

**From the library…** offers ready-made materials: metals (aluminium RAL 7016 anthracite, anodised, steel, copper…), glass (clear, blue, green, grey, frosted, reflective), woods as planks, concrete, brick, plaster and paint, tiles and stone, plastic and fabric. A click adds one to the project; change it as any other.

![The material library](shots/material-library.webp)

## Data: description, parameters, how it is measured

The **Data** tab holds what the material says of itself. You write it once; every type the material is in reads it: the build-up tag, the takeoff, the estimate, the IFC export.

![A material's data: its description, its parameters, how it is measured and its catalogue thicknesses](shots/material-data.webp)

- **Description**: the specification text, on several lines (*Mineral wool boards, λ = 0.035 W/mK, fixed with dowels*). A build-up tag writes it in place of the name.
- **Parameters**: a name, a kind and a value, as on elements. **Add a usual one…** offers **Thermal conductivity λ**, **Vapour resistance μ**, **Density** and **Specific heat capacity c**, which go to IFC under their standard names (*Pset_MaterialThermal.ThermalConductivity*, *Pset_MaterialHygroscopic.UpperVaporResistanceFactor*, *Pset_MaterialCommon.MassDensity*, *Pset_MaterialThermal.SpecificHeatCapacity*, in SI units), and **Reaction to fire** and **Compressive strength**, which stay your own. Your own parameters go to IFC as *Lapin_Material*.
- **Measured by** says how **Construction → Quantity takeoff** (by material) and the estimate count it: **area** (m², a row per thickness: boards, insulation, membranes), **volume** (m³: concrete, ballast, screed), **mass** (kg, from its density) or **count** (pieces of a board of the size you give). Left empty, it is measured as its elements are.
- **Catalogue thicknesses (mm)**: the thicknesses its maker makes it in, for example *50, 80, 100, 150, 200, 240*. The layer tables of **Wall types** and **Floor types** offer them beside the thickness (you can still type another), and a layer of another thickness is marked with a warning sign.

**Thermal conductivity λ** is what Lapin uses for the thermal resistance and U-value of walls, floors and roofs; a material without it is taken by its name, marked indicative, or leaves the U-value incomplete (see [Thermal resistance and U-value](walls.md#thermal-resistance-and-u-value)).

The IFC export writes the description as the material's Description and the parameters as its property sets; an import reads them back, also from another program's file.

## Data of many materials at once: Import data… and Export data…

When the data is in a supplier's sheet or your office's spreadsheet, you do not have to type it material by material. **Export data…**, in the column under the list of materials, saves every material as one row of an Excel workbook (**CSV** beside it saves the same table as CSV): **Material**, **Category**, **Description**, a column for each parameter the materials have, and **Id** last. Fill it in, add columns, then **Import data…** reads it back.

![Material data from a spreadsheet: the rows matched, the columns' targets, the preview row by row](shots/material-import-data.webp)

- **Rows** find their material by **Id** when the file has one, else by **name**, case and spaces aside (*eps 100  f* is *EPS 100 F*). A file with an Id column and a changed name renames the material.
- **Rows with no such material** are skipped by default; choose **Create** to make them as new materials.
- **Columns** are parameters, by their headings. *Pset_MaterialThermal.ThermalConductivity* goes into that standard property set (its own property names only, in SI units); any other *Set.Name* into a set of your own; a bare heading is a parameter of the material's own. The usual ones are found by their names and symbols, as **Add a usual one…** puts them: *λ*, *Thermal conductivity*, *Density*, *ρ*, *μ*, *E*, *Young's modulus*, *fck*, *fy*, *Reaction to fire*.
- **Units** in brackets after a heading are converted to the unit the value is held in: *E (GPa)* goes into **Young's modulus** in MPa, *λ (mW/(m·K))* into W/(m·K), *Density (t/m³)* into kg/m³, *Pset_MaterialMechanical.YoungModulus (MPa)* into pascals. A unit written in the cell (*31 GPa*) counts over the heading's.
- An **empty cell** leaves the value as it was; the material's other parameters stay.

The preview counts the rows **matched**, **new** and **skipped**, says **where each column goes**, and lists any value that is not a number or any heading that is not a standard set's property, with its row. **Import** changes everything in one step to undo. The same table is **Manage → Documents → Import material data…** ([Import tables](tables.md)).

## One material for all frames and all glass

New doors and windows are made of shared materials, part by part: **Window frame**, **Door frame**, **Glass**, **Door leaf**, **Window board** and **Hardware**. Change **Window frame** once and every window frame changes.

To use other materials, open **Architecture → Doors & windows**, choose the **Frame material**, **Glass material** and the others for a type, and click **Use for all windows** (or **Use for all doors**). Every type of that kind takes them, in one undo step. Curtain walls have a frame and a glass material too.

![The parts' materials in the door and window configurator](shots/joinery-materials.webp)

## Duplicate, replace, select

- **Duplicate** copies a material under a new name.
- **Replace with** a material, then **Replace**: every layer, type, door, window and element that used the first now uses the second, in one undo step. **Replace and delete** also removes the first. A material in use cannot be deleted otherwise.
- **Select elements** selects every element with a part in the material.
- **Search materials** and the category list filter the list.

## Materials for rendering

Twinmotion, Lumion, Enscape, Blender and other renderers swap materials by name. Lapin writes each material **once, under its own name**, with its colour, texture, roughness, metalness and glass, and splits every element's mesh by material.

1. Name your materials as you want them in the renderer, for example *Aluminium RAL 7016 anthracite* for all frames and *Glass blue tinted* for all glass.
2. **File → Export → Export 3D (glTF, USD, DAE)…** and choose **GLB** (recommended: one file with the textures, the exact names and the glass), **USDZ**, or **OBJ + MTL** (a .zip with the textures; spaces in names become underscores).
3. Import the file into the renderer. Every frame shares one material there; replace it once with the renderer's own metal, and all frames change.

![A house with dark grey frames and blue glass](shots/materials-render-3d.webp)

The IFC export names each material's surface style after it too, with its transparency and how it reflects. Doors and windows also carry their material per part: a material constituent set named **Frame**, **Sash**, **Glazing**, **Panel**, **Board** and **Hardware**, on each door and window and on its type, so a viewer or renderer reading the IFC finds the frame's metal and the glass by part. Importing such a file (from Lapin, or from another program that writes IFC4's **Lining**, **Framing** and **Glazing**) gives the door and window types those materials again.

An IFC file from another program brings its glass see-through: the transparency of a material's surface style, or of the style on a body itself, becomes the material's **Transparency** (a body's style gives its part a material named after the style). The imported file itself is never changed.

## What a material sets

Hatch colour, weight, line type, opacity and halftone, the background and second pattern, the cut outline, real-size patterns, steps by scale and the material standards are in [Material graphics](material-graphics.md). A wall type's layer can draw with lines of its own over its material's, by scale: **Pens by scale** in [Wall types](walls.md#wall-types). The list below is what a material sets in short.

- **Colour (3D)** and the faces drawn on it in 3D. Lapin guesses them from the name, for example a brick's courses or a tile's grid. **Ends** and **Top and bottom** can look different from the faces.
- **Hatch** for each place it is drawn: cut in a section, cut in a plan, and seen in an elevation. Each has its scale, angle, alignment, fill and pen. A **SOLID** hatch fills in its fill colour (**Fill → colour…**, for example yellow for insulation), in plans, sections, sheets and the 3D's cut; without a fill it is black. Until you give it one, a cut takes the pattern its name suggests, as Revit's default materials do: brick, masonry and stone 45° lines (MASONRY), concrete blocks and aerated concrete a diagonal crosshatch (BLOCK), concrete, cast in place or reinforced, speckled (CONCRETE), rigid insulation (EPS, XPS, PIR) a fine square grid (RIGID), mineral wool BATT, gypsum and plaster a stipple (GYPSUM), sand a dense one (SAND), timber WOOD, plywood, OSB and CLT WOODCROSS, steel STEEL, earth EARTH, gravel GRAVEL, tiles TILES; glass, air, paint, membranes and any other name none. Brick's courses are an elevation's. A project made before keeps the hatches it had. An elevation or a section hatches the faces it sees with the elevation hatch, where nothing nearer hides them (Views, Surface hatches); until you give it one, its name suggests one (brick BRICK, stone STONE, timber BOARDS, metal cladding VERTICAL), never insulation's BATT.
- **Category**, for example finish, insulation or structure. The view styles use it to leave the finishes out of a structural view.
- **Draws as**: what the project's material standard draws it as, whatever language its name is in. By default (*by its name*) the standard reads the name, in English or Romanian, and since version 1.2 of Lapin's standard in Italian too. A name it does not know, or one it misreads (an Italian *Conglomerato bituminoso* is asphalt, not the membrane its *bituminoso* would suggest), draws as the kind you choose: concrete, reinforced concrete, masonry, blocks, stone, steel, timber, insulation, membrane, glass, plaster, tiles, sand, gravel, earth, asphalt, elastomer, or nothing. The material's own graphics still come first.
- **Membrane** draws a thin layer as a dashed line instead of a band.
- **Draw joints.** By default, a material runs on from one element into the next without a line, like two walls in line, render over two storeys, or a curved wall going on smoothly into a straight one (where two faces meet tangentially; a corner, even a slight one between two straight walls, keeps its line). Tick it to draw the joint. When the element it runs on into is hidden in the 3D view (its storey left out, the element hidden, the section box taking it away), nothing goes on there any more, so the line is drawn: a wall over a hidden storey keeps its bottom edge. Sheets and their PDF follow the same rule as the 3D view, a 3D view placed on a sheet and seen at an angle too. A curved surface shows its outline where it turns away from you, in the 3D view as in the drawings (the line moves as you orbit).

  ![A curved wall going on smoothly into a straight one: no line where they meet](shots/tangent-seam.webp)
- **Joins with other elements.** On by default: elements of this material join where they meet others. Walls join at their corners and beams into columns, the cut order lets one element cut another (a column through a beam, a beam into a wall's head), and a drawing merges the cuts of touching elements of the same material into one area. Untick it for members that must keep their shape, such as steel girders or timber trusses. Their elements are then not joined automatically, nothing cuts them and they cut nothing, and plans and sections draw each one's own outline. A beam stops at the faces of the columns its ends stand in, but runs whole through a column it passes. Unticking it takes off the joins of the walls, beams and strip footings mainly of this material; ticking it again joins them to what they meet. You can undo either in one step. The library's steel and timber materials join by default, as before.

## Texture sets

The 3D appearance tab offers twelve **texture sets**: photographed materials with their relief, from [ambientCG](https://ambientcg.com) (CC0, free for any use). They are red brick, concrete, plaster, a wood floor, white tiles, stone setts, brushed steel, fabric, clay roof tiles, wood cladding, earth and gravel.

Click a picture to lay that set on the material. In one step, and one undo, the material takes five maps:

- its colour picture;
- its **normal map** (the relief);
- its **roughness map** (where it is glossy, where it is matt);
- its **occlusion map** (the shade in its joints and hollows);
- its height map, kept as the **bump map**.

They lie at the set's real size: the brick is 2.4 × 1.2 m a tile, so the bricks come out the size of real bricks. **Roughness** below is set to 1, since it multiplies the roughness map.

![Materials → 3D appearance: the texture sets, Red brick chosen](shots/texture-sets.webp)

The set's pictures are copied into the project at the size Lapin ships them, a few hundred kilobytes each. The project then looks the same on another computer and in the browser, and the 3D exports and IFC carry them. Two materials with the same set share one copy. **Take the maps off** removes all five maps, and the material's colour and drawn texture show again.

**Full resolution, on demand.** Every set also exists at 2K (2048 pixels) in Lapin's online library. Lapin does not ship them, so the app stays small: when you choose a set, and when a render starts, Lapin fetches the 2K colour, normal and roughness maps of the sets the scene shows, checks them, and keeps them on this computer, so they come from the internet only once. While they come the render shows *Fetching higher-resolution textures…* and goes on with the shipped maps; offline it simply keeps those. The live 3D view always uses the shipped maps (they take far less graphics memory). **Embed full resolution**, under the sets, copies the 2K maps into the project instead, for a project that must render the same on a computer without internet or export them at that size; the project grows by a few megabytes.

### Photographed textures by default

In a new project, materials without a texture of their own show a photographed set in 3D and in the render instead of the texture Lapin draws by itself: brick, concrete, plaster, wood (a floor, or cladding when its name says so), tiles, stone, metal, earth, roof tiles, gravel and fabric each take their set, tinted to the material's colour, so a yellow plaster stays yellow. Nothing is copied into the project. It is the project's choice: View → **Display quality** → **Photographed textures** turns it off or on (one step to undo, the same for everyone sharing the project). A project made before keeps the drawn textures it showed until you tick it. A material with its own image or set, or with *Texture none*, keeps it.

The maps show in the **Medium** and **Realistic** views (View → Display quality). The **Drawing** view keeps its flat look: the colour picture and the relief, without the roughness and the shade. See [Realistic, with the sun](views.md#realistic-with-the-sun) for a brick wall under a low sun.

## Your own image on a material

A material can carry a picture of your own: a photo of the real brick, timber or stone.

1. Pick the material and click **Own image → Import image…**. Choose a PNG or JPEG file.
2. Set **W** and **H**: how wide and how high, in metres, one copy of the picture is on the model. The picture repeats across the faces.

![A material's own image, laid on at 1.2 × 1.2 m](shots/own-image.webp)

The picture shows in the 3D view and is saved inside the project file. It also goes into the 3D exports: **GLB**, **glTF** and **USDZ** carry it. **DAE** and **USDA** are single files with no room for pictures, so they keep the material's colour.

![The same house with the material's own image in 3D](shots/own-image-3d.webp)

Pictures larger than 2048 pixels are reduced to that size when you import them. The trash button removes the picture from the material.

**On sheets and drawings.** Drawings, sheets and their PDF fill faces with flat colours, not with pictures. A material with a picture (its own or a texture set's) and no colour of its own is filled with the picture's **average colour**: a brick photo prints brick red, not grey, in a 3D view set to its materials' colours on a sheet, and in a cut whose fill is the material's colour. Lapin works out that colour when the picture comes in, and for the pictures already in a project the first time it opens in this version (one step in the undo list, *Image colours*). A colour you set in **3D appearance** always comes first, so give the material one when the average is not the colour you want on paper.

### Wood decors and the grain

A board's grain (see [Grain, part type and the part list](studio-parts.md#grain-part-type-and-the-part-list)) decides which way a wood picture lies on it. Lapin's rule is simple: **in a material's own image, the grain runs from left to right**, along the picture's width. If your picture has its grain running up and down, say so instead of turning the picture: set **Grain in the image** (beside **Rotation**, shown once the material has its own image) to **Vertical (top to bottom)**.

What this means when you make a material from a maker's decor (an Egger, Kronospan or similar melamine board):

- Decor pictures from the makers are usually scans of the board, with the grain along the picture's long side. Look at yours: if it is wide with the grain left to right, leave **Grain in the image** on **Horizontal**; if it is tall with the grain going up, choose **Vertical**. You do not need to rotate the files in an image editor, and they do not all have to be one way: each material says which way its own picture runs.
- Set **W** and **H** to the real size the picture shows (the maker's figure for the scan), so the grain's pattern repeats at the right scale.
- Leave **Rotation** at 0 for decors. Rotation turns the picture everywhere, also on walls and on boards with no grain set; **Grain in the image** only tells Lapin which way the wood runs in the picture.
- On a board whose grain is set (in its **Board** section, in the Parts editor, or turned with **Rotate grain**), the picture is laid so that its grain follows the board's grain: up a door with a vertical grain, across it with a horizontal one. On a board with no grain set, on the configurator's casework and on any other element, the picture is laid as before, in the model's axes.
- The picture is for the look only. The part list, the cut sizes (length along the grain × width) and the STEP boards for nesting come from the board's grain, never from the picture, so a CNC program gets the same grain whichever way the picture was scanned.

## Normal, bump, roughness and occlusion maps

Under the own image, a material can take four maps, each a PNG or JPEG of your own (a texture set gives all of them at once):

- **Normal map**: the purple-blue picture renderers and texture sites give with a material (tangent space, green up, as glTF reads it). The faces shade as if they had its relief: a brick's mortar joints, a timber's grain, a stone's roughness.
- **Bump map**: a grey picture, white high and black low. The faces shade as if raised where it is light.
- **Roughness map**: a grey picture, white rough and black glossy. **Roughness** multiplies it, as glTF does: at 1 the picture is taken as it is.
- **Occlusion map**: a grey picture, white open and black shut in. The light from round about reaches its dark parts less, as in a joint between bricks.

Click **Import image…** beside one and choose the file. They all lie on the model as the own image does, at **W** × **H** and turned by **Rotation**; a first map on a material without a size gives it one 1 m wide, as high as the picture's proportion. **Strength** sets how strongly the normal and bump maps show (1 as the picture says, 0 flat, up to 10) and how much the occlusion map darkens (0 to 1). The preview sphere and the 3D view show them, and the trash button takes one off. The roughness and occlusion maps show in the Medium and Realistic views only.

In the exports:

- **GLB** and **glTF** carry the normal map as the material's normal texture, at its strength, and the occlusion map as its occlusion texture. The roughness map goes as its metallic-roughness texture when the material is not a metal. A grey picture would make a metal's metalness follow its roughness, so a metal leaves it out.
- **USDZ** packs the maps beside the model and connects the normal, roughness and occlusion maps to the surface.
- **OBJ + MTL** writes the normal map as `norm`, the bump map as `map_Bump` with its strength (`-bm`) and the roughness map as `map_Pr`. A material with a normal map and no bump map writes the normal map as `map_Bump` too, where Blender and most renderers read it.
- glTF has no bump map, so GLB, glTF and USD leave it out; **DAE** and **USDA** carry no pictures at all, so no map goes there.
- **IFC** carries every map inside the file, as the material's surface style's textures (`IfcSurfaceStyleWithTextures`, one `IfcBlobTexture` a map, at the tile's size). A project exported to IFC and opened again in Lapin gets its maps back.

## Your own hatch patterns (.pat)

**Import .pat** reads an AutoCAD hatch pattern file. Each pattern in it is added to the project, ready to be chosen as a material's hatch.

Lapin also keeps the file in **My patterns** on your computer. In any other project, **Add to this project** brings those patterns in again. A project keeps the patterns it uses, so it opens the same on another computer.

![My patterns: the .pat files you imported, kept for every project](shots/my-patterns.webp)
