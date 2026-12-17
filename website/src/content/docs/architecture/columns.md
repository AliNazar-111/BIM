---
title: Columns
description: "Columns of any section, tapered, fluted or classical, standing free or built into walls."
sidebar:
  order: 12
---

An **architectural column** stands between two levels, like a wall: its height is what it
stands between, not a number it carries. Its type sets its section, which can be any shape you
draw, and its taper, twist, flutes, base and capital. Columns stand free, against a wall, or
built into one, and move with the gridlines they stand on.

Structural columns, which carry load and are designed, are under
[Structure](/structure/framing/).

![Columns in 3D, left to right: Doric, Ionic, Tuscan, tapered, twisted and round.](../../../assets/screens/architecture/columns.png)

## Placing columns

### Stand a column

1. Architecture tab → **Column**.
2. Pick a type: square, oblong, round, oval, triangular, hexagonal, octagonal, or a corner one
   that tucks into a room.
3. Click where it should stand. Press `Space` first to turn it a quarter turn.

### Say how high it goes as you place it

On the option bar:

- **Height** takes the column up from the storey you are drawing on to the level chosen;
- **Depth** takes it down from it;
- **Unconnected** leaves it standing its own height.

Every column placed after that is constrained the same way.

### Stand columns at grid intersections

Select two or more gridlines that cross, then click **At Grids** on the option bar. A column
goes at every crossing between them. Crossings that already have one are left alone, so
running it again adds only what is missing.

### Columns move with the grid

A column standing on a gridline comes along when that gridline is moved, in one step on the
undo stack: the grid is the setting out, and the columns are what it sets out. Untick
**Properties → Moves With Grids** to let one off, for a column moved off the grid on purpose.

## Height and what it meets

### Set how high a column is

In Properties: **Base Level** and **Base Offset**, **Top Level** and **Top Offset**, or
**Height** while its top is unconnected. They are the same constraints a wall is held by.

### Take a column up to what is over it

1. Select it.
2. Architecture tab → **Attach Top** (or **Attach Base**).
3. Click the floor, ceiling or roof to attach it to.

The target is picked, not guessed, so a column under two slabs goes to the one you mean. It
follows that slab when it moves. **Detach** gives it its own constraints back.

### Say how the column meets what it is attached to

While Attach waits for the click, set on the option bar:

- **Attachment Style**: **Cut Column** stops it at the face it meets; **Do Not Cut** carries it
  on through to the far side;
- **Offset**: holds it that far short of the face.

Both are on the column afterwards, in Properties.

### Hold a column clear of what it meets

Once attached, Properties offers **Offset From Attachment At Top** and **At Base**: the column
stops that far short of the face. That is how one is held clear of a slab it should not be
carrying. **Top is Attached** and **Base is Attached** say what is holding it.

## Shaping a column

### Change what a column type is

On the column type:

| Setting | |
|---|---|
| **Shape** | Its section. |
| **Width** / **Depth** | Its size. |
| **Material** | Chosen from the project's materials. |
| **Coarse Scale Fill Colour** | Its fill at Coarse detail. |
| **Offset Base** / **Offset Top** | Offsets that belong to the type: a column that always stands on a plinth says so once, and every one placed from it does it. |

### Make a column taper, twist or lean

On the column type:

- **Top Size**: below 100% it tapers; above, it flares;
- **Twist**: in degrees over its height;
- **Slant Across** / **Slant Along**: how far its top stands off its base.

The column is built again from those numbers, so it changes shape when its height changes.

### Give a column a base and a capital

Set the type's **Base Height** and **Capital Height**, with their spread. The shaft is what is
left between them, and keeps its own size: making the column taller grows the shaft and leaves
the base and capital as they were.

### Flute a shaft

Set the type's **Flutes** and **Flute Depth**. The hollows are cut round the face the same way
a hand-drawn cut is, so a fluted column is not a special kind of column: it is a section with
grooves in it.

### Classical columns

**Tuscan**, **Doric** and **Ionic** are in the template, made from settings rather than fixed
shapes: a tapered shaft, fluting on two of them, a plinth and a capital. Change any number and
the column is built again.

## The section editor

### Draw a column's own section

Select a column and click **Modify → Column → Edit Section**. The editor opens on its section,
with the column in 3D beside it, built again on every edit.

