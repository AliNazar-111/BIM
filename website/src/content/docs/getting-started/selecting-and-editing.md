---
title: Selecting and editing
description: Select, move, copy, mirror, array, align, rotate, scale, group, pin, trim, delete and undo.
sidebar:
  order: 12
---

Editing works the same way for everything in the model. Select it, then change it in one
of these ways:

- with the tools on its own green **Modify** tab;
- from its right-click menu;
- in **Properties**;
- with a key.

![Two walls selected: the green Modify | Walls tab holds what can be done to them, and Properties shows Walls (2).](../../../assets/screens/getting-started/two-walls-picked.png)

## Selecting

### Select an element

Press `S`, or click **Modify** (the first button on every tab), then click the element. The
status bar reminds you: "Click to select, TAB for alternates, Ctrl+click to add, or drag a
box. Drag a selection to move it."

### Select several elements

- `Ctrl`+click adds an element to the selection, or takes it out.
- Drag a box over empty space. It takes everything it touches: walls, floors, rooms, doors
  and windows, furniture and fittings (by their outline), columns, beams, railings, stairs,
  pipes and ducts.

### Select everything on this level

`Ctrl+A` selects everything on the storey you are working on.

### Select all instances of a type

Right-click an element, then:

- **Select All Instances: Visible in View** selects every element of its type on this
  storey;
- **In Entire Project** selects every one on every storey.

Something with no type, such as a room or a gridline, selects everything of its kind.
Anything that stands in a group is left with its group.

### Pick something under something else

Hover over the spot and press `Tab` until the element you want is outlined, then click. The
status bar names whatever is outlined.

### Stop drawing and clear the selection

`Esc` does one thing at a time:

1. The first `Esc` (or a right-click) stops what is being drawn.
2. The second leaves the tool for **Modify**, keeping the selection.
3. The third clears the selection.

## Seeing what can be done

### Find what can be done to a selection

Select it. A green **Modify | …** tab opens at the end of the ribbon with the tools for what
is selected: **Modify | Walls** for walls, **Modify | Windows** for windows, and so on.

### What a right-click offers

Right-click works in the plan and in the 3D view. Right-*dragging* still pans or orbits.

| On | The menu offers |
| --- | --- |
| A door or a window | **Open / Close**, **Flip Facing**, **Flip Hand**, **Pick New Host**, **Delete** |
| A curtain wall panel | Which panel it is; for a door panel also **Open / Close**, **Mirror** and **Flip Facing** |
| A wall | **Flip**, **Delete** |
| Anything with a type | **Select All Instances** |

### Edit several elements at once

Select them all. Properties shows how many there are, for example **Walls (2)**, and what
you change there changes all of them. A blank value means they differ. When the selection
is mixed, pick which kind to edit from the list under the type.

## Moving

### Move by dragging

Drag anything that is selected and the whole selection moves with it.

### Nudge with the arrow keys

Each press of an arrow key moves the selection 100 mm, the snapping step. That is the same
distance at any zoom. `Shift`+arrow moves it a metre. Holding a key down counts as one move
to undo.

### Align to a line

1. Modify → **Align** (`L`).
2. Click the line to align to: a wall's face, its centreline (click its middle third), or a
   gridline.
3. Click what is to come onto it:
   - a wall's face or centreline, or a gridline running the same way;
   - an edge of a piece of furniture or a fitting;
   - a column, by its middle.

It moves straight across onto the line, and a wall takes the walls joined to it along. The
line stays picked, dashed across the view, for the next click; `Esc` lets you pick a new
one. Each alignment is one step to undo.

### Rotate

1. Select what to turn, then **Rotate** on its own Modify tab, or Modify → **Rotate** (`Q`).
2. It turns about the middle of the selection, marked by a cross. To turn it about another
   point, click **Place Centre** on the options bar and click that point.
3. Click where the angle starts, then where it ends. The selection is shown turned as you
   move. A point snapped to something is taken exactly; a free point goes to the whole
   degree, and to 15° steps near them.

Or type an **Angle** on the options bar (anticlockwise; negative for clockwise) and press
`Enter`. Tick **Copy** to turn copies and leave the selection where it is.

What goes with it:

- walls keep their joins;
- doors and windows go with their wall;
- a component fixed to a wall goes round with it;
- a roof's openings, slope arrows, windows and drains go with the roof;
- columns, chimneys, shafts and components turn as they move.

It is one step to undo. When it is done the tool goes back to Modify with the selection
kept, so `Q` turns it again. `Esc` or **Modify** leaves before then.

### Scale

1. Select what to scale, then **Scale** on its own Modify tab, or Modify → **Scale** (`K`).
2. Type the **Scale**: `2` doubles, `0.5` halves.
3. Click the point to scale about. The selection is shown scaled about the cursor before you
   click.

