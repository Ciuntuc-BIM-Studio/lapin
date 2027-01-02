# Corner windows

Forum topic 677 (Goe: "two normal windows on a corner"). The user approved the proposal on 02.01.2027. Built in one stage. The decisions are 5401–5403 in `docs/decisions-pending.md`, the history in `docs/history.md`.

## What it is

A corner window is one window wrapping the corner where two walls meet in an L, cutting both walls. It has:

- **Leg A**, in wall A (the wall clicked), and **Leg B**, in wall B. Each is measured from the **outer corner** (where the two walls' exterior faces meet) along its wall's exterior face to the leg's far jamb. That is the size an architect dimensions on the facade.
- A shared **height** and **sill**.
- A **corner post**: either none, where the two legs' frames meet at the corner, or a post of a given size. A post is a frame member square in plan, flush with both frames' outer faces, from the sill to the head. It is at least as deep as the frames.

Places it is refused, with the reason given:

- walls that are not joined, a T, a crossing or an in-line join;
- a curved wall;
- walls not at a right angle (within about 0.6°);
- a leg that runs past its wall's far end or over another opening;
- a leg whose window would be narrower than 200 mm;
- a window type that projects (a bay), is frameless or shaped, or is a door.

## How it is built: two legs, one corner window

IFC decides the model:

- An IfcWindow fills at most one opening (IfcRelFillsElement, `FillsVoids` [0:1]).
- An IfcOpeningElement voids exactly one element (IfcRelVoidsElement, `VoidsElements` [1:1]).

So a window that cuts two walls has to be two IfcWindows, one leg in each wall, each filling its wall's opening. Lapin holds them as one corner window:

- Leg A (the primary) carries the corner's values in `corner`: `{leg: "A", other, legA, legB, post, postBox}`.
- Leg B carries `{leg: "B", other}`, naming leg A back.
- Both legs are of one window type. Each stands at its own width (forum topic 140's own size), so the joinery engine builds each leg unchanged: frames, sashes, glass, profiles, plan symbols by LOD, and 3D copies. The configurator's preview is that same engine.

What is worked out again after every command (`CornerWindows.Settle`, an `ICommandFollowUp`, in the command's undo step):

- each leg's place along its wall and its width: from the outer corner, the frames' places across the walls, and the post;
- each leg's side: its exterior faces the outside of the L;
- `cornerAt`, the outer corner's place on each wall, kept on the leg's opening;
- the post's box in wall A;
- leg B's sill and height, copied from leg A.

So the legs follow the corner when:

- a wall moves;
- a wall is re-typed or flipped;
- a frame position or the type changes.

A corner that is no longer a right-angled L refuses the command and names the corner window.

Where each leg's window starts, measured from the outer corner along its wall (leg A):

- with a post: the distance from wall B's outer face to leg B's frame face, plus the post;
- with no post: leg A runs on to leg B's frame face (it covers the frames' corner square), and leg B stops against leg A's frame.

## The walls' cuts

Each leg's hole runs on past its window, through the join, to the outer corner. This **corner reach** is `CornerWindows.Reaches`, a piece that `ThroughOpenings.Into` adds for the leg's own wall. It reaches 20 mm past the corner and 1 mm into the window's own hole, so the cuts overlap.

- Every reader of the through openings cuts the reach, as it does the openings of walls stacked on each other (forum topic 64): the wall body in 3D, plan gaps, sections, quantities, clash voids and IFC.
- So no wall material stays inside the window's box, whichever way the corner is joined: a mitre, or either wall running through.
- In IFC the reach is an IfcOpeningElement of its own voiding the wall. Its GlobalId is derived from the leg's opening and the wall, as for a through opening.
- `Openings.CheckFits` keeps other openings off the reach.

Reveals, sills and closures are the window type's on both jambs of each leg, as for any window (see the open questions).

## Editing

- The **tool**: Architecture → Opening → **Corner window** (<kbd>WK</kbd>). Click near the corner. Tool Properties hold Leg A, Leg B and the post. The window type is the one chosen in Doors & windows. The ghost is the engine's (`architecture.cornerWindowPreview`).
- **Commands**:
  - `architecture.addCornerWindow {wallA, wallB | x, y, typeId?, legA?, legB?, post?, sill?, height?, sillFrom?}`;
  - `architecture.updateCornerWindow {id, legA?, legB?, post?, sill?, height?}`;
  - the query `architecture.cornerWindow {id}`.

  Each command is one undo step.
- A leg's **Properties** show its Width, Height and Sill, as for a window, and a Corner window group with Leg A, Leg B, the post, and each leg's window width.
  - A leg's Width is that leg's window width. The leg from the corner follows: `CornerWindows.SetLegWidth`.
  - Height and Sill change both legs.
  - Along the wall, Hand, Side and Change to opening are not offered. Their commands refuse, with the reason.
- **Grips**: one on each leg's far jamb, which sets that leg from the outer corner.
- **Type**: changing either leg's type changes both, and the corner places them again.
- **Deleting** either leg, or either wall, takes the whole corner window (`IDeletionFollowers`), as a window goes with its wall.
- A copy of one leg, whose partner does not name it back, becomes an ordinary window.

## Schedules, quantities, tags

- **Schedule**: one row per corner window, keyed `type#corner:1200+900×1500`. Its width is both legs from the corner, and its name is "*type* corner 1200+900×1500". Leg B is not counted again.
- **Quantities**: each leg keeps its own BaseQuantities (it is an IfcWindow of its own). Leg A also has `Lapin_CornerWindow`:
  - LegA, LegB, Post, Height;
  - Area (both legs from the corner × height);
  - WindowsArea;
  - GlassArea (both legs' glass).
- **Tags**: Door & window tags and Tag by Category tag leg A only.
- **IFC**: two IfcWindows of the type's partitioning. The pair is told in each leg's `Lapin_Intent` (`corner`, with the other leg's GlobalId). Importing such a file is left as it is today: two windows.

## Not done, open questions

1. **Glass to glass.** "None" means the two frames meet at the corner: leg A's corner jamb and leg B's corner jamb stand side by side. A butt-glazed corner with no jamb needs the joinery engine to leave out one jamb and run the glass to the corner. That is a change to the joinery engine, which this stage kept unchanged. Should it be added?
2. **Angles other than 90°** are refused. A corner at 45–135° needs the legs' ends on the bisector and a post of that angle.
3. **Reveals at the corner.** The type's reveal finish, sills and closures are built on both jambs of each leg. At the corner side there is no wall to line, so a type with a reveal finish or a closure shows it there too. One option is a per-side switch on the dressing, which the joinery engine has none of yet.
4. **Lintels.** The wall's lintel rule puts lintels over each leg and its reach. How the two meet at the corner is what `LintelJoins` does for any two openings near a corner. A corner window usually needs a cantilevered corner beam or a post: that is for the structure, not the window.
5. **IFC grouping.** The pair could also be an IfcElementAssembly or an IfcRelAggregates of two windows under a parent. Only Lapin's intent names it now.