1. Drag to draw a **rectangle**, a **circle / ellipse**, or a **polygon** of any number of
   sides, or click corner by corner for a **freeform** shape.
2. Choose what to do with it: **Cut** it out of the section, **Add** it to the section, or keep
   only where the two **Intersect**.
3. Save. The type takes that section and its shaping, so every column of the type changes at
   once.

### Start from a ready-made section

Click **Start From** in the editor. There are twenty sections ready to use:

| Group | Sections |
|---|---|
| **Plain** | Square, round, hexagonal, octagonal, triangular |
| **Corners** | Chamfered, rounded, stadium, quirked |
| **Reveals** | One or two grooves each face, grooved and fluted round |
| **Hollow** | Box, tube, box round a core |
| **Built up** | Cruciform, T, L corner, square on a round, wall pier |

Each is built from the width and depth the section already has, and can be cut and added to
afterwards like anything else.

### Draw to a dimension rather than by eye

Type **W**, **D**, **X** and **Y** on the editor's toolbar and click **Apply**: the shape goes
in at exactly that size, in exactly that place. Dragging shows the size beside the cursor as it
goes. **Snap** sets what the cursor lands on: off, or 1 to 50 mm.

### Take the corners off a section

Type a corner **size**, then click **Round corners** or **Chamfer corners**. A corner too
shallow to be one is left alone, and one whose edges are too short is taken back only as far as
they allow, so the shape can never turn inside out.

### What a cut in the middle leaves

A hole: a real void through the column, in plan, in section and in 3D alike, not a shape drawn
on top. A cut that reaches the edge takes a notch out instead. One that goes right across would
cut the column in two, so the larger piece is kept.

### Change the column while drawing it

The editor's right-hand side carries **Height**, **Top size**, **Twist**, **Slant**,
**Flutes**, **Base** and **Capital**, with the column in 3D under them. Change any of them and
the column is built again there and then, so a tapered fluted shaft is drawn and checked in one
place.

### Get around the board

The mouse wheel zooms about the cursor, and dragging with the middle or right button pans.
**Fit** puts the whole section back on screen. The view stays where you put it: editing the
section never moves or rescales the board under you.

## Columns and walls

### Say how a column sits against a wall

Set **Properties → Wall Placement**:

| Wall Placement | |
|---|---|
| **Freestanding** | On its own. |
| **Against Wall** | Wholly outside the wall, its back on the face. |
| **Embedded In Wall** | Inside the wall, flush with one face. |
| **Intersecting Wall** | Straddling the wall's line. |
| **Wall Corner** | Tucked into the corner two walls make. |

**Placement Face** picks which face it is measured from. Setting either moves the column there.

### Put a column on a wall face

Click on a wall and the column sits flush with the face you clicked, stepping out of that face
only, rather than straddling the wall's line and standing out of both faces. Select it and click
**Modify → Column → Align Faces** to put it against the other face; click again to send it back.

### A column built into a wall

Stand a column where a wall runs and it is drawn as part of that wall. At **Coarse** detail it
takes the wall's fill pattern, and drawn finer it is the wall's structural material, in plan and
in section alike. The two read as one piece of construction, not a column standing in front of a
wall.

### Where a column and a wall overlap

Whichever goes right through the other wins:

- a column reaching **through** the wall is a pier, and the wall gives way to it, its layers
  wrapping at the sides;
- a column standing only **part way** into the wall has that buried part cut off it. A column
  and a wall in the same place would be two solids in one place: wrong in 3D, wrong in section,
  and counted twice in every quantity.

Untick **Properties → Cut By Walls** to turn this off for one column.

### What the wall does at a column

A column that goes right through a wall interrupts it, and the wall's layers **wrap** at each
side of the gap the way they wrap at a doorway: the brick returns into the reveal instead of
leaving the cavity and the blockwork on show against the column. A pilaster shallower than the
wall stands proud of a wall that carries on behind it, so there is nothing to interrupt.

### A column in a room

**Properties → Room Bounding** is on to start with: the column's area comes out of the room it
stands in, and its sides go on the room's perimeter, so an area schedule does not count floor
that is not there. A column built into a wall is not counted, because the wall has already
shaped the room.

## See also

- [Levels and grids](/architecture/levels-and-grids/)
- [Structural columns, beams and braces](/structure/framing/)