Walls get longer or shorter. Floors, ceilings and roofs drawn by footprint get bigger or
smaller. Grids and sections move further apart. Thicknesses, heights and the size of
anything standing at a point stay the same. A roof by extrusion is not scaled, and neither
is a group.

## Copying

### Copy and paste

1. `Ctrl+C` copies the selection.
2. `Ctrl+V`, or **Paste**, puts the copy on the cursor, outlined.
3. Click where it goes. `Esc` cancels.

A door, window or wall opening copied on its own goes into the wall you click it onto,
facing and hung as it was. Something fixed to a wall goes against the wall it lands by.
Where there is no wall, or one is already there, it is left out and the status bar says so.

### Paste onto another storey

`Ctrl+C`, switch to the other level, then **Paste in Place** (`Ctrl+Shift+V`). The copy goes
in exactly the same place on the new storey.

### Offset a wall

1. Modify → **Offset** (`O`), and set the distance on the options bar.
2. Click on the wall, or just beside it (up to 400 mm off its face), on the side to copy it
   to. The copy shows dashed as the cursor moves.

### Mirror

1. Select what to mirror, then **Mirror** (`I`).
2. Click two points on the mirror line.

A door or window mirrored on its own goes into the wall that its mirror image lands in,
hung from the other hand. For example, a front door mirrored across a house goes into the
back wall.

### Array in a line

1. Select what to repeat, then **Array** (`Y`), and set the count.
2. Click two points for the spacing.

Windows repeated along a wall go into it. One that would land past the wall's end, or on
another window, is left out and the status bar says so.

### Radial array

1. Select what to repeat round a centre, such as a chair or a column.
2. **Array**, then tick **Radial** on the options bar.
3. Set the **Count** (the original counts as one) and the **Angle**. 360° spaces them evenly
   all the way round; less puts the last one that far round from the first.
4. Click the centre. The copies are previewed round the cursor before you click.

Each copy is turned as well as moved, so chairs round a table all face it. It is one step to
undo.

## Changing shape

### Trim or extend a wall

1. Modify → **Trim / Extend** (`T`).
2. Click the wall. Where another wall crosses it, click on the part to keep.
3. Click the wall it is to meet.

## Groups

### Make a group

Select what belongs together, such as a bathroom's fittings, a dining table and its chairs,
or a typical flat's walls, then Modify → **Create Group**. From then on it is picked, moved,
turned, mirrored, copied and deleted as one, with a dashed box and its name round it when
picked. Doors and windows go into the group with their wall, whether you picked them or not.

A copy of a group, whether pasted, arrayed or mirrored, is another instance of the same
group.

### Edit a group

1. Select one instance of the group and click **Edit Group**.
2. Pick its members one by one to move, change or delete them. Anything you draw while
   editing goes into the group. **Add** and **Remove** on the options bar put more in or
   take some out.
3. **Finish** makes every other instance of the group match, each where it stands and as it
   is turned or mirrored. This is one step to undo. **Cancel** undoes the edit.

### Ungroup

**Ungroup** keeps what was in the group, each element on its own.

A group's Properties give its **Group Name** (renaming it renames every instance), how many
elements are in it and how many instances are placed. Groups are saved with the project.

## Pinning and deleting

### Pin an element

Select it, then **Pin** on its own Modify tab or Modify → **Pin** (`P`). A pinned element
shows a red pin when selected. It cannot be moved, nudged, dragged by its grips, rotated,
scaled, mirrored in place or deleted. Each of those is refused with a message saying to unpin
it first.

To unpin it, select it and click **Unpin** (`Shift+P`), which shows once something pinned is
selected. Rotating or mirroring *copies* of a pinned element still works, and the copies are
not pinned. Pins are saved with the project.

### Delete

Select it and press `Del`, or click **Delete**.

## Undo and redo

### Undo and redo

`Ctrl+Z` undoes and `Ctrl+Y` redoes. The arrow beside **Undo** or **Redo** on the quick
access bar lists the steps, latest first. Point at one, and it and every step after it go
back together.

## Keys

| Key | Does |
| --- | --- |
| `S` | Select (Modify) |
| `Tab` | Cycle through what is under the cursor |
| `Ctrl+A` | Select everything on this level |
| `Esc` | Stop drawing; again to leave the tool; a third time to clear the selection |
| Arrows | Nudge 100 mm (`Shift` for 1 m) |
| `Ctrl+C` / `Ctrl+V` | Copy, paste |
| `Ctrl+Shift+V` | Paste in place |
| `O` | Offset |
| `I` | Mirror |
| `Y` | Array |
| `L` | Align |
| `Q` | Rotate |
| `K` | Scale |
| `T` | Trim / extend |
| `P` / `Shift+P` | Pin, unpin |
| `Del` | Delete |
| `Ctrl+Z` / `Ctrl+Y` | Undo, redo |

Any of these can be changed: see
[Set your own keyboard shortcuts](/getting-started/working-in-the-app/#set-your-own-keyboard-shortcuts).
