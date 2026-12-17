---
title: Walls
description: "Draw, shape, join, type and finish walls, from a straight partition to a log wall."
sidebar:
  order: 2
---

A wall is drawn along a line, from one click to the next, on the level you are working on.
Its **type** says what it is built of, layer by layer, and so how thick it is and what its
U-value is. Walls drawn one after another stay joined at their corners, and doors, windows
and rooms all lean on them, so walls are usually the first thing drawn.

![Drawing walls: the green Modify | Place Wall tab holds every way of drawing one, and the option bar above the plan sets the type, height, location line and offset.](../../../assets/screens/architecture/place-wall.png)

## Drawing walls

### Draw a wall

1. Press `W`, or click **Wall** on the Architecture tab.
2. Click where the wall starts, then where it ends.
3. Carry on clicking: each click ends one wall and starts the next, joined at the corner.
4. Press `Esc` to stop.

The walls of a chain stay joined. Each corner is locked, so moving one wall of a room drawn
round stretches the walls after it (click a corner's padlock to unlock it).

:::tip[Which way round]
A wall has an outside face. Draw round a building anticlockwise and the outsides face out.
Close a chain back on its first wall and any wall drawn the other way round is turned to
face out, in one step you can undo.
:::

### What the option bar sets

The option bar above the plan sets what the next walls are made of:

| Setting | What it does |
|---|---|
| **Wall type** | What the wall is built of. Change it any time. |
| **Level** | The level the wall stands on. |
| **Height** or **Depth** | How far it goes up, or down. Set **Depth** for a foundation or retaining wall. |
| **Location line** | The line you click along: the wall centreline, the core centreline, or the finish or core face on either side. |
| **Offset** | Draws the wall this far off the line you click. |

Clicks snap to a 100 mm grid, and to nearby wall ends before the grid, so corners meet
exactly and mitre.

Changing an existing wall's location line does not move the wall. The drawn line moves to
the face you choose, and the walls joined to it follow so their joins hold.

### Flip the wall you are drawing

Press `Space` while drawing to swap which side is the outside.

### Pick how walls are drawn

With the Wall tool on, the green **Modify | Place Wall** tab holds every way of drawing one:

- **Line**, **Arc** and the other arcs, **Rectangle**, **Polygon**, **Circle**, **Oval**,
  **Ellipse**, **Spline**, **Freehand** and **Pick lines**;
- **Place by Segment** and **Place by Room**, for lining walls already drawn;
- **Auto Join** and **Lock**.

The same shapes are in the **Shape** list on the option bar.

### Draw a whole shape of walls

Wall tool, **Shape**, then:

| Shape | How |
|---|---|
| **Rectangle** | Two corners. Hold `Shift` for a square. |
| **Polygon** | The centre, then a point that sets its size. Set **Sides**: 3 is a triangle. |
| **Circle** | The centre, then a point on it. |
| **Oval** or **Ellipse** | Two opposite corners of the box it fills. Hold `Shift` to make it round. |

Two clicks place every wall of the shape, joined.

### Draw a curved wall

Wall tool, **Shape: Arc**: click the start, the end, then a point the arc passes through.

### Draw arcs other ways

On the Draw panel, or the option bar's **Shape** list:

- **Tangent Arc**: click the end of a wall, then where the arc ends. It leaves the wall
  smoothly, and each next arc leaves the last one smoothly.
- **Centre-Ends Arc**: click the centre, then the start (which sets the radius), then where
  it ends. It goes the shorter way round.
- **Fillet Arc**: click two walls. Their corner is rounded off at the **Radius** on the option
  bar, and both walls are cut back to where the arc leaves them. It is refused, with the
  reason, where the walls are parallel, curved or too short, or a door is in the way.

Tick **Radius** to round off every corner of a chain of straight walls as you draw it. Each
rounding is one step to undo.

### Draw half an ellipse

Wall tool, **Shape: Partial ellipse**: click both ends of an axis, then a point the ellipse
passes through.

### Draw a spline wall

Wall tool, **Shape: Spline**: click the start, then points the wall curves through. Press
`Enter` or double-click to finish. Click the first point again to close a smooth loop.

### Draw a freehand wall

Wall tool, **Shape: Freehand**: hold the mouse button down and draw. Let go to build the
wall. End where you began to close a loop.

### Place walls on lines already drawn

Wall tool, **Shape: Pick lines**, then click grid lines.

### Draw a wall going down

For a foundation or retaining wall, set **Depth** on the option bar instead of Height.

### Trapezoid and polygon walls

For a wall that is not the same thickness all along:

- **Trapezoid Wall**: click its start and end. It is as thick as **Start** at the start and
  **End** at the end (both on the option bar). Tick **Straight face** to keep one face
  straight along the line you clicked; otherwise both faces splay.
- **Polygon Wall**: click its corners, then the first corner again, or double-click, or
  press `Enter`. It can be any outline that does not cross itself.

Both are one material all through (the core of the wall type chosen, changeable in
Properties) and as high as walls are being drawn. They show in plan, 3D, sections, the
material takeoff and IFC (as IfcWall), and they move, copy, mirror, rotate and scale. They
do not join other walls or bound rooms.

## Sizing and shaping walls

### Make a wall an exact length or height

Select the wall and type in **Properties → Dimensions**:

- **Length** moves the wall's end along its line. The walls meeting it there come too, so
  the corner holds.
- **Height** moves its top: its Top Offset, or its Unconnected Height when it has no top
  level.

A curved wall's length, and the height of a wall attached to something above it, are
read-only.

### Put a room drawn by eye into an exact shape

1. Select the walls round the room.
2. On the **Modify | Walls** tab, click **Add Shapes**.
3. Pick a shape:
   - **Rectangle**: four walls, with a **Width** and a **Depth**;
   - **Square**: four walls, one **Side**;
   - **Regular Polygon**: three walls or more (a triangle, pentagon, hexagon, octagon), every
     side and corner the same.
4. Choose what the sizes are measured to: the **Wall centres**, the **Inside faces** (the
   room) or the **Outside faces**.

The window opens with the size the walls are now, so clicking OK straight away just
straightens the shape up. The room keeps its middle, and turns square to the page if it
nearly is. Walls ending at a corner go with it.

### Reshape a wall

Select it and drag one of the square grips at its ends.

### Curve or straighten a wall

Select the wall and drag the diamond beside it, just off its inside face halfway along.
Bring the diamond back to the straight line to straighten the wall again. Dragging the wall
itself by its middle moves it instead.

### Put a corner point in a wall

Select the wall and double-click on it, or click **Modify | Walls → Add Point**. The wall
splits there, and dragging the round grip pulls both parts straight to wherever you put it.
Double-click the point to make them one wall again. On a spline wall the point is smooth
instead.

### Reshape a spline wall

Select it and drag the round grips on its points.

### Flip a wall inside-out

Select it and press `Space`, or click the blue arrows on its outside.

### Split a wall

Press `X` (the **Split** tool) and click where the wall should divide.

### Split a wall with a gap

For a movement joint:

1. Select a wall and click **Split with Gap** on its Modify tab (or Modify → **Split with Gap**).
2. Set the **Joint Gap** on the option bar: from 1.6 mm to 305 mm, 25 mm to start with.
3. Click the wall where the joint goes.

The wall becomes two, with the gap centred on the click. Neither end joins across the gap.
Doors and windows stay where they were, in whichever wall they now stand in; a curved wall
keeps its curve; paint goes with each half. It is refused, with the reason, where a door or
window is in the way or the joint would be too near an end. It is one step to undo.

### Lean or taper a wall

In **Properties → Cross-Section**, choose:

- **Slanted**, and set the **Angle from Vertical**;
- **Tapered**;
- **Double Slanted**, to bend the wall partway up: set the **Lower** and **Upper Angle from
  Vertical** and the **Slant Break Height**.

### Give a wall a gable, steps or a notch

1. Select one straight wall.
2. Click **Edit Profile** on the Architecture tab.
3. Drag the corners of its outline. Double-click an edge to add a corner; `Delete` removes one.
4. To curve an edge, pick the corner before it, type the rise beside **Make Arc** and click it.
   A negative rise bows the edge in.

### Cut a hole through a wall

1. Structure tab → **Wall Opening**.
2. Set its width, height and sill on the option bar.
3. Click the wall. Curved walls work too.

Change its size afterwards in Properties.

## Top and base

### Take a wall's top to a level

In **Properties → Top Constraint**, choose **Up to level:** and the level. The wall's top
then moves with that level; **Unconnected** gives it a height of its own instead.

### Stand a wall on the wall below, or take it up to the wall above

Select the wall, then **Attach Base** or **Attach Top**. It attaches to whichever is nearer:
a slab, or a wall in line with it.

### Make a wall follow the floor or roof above

1. Select the walls.
2. Architecture tab → **Attach Top** (or **Attach Base**).
3. Click the slab or roof.

Attached to a pitched roof, the wall's top follows the slope, so a gable end fills up to the
ridge. **Detach** undoes it. When you finish a roof picked from walls, it offers to attach
them for you.

## Joins

### Where a wall meets the side of another

This is done for you, and cleaned up by layer priority the way Revit does it. Each layer of
the wall that stops passes through the other wall's layers of lower priority, and stops at
the first of equal or higher priority. **Structure [1]** is the highest and **Finish 2 [5]**
the lowest. Its core passes everything outside the other wall's core, and nothing passes the
other wall's core.

So a partition's studs run through an outside wall's plaster to its blockwork, while its
plasterboard stops at the plaster's face; and two partitions meet core to core. The layers
passed through are cut away: in plan, and in 3D only as high as the wall that meets them.

### Change how a corner joins

1. Modify tab → **Wall Joins**.
2. Click the square at the join. `Ctrl`+click to take more.
3. Choose:

| Option | What it does |
|---|---|
| **Butt**, **Miter**, **Square Off** | How the two walls meet. |
| **Previous** / **Next** | Which wall carries on past the other. |
| **Display** | Clean the join, or show the walls butting. |
| **Disallow Join** | Leave a gap. |

Each wall end can also be set on its own: **Properties → Start Join** / **End Join**.

### Clean joins only between walls of one type

With nothing selected, set **Properties → Wall Join Display** to **Clean same type wall joins**.

### What shows at the outside of a corner

The wall that carries on past the other leaves an end that shows on the elevation: the return
of the corner. Its layers turn round that end as its type's **Wrapping at Ends** says, so the
cavity and blockwork are not left on show. The template's brick wall returns in brick. Set the
type's Wrapping at Ends to **None** to have the layers cut straight through.

A stretch too short to turn the layers in, or a corner that is not a right angle, is cut
straight anyway.

### Line a wall up with a thicker one

Drawing a wall into the end of a thicker one lines it up with that wall's inner face by
itself. For walls already drawn, select one and click **Modify | Walls → Align Faces**; click
it again for the other face. **Properties → Offset Across** undoes it.

### Join two parallel walls near each other

Modify tab → **Join Geometry**, then click one wall and then the other (up to 150 mm apart).
Doors and windows in either wall then cut through both. Click the pair again to unjoin them.

### Join a new wall to the wall it lies against

Turn on **Auto Join** on the Place Wall tab before placing the wall. Doors and windows in
either wall then cut through both. Turn on **Lock** as well to make them move together (it
turns Auto Join on with it).

### Keep walls joined at a corner when moving them

Select a wall: a padlock shows just inside each end that meets other walls. Click it to lock
that corner (it turns gold). Move any of the walls and the others stretch to stay joined
there. **Modify | Walls → Lock Ends** locks every corner of the selection at once; click it
again to unlock.

### Lock two walls lying against each other

Select one: a padlock shows on the face they share. Click it to lock them, so they move as
one (it turns gold); click it again to unlock. It works on walls already drawn.

### Walls teed into a moved wall follow it

A wall whose end stops on the side of another (on its middle line or on either face, short
of its ends) keeps meeting it when that wall is dragged, nudged with the arrow keys, aligned,
or moved by a dimension. It stretches along its own line and keeps its angle, so a partition
stays against the outside wall and the rooms on either side stay closed.

Doors and windows in the stretched wall stay where they are. A pinned wall, or an end set to
join nothing, stays put. A move that would push a wall back past its own other end stops
there and says why.

## Wall types

### Make or edit a wall type

Architecture tab → **Wall Types**, or select a wall and click **Edit Type** in Properties.
A layered type lists its layers, each with its function, material and thickness.

![The wall type editor: a brick and block cavity wall, layer by layer, from the outside face at the top to the inside face at the bottom. The dot marks the core.](../../../assets/screens/architecture/wall-type.png)

Every layered type shows its **U-Value from its Layers** (read-only), worked out the way
BS EN ISO 6946 does: each layer's thickness over its material's conductivity, 0.18 m²K/W for
an air gap of 25 mm or more, and 0.13 and 0.04 for the inside and outside surfaces.

### Change the type of several walls

Select them, then pick a type at the top of Properties.

### The template's wall types

| Type | What it is |
|---|---|
| **Exterior - Brick on Block 330mm** | Brick, a 25 mm cavity, 50 mm of PIR and an aircrete block inner leaf, plastered: 0.25 W/m²K, inside the 0.26 Approved Document L allows a new home's outside wall. |
| **Cavity Wall - Brick on Medium Dense Block 315mm** | A brick and block cavity wall with a medium dense inner leaf. |
| **Timber Frame - Brick Clad 315mm** | Brick outside a timber frame: 0.22 W/m²K. |
| **Timber Frame - Siding 183mm** | Siding on a timber frame, for US houses. |
| **Interior - Partition 125mm** | A plain stud wall, Rw 38. |
| **Stud Wall - Acoustic 125mm** | A stud wall with mineral wool in it, Rw 43, for round a bedroom or bathroom. |
| **Stud Wall - Two Layers Each Side 130mm, Rw 56** | A stud wall for higher sound insulation. |
| **Block Wall - Dense 100mm** | A plain block wall. |
| **Party Wall** and **Separating Wall** types | Between homes: cavity blockwork, dense cavity blockwork, dense blockwork. |
| **Townhouse Area Separation**, **Unit Separation** and **Demising Wall** types | Between US homes and units, with their fire and sound ratings in the name. |
| **Firefighting Shaft - Reinforced Concrete 200mm** | Round a firefighting shaft. |
| **Retaining - Concrete 250mm** | A retaining wall. |
| **Half-Timbered**, **Stone Wall - Rubble** and **Log Wall** types | For older and traditional houses. |
| **CLT Wall** types | Cross-laminated timber panels. |
| **Generic - 200mm** | Concrete all through. |

### Build a wall from tiers of other types

Wall Types → **New Stacked**. Add the tiers, top first, and make one tier variable so it
takes up whatever height is left.

### Bands of other materials in a wall type

A band is a layer made of another material between two heights: a tile band at the foot of
the plaster (From 0, To 1200), brick under render, or a painted frieze (leave To empty to run
to the top of the wall).

1. Select a wall and click **Bands** on its Modify tab. Edit Type opens at its bands.
   (Or Wall Types → a layered type → **Bands**.)
2. Pick the layer the band is in, in the layers list above (or none, for the inside
   finish), and click **Add Band**.
3. Set its material, and its **From** and **To**: heights up from the bottom of the wall.

Later bands lie over earlier ones. **Remove** merges a band back into its layer, and removing
a layer takes its bands with it. The plan cuts each layer in whatever it is at the cut
height; 3D, sections and the material takeoff (each material over its share of the height)
follow. Bands are saved with the type.

### Wrap finishes into openings and round ends

On the wall type, set **Wrapping at Inserts** (round doors and windows) and **Wrapping at
Ends** (round the ends of the wall).

## Sweeps and reveals

A sweep is a strip that stands proud of a wall: a skirting, a cornice, a string course. A
reveal is a groove cut into it.

### Add a sweep or reveal to a wall type

Wall Types → **Add Sweep** or **Add Reveal**, under Sweeps and Reveals. Every wall of the type
gets it.

### Draw your own sweep profile

Wall Types → **Profiles...**: draw the outline, or start from a preset.

### Put a sweep or reveal on some walls only

1. Architecture tab → **Sweep** or **Reveal**.
2. On the option bar, pick a type and **Horizontal** or **Vertical**.
3. Click a wall face.

### Carry a sweep onto more walls, or turn its ends

Select the sweep, then on the **Modify | Wall Sweeps** tab:

- **Add/Remove Walls**, and click walls;
- **Modify Returns**, with **Straight Cut** or **Return** on the option bar, and click an end.

## Lining walls

### Line one face of a wall

For an accent wall or a finish:

1. Wall tool, **Place by Segment**.
2. Click beside the wall, on the side the new wall goes.

The new wall runs the length of that face between the walls it meets, and its location line
is the face against the wall.

### Line every face of a room

Wall tool, **Place by Room**, then click inside the room.

## Building it

### Parts

Parts split a wall into its layers, so each one can be given its own material, left out, or
cut into panels.

1. Select walls and click **Create Parts** on their Modify tab (or the main Modify tab). Each
   layer becomes a part of its own, and the wall is shown as its parts.
2. Click a part in plan or 3D to select it. Give it its own **Material**, or **Exclude** it:
   it is then not built, shown or scheduled. **Restore** puts it back.
3. **Divide Parts** splits the selected parts (or every part of the selected walls) into
   panels of a width and, if you like, a height, with a joint between them: cladding boards,
   plasterboard sheets.

Each part's Length, Height, Area (less its openings), Volume and Thickness are worked out
from it, and the **Part Schedule** lists them by material. **Remove Parts** puts a wall back
together. Parts are not for curtain walls, stacked walls, or walls with an edited outline.

### Frame walls with studs

Select straight walls and click **Frame Walls** on their Modify tab (or the main Modify tab).
The new frames are selected afterwards, with their **Stud Spacing**, **Section**, plates and
noggings in Properties to change. With a framed wall selected the button reads **Edit Frame**,
and selects its frame.

![Stud framing in 3D, with the wall linings hidden: plates, studs, king and jack studs, headers over the openings, sills and cripples.](../../../assets/screens/architecture/wall-framing.png)

Each wall is framed in timber, or in steel for a metal stud wall, with the section fitted to
the wall's core:

| Framing | Sections |
|---|---|
| Timber | 38 x 89 (2x4), 38 x 140 (2x6), 47 x 75, 47 x 100, 47 x 150 |
| Steel C-studs | 250S162, 362S162, 600S162 |

The frame has:

- a sole plate, stopping at doors, and one or two head plates;
- studs at the spacing, set out from the start or the end, and a second stud at each corner;
- king studs either side of every door and window, with jack studs carrying a header an inch
  deep for every foot of span (2x6 to 2x12);
- a sill under each window, and cripples above and below at the spacing;
- rows of noggings between the studs, clear of the openings.

The frame is laid out again from the wall each time, so it follows the wall and its openings.
Click a stud in plan, or the frame in 3D, to change its **Framing Material**, **Section**,
**Stud Spacing** (400, 600, 16", 24"), **Top Plates**, **Nogging Rows** and **Set Out From
End**.

In 3D the wall's core gives way to the frame (timber as sawn members, steel as C-studs and
tracks) and the finishes stay on it. Untick **Walls** in the 3D view to see the frames on
their own. The plan shows the studs where it cuts them.

**Cut List** lists every member by section and length, with how many and which walls, totals
for each section, and exports to CSV. **Remove Framing** takes the frame out.

### Log walls

Pick a **Log Wall** type (Round 220, D-Log 200 or Square 180), or set any type's **Built As**
to **Logs** in its type properties, with its **Log Section**, **Log Course Height** and **Log
Corner Overhang**.

![Log walls in 3D: the logs cross at the corners and run on past them by the overhang.](../../../assets/screens/architecture/log-walls.png)

In 3D the wall is built of logs, course on course. Walls running north to south sit half a
course up, so the logs cross at a corner and run on past it by the overhang. They stop at
doors and windows. The plan shows the log ends past the corners.

## Seeing walls

### Hide walls by function

View tab → **Wall Functions**: pick the view, then untick a function to hide those walls:
Interior, Exterior, Retaining, Foundation, Soffit or Core shaft. A wall's function is set on
its type.

## See also

- [Doors and windows](/architecture/doors-and-windows/), which cut the walls they stand in
- [Curtain walls](/architecture/curtain-walls/)
- [Rooms](/architecture/rooms/), which take their outline from the walls round them
- [Floors and ceilings](/architecture/floors-and-ceilings/)
