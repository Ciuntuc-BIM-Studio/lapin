# Reading a house plan: the checklist

Go through it in order, with the drawing open (Read the PNG/JPG; a PDF page by page). Write down each number with
where it came from (written, measured, assumed). Anything assumed gets a "?" in the interpretation table.

## 1. The scale (never invent one)

In this order of trust:

1. **Written dimensions** (a dimension chain, an overall size). Check two of them against each other in pixels: their
   px per metre must agree within 2 %; if not, the drawing is not to scale, so take the written numbers, not the pixels.
2. **A written scale** (1:100, 1:50) with a known paper size or DPI: only when nothing is dimensioned.
3. **A scale bar.**
4. **A known size**: an interior door leaf 0.80–0.90 m, an entrance door 0.90–1.00, a bed 1.60–1.80 × 2.00, a bathtub
   0.70 × 1.70, a stair's tread 0.25–0.30. Say which one you used: it is a guess.
5. **The user's own overall size** ("the house is 12 by 9").

None of these: stop and ask for one dimension.

**Measure, do not eyeball.** Looking at the picture gives the layout; the positions come from pixels. With Pillow
(`python3 -c "import PIL"`), the long dark lines are where many pixels of a column (or a row) are dark:

```python
from PIL import Image
im = Image.open("plan.png").convert("L"); px = im.load(); W, H = im.size
y0, y1, x0, x1 = 200, 580, 210, 790          # a band inside the outline, read off the picture
cols = [sum(px[x, y] < 100 for y in range(y0, y1)) for x in range(W)]
rows = [sum(px[x, y] < 100 for x in range(x0, x1)) for y in range(H)]
print([x for x in range(W) if cols[x] > 0.5 * (y1 - y0)], [y for y in range(H) if rows[y] > 0.25 * (x1 - x0)])
```

A wall drawn double (two faces) gives two lines: take their middle as the axis. Short or dotted lines fall under the
threshold: lower it, or read them within a smaller band. Divide by px per metre and round (5 cm on a plan, 10 cm on a
sketch). Measure in pixels from wall centre to wall centre (axis to axis) unless
the drawing dimensions faces; say which.

## 2. The body

- Overall width (west–east) and depth (south–north). North is up unless a north arrow says otherwise: rotate your
  reading so that x runs east and y runs north, origin at the south-west corner.
- Steps in the outline (setbacks, bays, an L): each as a push of a side (`push(storey, "S", -1.50)`) or a drawn outline.
- Storeys: how many, their names, the storey height if written, which ones repeat ("identical first floor", "same as
  ground floor"), which differ (a smaller upper floor = a setback; a terrace on the roof below).

## 3. The structure

- **Axes** (bubbles 1, 2, 3 / A, B, C): their spacings become the grid. No axes drawn: do not invent a grid unless the
  structure is evident (a load-bearing wall at a regular rhythm); use free lines with references instead.
- Load-bearing walls (thicker, hatched): on an axis they are the grid's; elsewhere a line with role structural.

## 4. The rooms

For each room: its name and function (living, kitchen, bedroom, bath, WC, hall/corridor, stair, storage, technical,
office, dining, laundry, terrace/loggia/balcony/porch as outdoor), which side of the house it is on, its size (two
dimensions) and its area **as written**. Then:

- Multiply its dimensions and compare with the written area: equal to axis-to-axis = **gross**; smaller by about the
  walls' half-thicknesses = **net** (usual on Romanian plans: "Su", suprafață utilă). Say which in the table.
- The hall / corridor: its width (net or axis), which rooms open onto it, where the entrance is.
- The **stair**: its room, which side it is entered from (the arrow says "UP"/"SUS" at the bottom), its run's direction.
  It must arrive in the hall above: an open boundary hall | stair, or a door need.
- **Open boundaries**: a dashed or missing line between two rooms (kitchen–living, hall–stair, dining–living).
- **Glazed walls**: a long window from floor to ceiling, a curtain wall, "glazed", "vitrat"; note from where to where.
- Doors drawn: which rooms each joins (they become `door` needs). Windows: their facades (the build places windows
  by function anyway).

## 5. The interpretation table (show it, then wait)

| What | From the drawing | Source |
|---|---|---|
| Scale | 600 px = 10.00 m (the written width) | written |
| Body | 10.00 × 7.50 m, ground floor only | measured |
| Axes | none | — |
| Hall | N–S, 1.40 m, x 4.00–5.40; entrance south | measured |
| Living | SW, 4.00 × 4.50 = 18.0 m², open to the kitchen | measured |
| … | | |
| ? | doors not drawn: from the hall to every room | assumed |

End with the questions, numbered, each with your default ("2. The roof is not drawn: a flat roof (Modern style)?").
Build nothing before the user answers; their corrections go into the table and the notebook's parameters.

## 6. Traps seen in drawings

- Text written along a wall (dimension figures) read as a room's name, or the reverse.
- A dimension chain that measures to faces on one side and to axes on the other.
- A sketch's lines that overshoot their corners: take the corner, not the stroke's end.
- A room reachable only through another room (a child's room behind the bath): the checks say *shares no wall with the
  hall*; report it, do not hide it by moving lines.
- Upper floors called "identical" whose stair, void or terrace differs: ask.
